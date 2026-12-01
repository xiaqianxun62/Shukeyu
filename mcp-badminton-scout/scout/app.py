"""MCP 实例定义。tools 从这里 import，避免循环依赖。

注意：MCP Python SDK 2.x 把 FastMCP 改名为 MCPServer。
如果你用 mcp<2，把下行改成 from mcp.server.fastmcp import FastMCP as MCPServer。
"""

from mcp.server.mcpserver import MCPServer

mcp = MCPServer(
    name="badminton-scout",
    title="羽毛球赛事检索",
    version="0.1.0",
    instructions=(
        "羽毛球赛事检索工具集。典型用法："
        "1) search 搜关键词（source=wechat 查公众号，source=web 查普通网页）；"
        "2) fetch_article 读正文；"
        "3) extract_match 判断是否赛事并结构化；"
        "4) save_match 入库去重。"
        "搜索易触发验证码，不要连续高频调用，结果已缓存 24 小时。"
    ),
)
