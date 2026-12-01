"""Tool 1: search —— 公众号 / 网页搜索。

实测结论（2026-12）：
- 搜狗微信（weixin.sogou.com）对无头浏览器已彻底返回空页面，不可用。
- Bing 中文长 query 分词崩塌，只命中"广州"这类泛词，不可用。
- 百度支持 `site:mp.weixin.qq.com`，能直接列出公众号文章 → 公众号检索走百度。
- 360（so.com）不支持 site: 语法，但普通中文赛事检索质量最好 → 网页检索走 360，失败回退百度。
"""

from __future__ import annotations

from urllib.parse import quote

from ..app import mcp
from ..browser import grab_page, polite_delay
from ..store import get_search, put_search

BAIDU = "https://www.baidu.com/s?wd={q}&ie=utf-8&rn=15"
SO360 = "https://www.so.com/s?q={q}"

BAIDU_ITEM = "#content_left .result, #content_left div[tpl]"
SO360_ITEM = "li.res-list"

BLOCK_MARKERS = ("wappass.baidu.com", "百度安全验证", "请输入验证码", "访问过于频繁")
BAIDU_TAG_SUFFIX = ("_公众_参赛", "_公众_", "_百度百科", "_搜狐网")


def _blocked(url: str, html: str) -> bool:
    return any(m in url or m in html for m in BLOCK_MARKERS)


def _tidy(title: str) -> str:
    title = title.strip().replace("\n", " ")
    for suffix in BAIDU_TAG_SUFFIX:
        if title.endswith(suffix):
            title = title[: -len(suffix)]
    return title.strip()


async def _collect(page, item_sel: str, limit: int, kind: str) -> list[dict]:
    items = []
    for li in (await page.query_selector_all(item_sel))[: limit * 2]:
        a = await li.query_selector("h3 a") or await li.query_selector("a")
        if not a:
            continue
        href = (await a.get_attribute("href") or "").strip()
        title = _tidy(await a.inner_text())
        if not href or not title or href.startswith("javascript"):
            continue
        # 百度的"大家还在搜"等站内跳转不是外链结果
        if href.startswith("/") or "baidu.com/s?" in href or href.startswith("#"):
            continue

        summary = ""
        for ssel in (".c-abstract", ".content-right_8Zs40", ".res-desc", "p"):
            node = await li.query_selector(ssel)
            if node:
                summary = (await node.inner_text()).strip().replace("\n", " ")
                if summary:
                    break

        items.append(
            {
                "title": title,
                "url": href,
                "summary": summary[:200],
                "account": "",
                "kind": kind,
            }
        )
        if len(items) >= limit:
            break
    return items


async def _search_baidu(page, keyword: str, limit: int, site: str | None) -> dict:
    query = f"{keyword} site:{site}" if site else keyword
    await page.goto(BAIDU.format(q=quote(query)), wait_until="domcontentloaded")
    html = await page.content()
    if _blocked(page.url, html):
        return {
            "results": [],
            "blocked": True,
            "hint": "百度触发安全验证。换 IP 或过几分钟再试，也可以改用 source=web。",
        }
    try:
        await page.wait_for_selector(BAIDU_ITEM, timeout=12000)
    except Exception:
        return {"results": [], "blocked": False, "hint": "百度无结果，换关键词试试。"}
    return {"results": await _collect(page, BAIDU_ITEM, limit, "baidu"), "blocked": False}


async def _search_360(page, keyword: str, limit: int) -> dict:
    await page.goto(SO360.format(q=quote(keyword)), wait_until="domcontentloaded")
    html = await page.content()
    if _blocked(page.url, html):
        return {"results": [], "blocked": True, "hint": "360 触发验证码。"}
    try:
        await page.wait_for_selector(SO360_ITEM, timeout=12000)
    except Exception:
        return {"results": [], "blocked": False, "hint": "360 无结果。"}
    return {"results": await _collect(page, SO360_ITEM, limit, "web"), "blocked": False}


@mcp.tool()
async def search(keyword: str, source: str = "wechat", limit: int = 3) -> dict:
    """搜索赛事通知链接。

    Args:
        keyword: 搜索词，例如 "广州 羽毛球比赛 报名"、"仲恺 羽毛球赛"。
        source: "wechat" 只搜微信公众号文章（百度 site 限定 mp.weixin.qq.com）；
                "web" 搜全网普通网页（360 优先，失败自动回退百度）。
        limit: 返回条数，建议 3，最多 8。

    Returns:
        {"results": [{title, url, summary, account, kind}], "blocked": bool, "cached": bool}
        blocked=true 表示遇到验证码，应停止本轮继续搜索，换时间再试。
        注意：百度/360 返回的是跳转链接，交给 fetch_article 打开时会自动解析成真实地址。
    """
    limit = max(1, min(int(limit), 8))
    source = "web" if str(source).lower() == "web" else "wechat"
    cache_key = f"search:{source}:{keyword}:{limit}"

    cached = get_search(cache_key)
    if cached:
        cached["cached"] = True
        return cached

    async with grab_page() as page:
        if source == "wechat":
            data = await _search_baidu(page, keyword, limit, "mp.weixin.qq.com")
            if not data["results"] and not data.get("blocked"):
                # 百度没收录时退回普通检索，靠 summary 里的公众号特征判断
                data = await _search_baidu(page, f"{keyword} 公众号", limit, None)
        else:
            data = await _search_360(page, keyword, limit)
            if not data["results"] and not data.get("blocked"):
                await polite_delay()
                data = await _search_baidu(page, keyword, limit, None)

    result = {
        "keyword": keyword,
        "source": source,
        "cached": False,
        "count": len(data.get("results", [])),
        **data,
    }
    if result["results"]:
        put_search(cache_key, result)

    await polite_delay()
    return result
