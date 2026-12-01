# shukeyu-net

校园羽毛球球局系统后端的 C# / .NET 重写版（骨架 + 核心域），位于 `Badminton/shukeyu-net`，与 Java 版 `Shukeyu`、前端 `shukeyu-vue`、`shukeyu-wxapp` 同级。

## 框架选型结论

| 决策点 | 选择 | 理由 |
|---|---|---|
| 目标框架 | `net8.0` | 按项目要求使用 .NET 8；本机 SDK 8.0.424 / 运行时 8.0.30 已安装 |
| API 风格 | Controller-based ASP.NET Core | 近 100 个端点 + 统一鉴权/RBAC/操作日志/异常包装，Controller + 过滤器/中间件比 Minimal API 更易归类维护 |
| 数据访问 | EF Core 9 + Pomelo.EntityFrameworkCore.MySql 9 | 对应 MariaDB；全局查询过滤器天然映射 MyBatis-Plus 逻辑删除；常规 CRUD 无需手写 SQL |
| 缓存/会话 | StackExchange.Redis | 复刻 JWT 黑名单、RBAC 权限缓存；Redis 不可用时回源数据库 |
| 认证 | JWT Bearer（HMAC-SHA256） | 保持 `Authorization: Bearer` 与 72h 有效期；`sub=userId` |
| 密码哈希 | PBKDF2-SHA256（100k 次） | 比 Java 版 SHA-256+盐更强，注册与登录双方自洽 |
| 文档 | Swagger / OpenAPI | `/api/swagger`，Bearer 全局安全方案 |
| 图片 | ImageSharp | 上传落盘并生成 `_thumb.jpg`，兼容前端 SmartImage 约定 |
| AI / 赛事引擎 | 占位 | 后续用 `Microsoft.Extensions.AI` + SSE 复刻 `/api/ai/chat`；`TournamentEngine`/`RotationEngine` 暂留占位端点 |

**为什么不选 Minimal API / Dapper**：Minimal API 在少量端点时更简洁，但本项目横切逻辑（软鉴权白名单、角色权限、统一 `{code,message,data}` 异常）数量多，Controller 更直观；Dapper 适合复杂报表，但核心域 CRUD 用 EF Core 的变更跟踪与全局过滤器更省事，复杂查询可后续局部混合。

## 目录结构

```
src/ShukeyuNet.Api/
  Common/          统一响应、错误码、业务异常、异常中间件
  Configuration/   JWT / 上传 / Redis 配置模型
  Data/            EF Core 上下文、实体、SQL 迁移执行器
  Database/Migrations/  V1__core.sql + V2__site_config.sql + V3__domain_extensions.sql + V4__auth_ai.sql（IF NOT EXISTS，可与 Java Flyway 共存）
  Auth/            JWT 签发、密码哈希、当前用户、RBAC、黑名单
  Dtos/            请求/响应模型
  Services/        认证、验证码、微信登录、用户、装备库、我的装备、球局、编排引擎、轮排、赛事、对局结算、场地、认证题库、访问日志、统计、看板配置、俱乐部文化、Redis 积分榜、ELO、站点文案、AI 会话/知识库/网关、图片上传
  Controllers/     Auth / Users / GearItems / UserGear / Games / Rotation / Tournaments / Matches / Me / Courts / Verification / VisitLogs / Stats / DashboardConfig / CultureInfo / CultureTimeline / Ranking / Elo / Settings / Ai / Health
  Program.cs       启动管线（/api PathBase、JWT、Swagger、静态资源、迁移）
```

## 已实现端点（核心域）

