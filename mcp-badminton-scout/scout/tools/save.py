"""Tool 4: save_match —— 赛事入库，按 (name, start_date) 去重。"""

from __future__ import annotations

import datetime as dt

import httpx

from ..app import mcp
from ..config import API_TOKEN, API_URL
from ..store import list_matches, save_match_row


async def _push_to_backend(row: dict) -> str:
    """可选：推送到 Shukeyu 的 Java 后端。失败不影响本地入库结果。"""
    if not API_URL:
        return "disabled"
    headers = {"Content-Type": "application/json"}
    if API_TOKEN:
        headers["Authorization"] = f"Bearer {API_TOKEN}"
    try:
        async with httpx.AsyncClient(timeout=15) as client:
            resp = await client.post(
                f"{API_URL.rstrip('/')}/api/mcp/matches", headers=headers, json=row
            )
        return "pushed" if resp.is_success else f"push_failed_{resp.status_code}"
    except Exception as exc:
        return f"push_error_{type(exc).__name__}"


@mcp.tool()
async def save_match(
    name: str,
    start_date: str = "",
    place: str = "",
    deadline: str = "",
    fee: str = "",
    organizer: str = "",
    link: str = "",
    source: str = "",
    allow_past: bool = False,
) -> dict:
    """把确认过的赛事写入本地库，重复的自动跳过。

    Args:
        name: 赛事名称，必填且不能是空泛描述（如"羽毛球比赛"），否则入库无意义。
        start_date: 比赛开始日期，尽量 YYYY-MM-DD，未知可留空。
        place: 比赛地点。
        deadline: 报名截止日期。
        fee: 报名费，如 "免费"、"50元"。
        organizer: 主办方。
        link: 原文链接。
        source: 来源标识，如 wechat / web。
        allow_past: 是否允许入库已结束的历史赛事，默认 False。抓旧文时会被拦下。

    Returns:
        {"status": "saved" | "duplicate" | "rejected", "pushed", "count"}
        duplicate 说明库里已有同名同日赛事，不是报错。
        rejected 会带 reason，说明为什么没入库。
    """
    name = (name or "").strip()
    if len(name) < 4:
        return {"status": "rejected", "reason": "赛事名称过短，疑似幻觉或占位符"}

    start = (start_date or "").strip()
    if start and not allow_past:
        try:
            if dt.date.fromisoformat(start) < dt.date.today():
                return {
                    "status": "rejected",
                    "reason": f"比赛日期 {start} 已过去，属于往届旧文；确有需要请传 allow_past=True",
                }
        except ValueError:
            pass

    row = {
        "name": name,
        "start_date": (start_date or "").strip() or None,
        "place": (place or "").strip() or None,
        "deadline": (deadline or "").strip() or None,
        "fee": (fee or "").strip() or None,
        "organizer": (organizer or "").strip() or None,
        "link": (link or "").strip() or None,
        "source": (source or "").strip() or None,
    }

    status = save_match_row(row)
    pushed = await _push_to_backend(row) if status == "saved" else "skipped"
    return {"status": status, "pushed": pushed, "count": len(list_matches(9999))}
