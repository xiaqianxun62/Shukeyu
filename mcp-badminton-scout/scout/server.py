"""启动入口。

    python -m scout.server              # 默认 streamable-http，多项目共享用这个
    python -m scout.server --stdio      # stdio，单个 harness 独占时用
    python -m scout.server --selftest   # 不联网，只校验工具注册与数据库
"""

from __future__ import annotations

import asyncio
import sys

from .app import mcp
from .config import HOST, HTTP_PATH, PORT
from .tools import extract, fetch, save, search  # noqa: F401  注册工具


def main() -> None:
    args = sys.argv[1:]

    if "--selftest" in args:
        asyncio.run(_selftest())
        return

    if "--stdio" in args:
        mcp.run(transport="stdio")
        return

    mcp.run(
        transport="streamable-http",
        host=HOST,
        port=PORT,
        streamable_http_path=HTTP_PATH,
    )


async def _selftest() -> None:
    from .browser import close_browser
    from .store import init_db, list_matches
    from .config import DB_PATH, HOST, LLM_API_KEY, PORT

    init_db()
    tools = await mcp.list_tools()
    print(f"[ok] 已注册 {len(tools)} 个 tool:")
    for t in tools:
        first_line = (t.description or "").strip().splitlines()[0]
        print(f"     - {t.name}: {first_line}")

    print(f"[ok] 数据库: {DB_PATH}")
    print(f"[ok] 现有赛事: {len(list_matches(9999))} 条")
    print(f"[ok] 监听地址: http://{HOST}:{PORT}/mcp")
    print(f"[{'ok' if LLM_API_KEY else '--'}] LLM 抽取: "
          f"{'已配置' if LLM_API_KEY else '未配置，extract_match 走正则兜底'}")

    # 正则兜底链路自检（不联网）
    demo = "2026年6月14日 广州市海珠区业余羽毛球公开赛开始报名，地点：海珠体育中心，报名截止6月8日，免费"
    result = await extract.extract_match(demo, "测试赛事通知")
    print(f"[ok] extract_match 自检: is_match={result.get('is_match')}, "
          f"date={result.get('start_date')}, engine={result.get('engine')}")

    await close_browser()


if __name__ == "__main__":
    main()