- `GET /api/auth/captcha`、`GET /api/auth/name-check`、`POST /api/auth/register`、`POST /api/auth/login`、`POST /api/auth/wxlogin`、`GET /api/auth/me`、`POST/PUT /api/auth/profile`、`PUT /api/auth/password`、`POST /api/auth/avatar`、`POST /api/auth/logout`
- `GET /api/users`、`GET /api/users/roles`、`GET /api/users/roles/permissions`、`GET /api/users/{id}`、`GET /api/users/{id}/roles`、`PUT /api/users/{id}/roles`、`PUT /api/users/{id}/reset-password`（需 `user:manage`，固定重置为 123456）
- `GET /api/gear-items?keyword=&category=`（公开）、`GET /api/gear-items/manage`、`GET/PUT/DELETE /api/gear-items/{id}`、`POST /api/gear-items`
- `GET/POST/PUT/DELETE /api/user-gear`、`PUT /api/user-gear/reorder`、`GET /api/user-gear/photos`、`POST /api/user-gear/photos/upload`、`DELETE /api/user-gear/photos/{id}`
- `GET /api/games`、`GET /api/games/{id}`、`GET /api/games/manage`、`GET /api/games/my`、`GET /api/games/title-check`、`POST /api/games`、`PUT /api/games/{id}`、`DELETE /api/games/{id}`、`PUT /api/games/{id}/hide|unhide`、`POST /api/games/upload-cover`
- `POST /api/games/{id}/register`、`DELETE /api/games/{id}/register`、`GET /api/games/{id}/matches`、`POST /api/games/{id}/arrange`
- `POST /api/rotation/plan`、`POST /api/rotation/game/{gameId}`、`GET /api/rotation/game/{gameId}`
- `GET/POST /api/tournaments`、`GET /api/tournaments/{id}`、`GET /api/tournaments/{id}/bracket|matches|entries`、`GET /api/tournaments/manage`、`POST /api/tournaments/simulate`、`PUT /api/tournaments/{id}`、`POST /api/tournaments/{id}/draw`、`PUT /api/tournaments/{id}/cancel`、`POST /api/tournaments/{id}/entries`、`DELETE /api/tournaments/{id}/entries/{entryId}`、`PUT /api/tournaments/matches/{matchId}/score`
- `POST /api/matches`、`PUT /api/matches/{id}/score`、`GET /api/me/matches`、`GET /api/me/rating-history`
- `GET /api/courts`、`GET /api/courts/admin`、`POST/PUT/DELETE /api/courts`、`PUT /api/courts/{id}/toggle`
- `GET/POST/PUT/DELETE /api/verification/questions`、`GET /api/verification/random`、`POST /api/verification/submit`、`GET /api/visit-logs`
- `GET /api/stats/overview`、`GET/PUT /api/dashboard-config`（写需 `settings:manage`）
- `GET/PUT /api/culture-info`、`GET/POST/PUT/DELETE /api/culture-timeline`（写需 `settings:manage`）
- `GET /api/ranking?n=&type=`（Redis ZSet 热点读 + DB 回源）、`GET /api/ranking/rebuild`（重建三张榜）、`GET /api/elo/rules`、`POST /api/elo/simulate`
- `GET/PUT /api/settings/home-poem`、`GET/PUT /api/settings/home-notice`、`GET/PUT /api/settings/footer`、`GET/PUT /api/settings/culture-timeline`、`POST /api/settings/upload-notice-media`（写需 `settings:manage`）
- `GET /api/health`、`GET /api/ai/health?ping=`、`GET /api/ai/engines`
- `POST /api/ai/chat`（SSE：`meta → delta → done`）、`GET /api/ai/conversations`、`GET /api/ai/conversations/{id}`、`DELETE /api/ai/conversations/{id}`

响应契约保持 `{ "code": 0, "message": "ok", "data": ... }`，前端 `shukeyu-vue` / `shukeyu-wxapp` 的 `request` 层无需修改。

路由前缀由 `UsePathBase("/api")` 统一提供，Controller 只写相对路由（如 `[Route("stats")]`），对外仍是 `/api/stats/...`，不再出现 `/api/api/...`。

## 运行

```powershell
cd src/ShukeyuNet.Api
dotnet restore
dotnet build
dotnet run
```

启动后访问 `http://localhost:5000/api/swagger`。数据库脚本在启动时自动执行（记录表 `__shukeyu_schema_history`），默认连接串见 `appsettings.json`，可用环境变量 `ConnectionStrings__MariaDb` 覆盖。`Shukeyu__Jwt__Secret` 生产环境必须替换。

## 与 Java 版的迁移映射

| Java | .NET |
|---|---|
| Spring Boot Controller | ASP.NET Core Controller |
| `@RestControllerAdvice` + `ApiResponse` | `ApiExceptionMiddleware` + `ApiResponse<T>` |
| `AuthInterceptor` 软鉴权 | JWT Bearer 中间件（公开端点用 `[AllowAnonymous]`） |
| `UserContext` ThreadLocal | `IHttpContextAccessor` + `CurrentUser` |
| `PermissionService` + Redis 缓存 | 同名服务 + StackExchange.Redis |
| MyBatis-Plus `@TableLogic deleted` | EF Core 全局查询过滤器 `!Deleted` |
| Flyway `V{n}__*.sql` | `Database/Migrations/V*__*.sql` + `SqlMigrationRunner` |
| `ImageUtils` 缩略图 | ImageSharp `Resize(800,800)` |
| Spring AI SSE | `HttpClient` OpenAI 兼容流 + `IAsyncEnumerable`；知识库读 `ai/knowledge/*.md` |
| Java `TournamentEngine` | `TournamentEngineService`：Fisher-Yates 分组、轮转循环赛、竞赛排名、2 的幂签表、种子配对、季军赛/决赛推进 |

## 后续待移植

核心域已全部迁移完成。赛事已复刻 Java `TournamentEngine`：均摊抽签、轮转循环赛、竞赛排名晋级、2 的幂签表、种子配对、轮空、多轮淘汰、季军赛/决赛、最终名次与赛程树 `childMatchIds`。AI 已接入 OpenAI 兼容流式模型与内置知识库；未配置 `AI_API_KEY` 时使用占位回答。球局编排 1-8 方案与循环赛已移植；Redis 积分榜每 10 分钟全量校准，结算/回退即时同步。

后续如需继续，可做的是工程化增强：赛事抽签随机源可注入以便测试、AI 流式改为逐块实时下发、完整操作审计日志切面。
