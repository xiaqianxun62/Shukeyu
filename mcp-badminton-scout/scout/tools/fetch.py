"""Tool 2: fetch_article —— 抓取公众号 / 网页正文。"""

from __future__ import annotations

import re

from ..app import mcp
from ..browser import grab_page, looks_blocked, polite_delay
from ..store import get_article, put_article

WHITESPACE = re.compile(r"[ \t\u3000]+")
BLANKLINES = re.compile(r"\n{3,}")

# 公众号正文节点优先，其次常见文章容器
SELECTORS = ("#js_content", "article", ".article-content", ".content", "#content", "body")

# 公众号 page.title() 只会返回"微信公众平台"，真实标题在 #activity-name
TITLE_SELECTORS = (
    "#activity-name",
    "h1.rich_media_title",
    "h1.article-title",
    "h1",
    ".article-title",
)


def _clean(text: str) -> str:
    text = text.replace("\r\n", "\n").replace("\r", "\n")
    text = WHITESPACE.sub(" ", text)
    text = BLANKLINES.sub("\n\n", text)
    return text.strip()


@mcp.tool()
async def fetch_article(url: str, max_chars: int = 6000) -> dict:
    """抓取一篇文章的标题与正文纯文本，带 24 小时本地缓存。

    Args:
        url: 文章链接，支持 mp.weixin.qq.com 公众号文与普通网页。
        max_chars: 正文字数上限，默认 6000，避免一次塞太多内容。

    Returns:
        {"url", "title", "text", "chars", "cached", "blocked"}
        blocked=true 表示页面是验证码/环境异常页，抓不到真内容。
        注意：公众号链接是临时跳转，请把正文摘要入库，不要只存 URL。
    """
    cached = get_article(url)
    if cached:
        text = cached["text"][:max_chars]
        return {
            "url": url,
            "title": cached["title"],
            "text": text,
            "chars": len(text),
            "cached": True,
            "blocked": False,
        }

    async with grab_page() as page:
        # 百度/360 的 /link 跳转需要先访问对应站点建立会话，否则会被判为盗链
        for host, home in (
            ("baidu.com/link", "https://www.baidu.com/"),
            ("so.com/link", "https://www.so.com/"),
            ("weixin.sogou.com/link", "https://weixin.sogou.com/"),
        ):
            if host in url:
                try:
                    await page.goto(home, wait_until="domcontentloaded")
                    await polite_delay()
                except Exception:
                    pass
                break

        await page.goto(url, wait_until="domcontentloaded", timeout=30000)

        # 搜狗跳转页可能再重定向到真实 mp 地址，等它落定
        try:
            await page.wait_for_load_state("domcontentloaded", timeout=10000)
        except Exception:
            pass

        html = await page.content()
        blocked = looks_blocked(html)

        title = await page.title()
        for tsel in TITLE_SELECTORS:
            node = await page.query_selector(tsel)
            if node:
                candidate = _clean(await node.inner_text())
                if candidate:
                    title = candidate.splitlines()[0]
                    break

        text = ""
        if not blocked:
            for sel in SELECTORS:
                node = await page.query_selector(sel)
                if node:
                    candidate = _clean(await node.inner_text())
                    if len(candidate) > len(text):
                        text = candidate
                    if len(text) > 200:
                        break

        final_url = page.url

    if text:
        put_article(url, title, text)
        if final_url != url:
            put_article(final_url, title, text)

    await polite_delay()
    return {
        "url": url,
        "final_url": final_url,
        "title": title,
        "text": text[:max_chars],
        "chars": len(text),
        "cached": False,
        "blocked": blocked,
    }
