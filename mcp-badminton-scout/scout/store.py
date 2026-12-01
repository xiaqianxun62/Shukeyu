"""SQLite 持久层：文章缓存 + 搜索缓存 + 赛事表。"""

from __future__ import annotations

import json
import sqlite3
import time
from contextlib import contextmanager
from typing import Any, Iterator

from .config import CACHE_TTL_HOURS, DB_PATH

SCHEMA = """
CREATE TABLE IF NOT EXISTS article_cache (
    url        TEXT PRIMARY KEY,
    title      TEXT,
    text       TEXT,
    fetched_at INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS search_cache (
    cache_key  TEXT PRIMARY KEY,
    payload    TEXT NOT NULL,
    created_at INTEGER NOT NULL
);

CREATE TABLE IF NOT EXISTS match (
    id         INTEGER PRIMARY KEY AUTOINCREMENT,
    name       TEXT NOT NULL,
    start_date TEXT,
    place      TEXT,
    deadline   TEXT,
    fee        TEXT,
    organizer  TEXT,
    link       TEXT,
    source     TEXT,
    created_at INTEGER NOT NULL,
    UNIQUE(name, start_date)
);

CREATE INDEX IF NOT EXISTS idx_match_date ON match(start_date);
"""


@contextmanager
def conn() -> Iterator[sqlite3.Connection]:
    c = sqlite3.connect(DB_PATH)
    c.row_factory = sqlite3.Row
    try:
        yield c
        c.commit()
    finally:
        c.close()


def init_db() -> None:
    with conn() as c:
        c.executescript(SCHEMA)


# ---------- 文章缓存 ----------

def get_article(url: str) -> dict[str, Any] | None:
    with conn() as c:
        row = c.execute(
            "SELECT title, text, fetched_at FROM article_cache WHERE url = ?", (url,)
        ).fetchone()
    if not row:
        return None
    if time.time() - row["fetched_at"] > CACHE_TTL_HOURS * 3600:
        return None
    return {"title": row["title"], "text": row["text"]}


def put_article(url: str, title: str, text: str) -> None:
    with conn() as c:
        c.execute(
            "INSERT OR REPLACE INTO article_cache(url, title, text, fetched_at) "
            "VALUES (?, ?, ?, ?)",
            (url, title, text, int(time.time())),
        )


# ---------- 搜索缓存 ----------

def get_search(cache_key: str) -> dict[str, Any] | None:
    with conn() as c:
        row = c.execute(
            "SELECT payload, created_at FROM search_cache WHERE cache_key = ?",
            (cache_key,),
        ).fetchone()
    if not row:
        return None
    if time.time() - row["created_at"] > CACHE_TTL_HOURS * 3600:
        return None
    try:
        return json.loads(row["payload"])
    except json.JSONDecodeError:
        return None


def put_search(cache_key: str, payload: dict[str, Any]) -> None:
    with conn() as c:
        c.execute(
            "INSERT OR REPLACE INTO search_cache(cache_key, payload, created_at) "
            "VALUES (?, ?, ?)",
            (cache_key, json.dumps(payload, ensure_ascii=False), int(time.time())),
        )


# ---------- 赛事表 ----------

def save_match_row(row: dict[str, Any]) -> str:
    """返回 saved / duplicate。"""
    with conn() as c:
        exists = c.execute(
            "SELECT id FROM match WHERE name = ? AND IFNULL(start_date,'') = ?",
            (row.get("name"), row.get("start_date") or ""),
        ).fetchone()
        if exists:
            return "duplicate"
        c.execute(
            "INSERT INTO match(name, start_date, place, deadline, fee, organizer, "
            "link, source, created_at) VALUES (?, ?, ?, ?, ?, ?, ?, ?, ?)",
            (
                row.get("name"),
                row.get("start_date"),
                row.get("place"),
                row.get("deadline"),
                row.get("fee"),
                row.get("organizer"),
                row.get("link"),
                row.get("source"),
                int(time.time()),
            ),
        )
    return "saved"


def list_matches(limit: int = 20) -> list[dict[str, Any]]:
    with conn() as c:
        rows = c.execute(
            "SELECT * FROM match ORDER BY IFNULL(start_date,'9999') ASC LIMIT ?",
            (limit,),
        ).fetchall()
    return [dict(r) for r in rows]
