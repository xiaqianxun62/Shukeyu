"""配置与轻量 .env 加载（不引入 python-dotenv）。"""

from __future__ import annotations

import os
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
DATA_DIR = ROOT / "data"
DATA_DIR.mkdir(parents=True, exist_ok=True)

DB_PATH = DATA_DIR / "scout.db"


def _load_env() -> None:
    """读项目根目录 .env，已存在的环境变量优先。"""
    env_file = ROOT / ".env"
    if not env_file.exists():
        return
    for raw in env_file.read_text(encoding="utf-8").splitlines():
        line = raw.strip()
        if not line or line.startswith("#") or "=" not in line:
            continue
        key, value = line.split("=", 1)
        os.environ.setdefault(key.strip(), value.strip().strip('"').strip("'"))


_load_env()

HOST = os.getenv("SCOUT_HOST", "127.0.0.1")
PORT = int(os.getenv("SCOUT_PORT", "8765"))
HTTP_PATH = os.getenv("SCOUT_HTTP_PATH", "/mcp")

# LLM（OpenAI 兼容接口，DeepSeek 默认）
LLM_BASE_URL = os.getenv("SCOUT_LLM_BASE_URL", "https://api.deepseek.com/v1")
LLM_API_KEY = os.getenv("SCOUT_LLM_API_KEY", "")
LLM_MODEL = os.getenv("SCOUT_LLM_MODEL", "deepseek-chat")

# 抓到赛事后额外推送到 Java 后端（可选，留空则只写本地 SQLite）
API_URL = os.getenv("SHUKEYU_API_URL", "")
API_TOKEN = os.getenv("SHUKEYU_API_TOKEN", "")

# 浏览器内核：auto=依次尝试本机 Chrome / Edge / 下载版 chromium
BROWSER_CHANNEL = os.getenv("SCOUT_BROWSER_CHANNEL", "auto")

# 反爬节流
MIN_DELAY = float(os.getenv("SCOUT_MIN_DELAY", "1.5"))
MAX_DELAY = float(os.getenv("SCOUT_MAX_DELAY", "3.5"))
CACHE_TTL_HOURS = int(os.getenv("SCOUT_CACHE_TTL_HOURS", "24"))

USER_AGENT = (
    "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 "
    "(KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36"
)

# 赛事相关性关键词（预过滤，省 token）
SPORT_HINTS = ("羽毛球", "羽球", "badminton", "羽协")
MATCH_HINTS = (
    "比赛", "赛事", "报名", "公开赛", "对抗赛", "锦标赛", "联赛",
    "挑战赛", "团体赛", "双打", "单打", "混双", "积分赛", "排位赛",
)
