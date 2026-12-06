# badminton-scout

羽毛球赛事检索 MCP Server。一个常驻服务，多个项目的 harness 都连它。

## 四个 Tool

| Tool | 用途 | 关键参数 |
|---|---|---|
| `search` | 搜赛事链接，公众号或网页 | `keyword`, `source=wechat\|web`, `limit` |
| `fetch_article` | 抓正文纯文本，带缓存 | `url`, `max_chars` |
| `extract_match` | 判断是否赛事 + 抽结构化字段 | `text`, `title` |
| `save_match` | 入库去重 | `name`, `start_date`, `place`... |

设计原则：MCP 只提供原子能力，搜什么词、要不要换词、算不算重复，交给 harness 里的 Agent 判断。

## 启动

```powershell
cd C:\Users\Administrator\Desktop\Badminton\Shukeyu\mcp-badminton-scout

uv sync                            # 装依赖（首次）
uv run python -m scout.server      # 常驻 http://127.0.0.1:8765/mcp
```

浏览器内核不需要额外下载：默认复用本机已安装的 Chrome，没有就试 Edge，都没有才回退到
`uv run playwright install chromium` 下载的版本。想强制指定：

```powershell
$env:SCOUT_BROWSER_CHANNEL="msedge"   # 或 chrome / auto
```

其他模式：

```powershell
uv run python -m scout.server --stdio      # stdio，单个 harness 独占
uv run python -m scout.server --selftest   # 不联网，校验工具注册和数据库
```

## 接入各个项目

把 `mcp.json` 里的这段复制到任意项目的 MCP 配置中：

```json
{
  "mcpServers": {
    "badminton-scout": {
      "type": "http",
      "url": "http://127.0.0.1:8765/mcp"
    }
  }
}
```

只支持 stdio 的客户端，用 `mcp-remote` 转发：

```json
{
  "mcpServers": {
    "badminton-scout": {
      "command": "npx",
      "args": ["mcp-remote", "http://127.0.0.1:8765/mcp"]
    }
  }
}
```

## 配置

复制 `.env.example` 为 `.env`：

- 不填 `SCOUT_LLM_API_KEY`：`extract_match` 走正则兜底，能判断是否赛事、能抽日期，但地点/主办方大概率抽不全。
- 填了：走 LLM 精抽，字段完整度高很多。
- 填 `SHUKEYU_API_URL`：入库时额外 POST 到后端 `POST /api/mcp/matches`（Java 与 C# 均已实现，需带 `SHUKEYU_API_TOKEN` JWT），失败也不影响本地入库。

## 在 harness 里让 Agent 自己去找

配好 MCP 后给 Agent 一段指令即可，不用自己写调度循环：

> 每天 8 点用这些关键词检索：广州 羽毛球比赛 报名 / 仲恺 羽毛球赛 / 海珠 羽毛球公开赛。
> 先 `search(source=wechat)`，遇到 `blocked=true` 就停止本轮；对 `summary` 里有"报名/比赛"的结果调 `fetch_article`；
> 用 `extract_match` 判定，`is_match=true` 且 `confidence>0.6` 才调 `save_match`。

## 数据

- `data/scout.db`：SQLite，三张表 `article_cache` / `search_cache` / `match`
- 搜索缓存 24 小时，同一关键词不会重复请求
- 赛事表按 `(name, start_date)` 唯一，`duplicate` 不是报错

## 数据源实测结论（2026-12）

| 引擎 | 公众号检索 | 网页赛事检索 | 结论 |
|---|---|---|---|
| 搜狗微信 `weixin.sogou.com` | 返回 39 字节空页面 | — | **彻底不可用**，已弃用 |
| Bing `cn.bing.com` | 分词崩塌 | 搜"广州 羽毛球比赛"返回广州百科 | **不可用** |
| 百度 | 支持 `site:mp.weixin.qq.com`，10 条全是公众号文章 | 质量好 | **公众号检索走它** |
| 360 `so.com` | 不支持 `site:` 语法 | 首条直接命中广州市羽毛球比赛通知 | **网页检索走它** |

所以现在的实现是：
- `source="wechat"` → 百度 + `site:mp.weixin.qq.com` 限定
- `source="web"` → 360 优先，无结果自动回退百度

## 已知限制

1. **搜索结果 URL 是跳转链接**（`baidu.com/link?url=...`）。`fetch_article` 会先访问首页建会话再跳转，返回的 `final_url` 才是真实地址。
2. **公众号链接是临时跳转**，会过期。所以 `fetch_article` 抓到正文就落库，不依赖 URL 长期可访问。
3. **抓到的旧文会被识别为往届**。`extract_match` 以文中出现的年份为基准补全"X月X日"，返回 `stale=true`；`save_match` 默认拒绝入库，需要记录历史赛事时传 `allow_past=True`。
4. **百度/360 都可能出安全验证**，返回 `blocked=true` 时应停手，别硬刷。
5. 不配置 LLM 时 `extract_match` 走正则兜底：赛事名、日期、费用能拿到，**地点和主办方大概率缺失**。要完整字段请填 `SCOUT_LLM_API_KEY`。

## 目录

```
mcp-badminton-scout/
├── scout/
│   ├── app.py        # MCPServer 实例
│   ├── server.py     # 启动入口 + selftest
│   ├── config.py     # 环境变量与关键词
│   ├── browser.py    # Playwright 单例 + 节流 + 拦截判定
│   ├── store.py      # SQLite 三张表
│   └── tools/        # 四个 tool
├── data/scout.db
├── mcp.json
└── .env.example
```
