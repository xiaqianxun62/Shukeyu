"""Playwright 浏览器单例 + 页面租借上下文。

优先复用本机已安装的 Chrome / Edge，避免下载 200MB+ 的 Playwright 内核。
两者都没有时才回退到 `playwright install chromium` 下载的版本。

反复启动浏览器很慢，所以全局复用一个 browser，每次调用新开 context，
用完立刻关掉，避免内存泄漏和 cookie 串味。
"""

from __future__ import annotations

import asyncio
import os
import random
from contextlib import asynccontextmanager
from typing import AsyncIterator

from playwright.async_api import Browser, BrowserContext, Page, async_playwright

from .config import BROWSER_CHANNEL, MAX_DELAY, MIN_DELAY, USER_AGENT

_playwright = None
_browser: Browser | None = None
_resolved_channel: str | None = None
_lock = asyncio.Lock()

LAUNCH_ARGS = [
    "--disable-blink-features=AutomationControlled",
    "--no-sandbox",
    "--disable-dev-shm-usage",
    "--disable-gpu",
]

# auto 模式下的探测顺序：本机 Chrome → 本机 Edge → 下载版 chromium
_PROBE_ORDER = ("chrome", "msedge", None)


async def _launch(pw) -> tuple[Browser, str | None]:
    global _resolved_channel
    if _resolved_channel is not None or BROWSER_CHANNEL != "auto":
        channel = None if BROWSER_CHANNEL == "auto" else BROWSER_CHANNEL
        return await pw.chromium.launch(
            headless=True, channel=channel, args=LAUNCH_ARGS
        ), channel

    last_error: Exception | None = None
    for channel in _PROBE_ORDER:
        try:
            browser = await pw.chromium.launch(
                headless=True, channel=channel, args=LAUNCH_ARGS
            )
            _resolved_channel = channel
            return browser, channel
        except Exception as exc:  # 该渠道不存在，试下一个
            last_error = exc
    raise RuntimeError(f"没有可用的浏览器内核：{last_error}")


async def _get_browser() -> Browser:
    global _playwright, _browser
    async with _lock:
        if _browser is None or not _browser.is_connected():
            if _playwright is None:
                _playwright = await async_playwright().start()
            _browser, _ = await _launch(_playwright)
            if os.getenv("SCOUT_DEBUG"):
                print(f"[browser] channel={_resolved_channel or 'bundled'}")
    return _browser


@asynccontextmanager
async def grab_page() -> AsyncIterator[Page]:
    """async with grab_page() as page: ... 结束自动关闭 context。"""
    browser = await _get_browser()
    context: BrowserContext = await browser.new_context(
        user_agent=USER_AGENT,
        viewport={"width": 1366, "height": 900},
        locale="zh-CN",
        timezone_id="Asia/Shanghai",
    )
    # 抹掉最明显的自动化特征
    await context.add_init_script(
        "Object.defineProperty(navigator,'webdriver',{get:()=>undefined});"
    )
    page = await context.new_page()
    page.set_default_timeout(30000)
    try:
        yield page
    finally:
        try:
            await context.close()
        except Exception:
            pass


async def polite_delay() -> None:
    """随机延时，降低触发验证码的概率。"""
    await asyncio.sleep(random.uniform(MIN_DELAY, MAX_DELAY))


async def close_browser() -> None:
    global _playwright, _browser
    if _browser is not None:
        try:
            await _browser.close()
        except Exception:
            pass
        _browser = None
    if _playwright is not None:
        try:
            await _playwright.stop()
        except Exception:
            pass
        _playwright = None


def looks_blocked(html: str) -> bool:
    """粗判是否被反爬拦下。"""
    markers = ("请输入验证码", "seccodeImage", "访问过于频繁", "antispider", "环境异常")
    return any(m in html for m in markers)
