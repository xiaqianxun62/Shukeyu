"""tools 包：import 即向 mcp 实例注册工具。"""

from . import extract, fetch, save, search  # noqa: F401

__all__ = ["search", "fetch", "extract", "save"]
