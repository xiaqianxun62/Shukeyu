"""Tool 3: extract_match —— 判断是否羽毛球赛事并结构化。"""

from __future__ import annotations

import datetime as dt
import json
import re

import httpx

from ..app import mcp
from ..config import LLM_API_KEY, LLM_BASE_URL, LLM_MODEL, MATCH_HINTS, SPORT_HINTS

DATE_FULL = re.compile(r"(20\d{2})\s*[年\-/\.]\s*(\d{1,2})\s*[月\-/\.]\s*(\d{1,2})")
DATE_MD = re.compile(r"(?<!\d)(\d{1,2})\s*月\s*(\d{1,2})\s*[日号]")
YEAR = re.compile(r"(20\d{2})\s*年?")
FEE = re.compile(r"(免费|(\d{2,5})\s*元)")
DEADLINE = re.compile(r"(?:截止|报名截止|截止时间|截至)[^。\n]{0,20}")
ORG = re.compile(r"(主办单位|主办方|承办单位|承办方)[：:\s]*([^。\n，,；;]{2,30})")
TITLE_NOISE = re.compile(r"^(?:报名通知|报名指南|报名|通知|公告|预告|重磅|速看)[\s\|丨：:、\-—]*")

PROMPT = """你是羽毛球赛事信息提取器。判断下面的文本是否为"真实的羽毛球比赛/赛事通知"。

判定为是：有具体比赛、报名、时间或地点等赛事信息（含高校社团内部赛、业余公开赛）。
判定为否：装备销售、教学培训招生、八卦新闻、纯场馆介绍、往届回顾无报名信息。

注意：如果文章是往年的旧赛事（比赛日期已过去），is_match 仍为 true，但要在 reason 里注明"往届"。

只输出 JSON，不要解释：
{"is_match": true/false,
 "name": "赛事名称（含年份和地区，不要用'羽毛球比赛'这种泛称）",
 "start_date": "YYYY-MM-DD 或 空字符串",
 "place": "地点",
 "deadline": "报名截止 YYYY-MM-DD 或 空字符串",
 "fee": "报名费，如 免费 / 50元",
 "organizer": "主办方",
 "confidence": 0.0-1.0,
 "reason": "一句话说明"}
无法确定的字段填空字符串，不要编造。"""


def _keywords_hit(text: str) -> bool:
    t = text.lower()
    return any(k.lower() in t for k in SPORT_HINTS) and any(k in text for k in MATCH_HINTS)


def _base_year(text: str) -> int:
    """文中出现的年份优先，否则用当前年。

    这一步很关键：正文里写着"2025年U系列赛"但只给了"2月18日"，
    用当前年补全会把它算成未来赛事，实际是旧闻。
    """
    years = [int(y) for y in YEAR.findall(text)]
    if not years:
        return dt.date.today().year
    this_year = dt.date.today().year
    upcoming = [y for y in years if y >= this_year]
    return max(upcoming) if upcoming else max(years)


def _first_date(text: str, base_year: int | None = None) -> str:
    today = dt.date.today()
    m = DATE_FULL.search(text)
    if m:
        try:
            return dt.date(int(m.group(1)), int(m.group(2)), int(m.group(3))).isoformat()
        except ValueError:
            return ""

    m = DATE_MD.search(text)
    if m:
        mo, d = int(m.group(1)), int(m.group(2))
        year = base_year or today.year
        try:
            return dt.date(year, mo, d).isoformat()
        except ValueError:
            return ""
    return ""


def _clean_title(title: str) -> str:
    name = TITLE_NOISE.sub("", title or "").strip(" _|｜")
    name = re.sub(r"\s*[_|｜]\s*$", "", name)
    return name if len(name) >= 4 else ""


def _rule_extract(text: str, title: str = "") -> dict:
    """无 LLM 时的正则兜底，保证 tool 永远有输出。"""
    base = _base_year(text)
    deadline_ctx = DEADLINE.search(text)
    fee_match = FEE.search(text)
    org_match = ORG.search(text)
    start = _first_date(text, base)
    return {
        "is_match": _keywords_hit(text),
        "name": _clean_title(title) or _clean_title(text.split("\n")[0]),
        "start_date": start,
        "place": "",
        "deadline": _first_date(deadline_ctx.group(0), base) if deadline_ctx else "",
        "fee": fee_match.group(0) if fee_match else "",
        "organizer": org_match.group(2).strip() if org_match else "",
        "confidence": 0.3,
        "reason": "regex_fallback（未配置 LLM，地点/主办方可能缺失）",
        "engine": "regex",
    }


async def _llm_extract(text: str) -> dict:
    payload = {
        "model": LLM_MODEL,
        "messages": [
            {"role": "system", "content": PROMPT},
            {"role": "user", "content": text[:6000]},
        ],
        "temperature": 0,
        "response_format": {"type": "json_object"},
    }
    async with httpx.AsyncClient(timeout=60) as client:
        resp = await client.post(
            f"{LLM_BASE_URL.rstrip('/')}/chat/completions",
            headers={"Authorization": f"Bearer {LLM_API_KEY}"},
            json=payload,
        )
        resp.raise_for_status()
        content = resp.json()["choices"][0]["message"]["content"]
    data = json.loads(content)
    data["engine"] = "llm"
    return data


def _stale_flag(start_date: str) -> bool:
    if not start_date:
        return False
    try:
        return dt.date.fromisoformat(start_date) < dt.date.today()
    except ValueError:
        return False


@mcp.tool()
async def extract_match(text: str, title: str = "") -> dict:
    """判断文本是否为羽毛球赛事通知，并抽取结构化字段。

    Args:
        text: fetch_article 返回的正文。
        title: 可选标题，会拼在正文前面提高判定准确率。

    Returns:
        {"is_match", "name", "start_date", "place", "deadline", "fee",
         "organizer", "confidence", "reason", "engine", "stale"}
        stale=true 表示比赛日期已过去，属于往届旧文，不要入库。
        engine=regex 表示未配置 LLM、只做正则兜底，地点和主办方大概率缺失。
    """
    body = f"{title}\n{text}".strip()
    if not body:
        return {"is_match": False, "reason": "空文本", "engine": "none", "stale": False}

    # 预过滤：明显不相关的不烧 token
    if not _keywords_hit(body) and len(body) < 200:
        return {
            "is_match": False,
            "reason": "未命中羽毛球/赛事关键词",
            "confidence": 0.0,
            "engine": "prefilter",
            "stale": False,
        }

    if not LLM_API_KEY:
        result = _rule_extract(body, title)
    else:
        try:
            result = await _llm_extract(body)
        except Exception as exc:  # 网络/额度问题不应让整个流程挂掉
            result = _rule_extract(body, title)
            result["reason"] = f"{result['reason']}; llm_error={type(exc).__name__}"

    if not result.get("name"):
        result["name"] = _clean_title(title)
    result["stale"] = _stale_flag(result.get("start_date") or "")
    return result
