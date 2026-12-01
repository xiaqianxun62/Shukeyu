using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

public sealed class GameService(AppDbContext db, ArrangeEngineService arrangeEngine)
{
    private static readonly string[] SchemeNames =
        ["自动", "全单打", "全混双", "全男双", "全女双", "混搭·混双优先", "混搭·同性别优先", "混双·纯随机", "全随机"];

    public async Task<List<GameDto>> ListAsync(int page, int size, string? keyword, bool includeVerified)
    {
        var query = db.Games.Where(x => !x.Hidden && (includeVerified || !x.IsVerified));
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = $"%{keyword.Trim()}%";
            query = query.Where(x => EF.Functions.Like(x.Title, kw));
        }
        var rows = await query.OrderByDescending(x => x.PlayDate).ThenBy(x => x.StartTime)
            .Skip((Math.Max(1, page) - 1) * Math.Max(1, size))
            .Take(Math.Clamp(size, 1, 100))
            .ToListAsync();
        return await ToDtosAsync(rows);
    }

    public async Task<List<GameDto>> ListForManageAsync()
    {
        var rows = await db.Games.OrderByDescending(x => x.CreateTime).ToListAsync();
        return await ToDtosAsync(rows);
    }

    public async Task<List<GameDto>> MyAsync(long userId)
    {
        var ids = await db.Registrations.Where(x => x.UserId == userId).Select(x => x.GameId).ToListAsync();
        var rows = await db.Games.Where(x => ids.Contains(x.Id))
            .OrderByDescending(x => x.PlayDate).ThenByDescending(x => x.StartTime).ToListAsync();
        return await ToDtosAsync(rows);
    }

    public async Task<GameDto> GetAsync(long id, bool includeHidden = false)
    {
        var row = await db.Games.FirstOrDefaultAsync(x => x.Id == id && (includeHidden || !x.Hidden))
                  ?? throw new BizException(ErrorCodes.NotFound, "球局不存在");
        return await ToDtoAsync(row);
    }

    public async Task<GameDto> CreateAsync(long creatorId, GameCreateRequest request)
    {
        Validate(request);
        var (playDate, startTime, endTime) = NormalizeSchedule(request);
        var row = new GameEntity
        {
            Title = request.Title.Trim(),
            Mode = request.Mode,
            Location = NullIfBlank(request.Location),
            Remark = NullIfBlank(request.Remark),
            CourtId = request.CourtId,
            PlayDate = playDate,
            StartTime = startTime,
            EndTime = endTime,
            MaxPlayers = request.MaxPlayers,
            CourtCount = request.CourtCount,
            Cover = NullIfBlank(request.Cover),
            IsVerified = request.IsVerified,
            Status = 0,
            CreatorId = creatorId,
            CreateTime = DateTime.Now,
            UpdateTime = DateTime.Now,
        };
        db.Games.Add(row);
        await db.SaveChangesAsync();
        return await ToDtoAsync(row);
    }

    public async Task<GameDto> UpdateAsync(long id, long userId, GameCreateRequest request, bool isAdmin)
    {
        var row = await FindEditableAsync(id, userId, isAdmin);
        Validate(request);
        var (playDate, startTime, endTime) = NormalizeSchedule(request);
        row.Title = request.Title.Trim();
        row.Mode = request.Mode;
        row.Location = NullIfBlank(request.Location);
        row.Remark = NullIfBlank(request.Remark);
        row.CourtId = request.CourtId;
        row.PlayDate = playDate;
        row.StartTime = startTime;
        row.EndTime = endTime;
        row.MaxPlayers = request.MaxPlayers;
        row.CourtCount = request.CourtCount;
        row.Cover = NullIfBlank(request.Cover);
        row.IsVerified = request.IsVerified;
        row.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        return await ToDtoAsync(row);
    }

    public async Task DeleteAsync(long id, long userId, bool isAdmin)
    {
        var row = await FindEditableAsync(id, userId, isAdmin);
        row.Deleted = true;
        row.UpdateTime = DateTime.Now;
        foreach (var registration in await db.Registrations.Where(x => x.GameId == id).ToListAsync())
        {
            registration.Deleted = true;
        }
        foreach (var match in await db.Matches.Where(x => x.GameId == id).ToListAsync())
        {
            match.Deleted = true;
        }
        await db.SaveChangesAsync();
    }

    public async Task SetHiddenAsync(long id, long userId, bool hidden, bool isAdmin)
    {
        var row = await db.Games.FirstOrDefaultAsync(x => x.Id == id)
                  ?? throw new BizException(ErrorCodes.NotFound, "球局不存在");
        if (!isAdmin && row.CreatorId != userId)
        {
            throw new BizException(ErrorCodes.Forbidden, "仅发起人或管理员可操作");
        }
        row.Hidden = hidden;
        row.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
    }

    public async Task<bool> TitleAvailableAsync(string title, long? excludeId) =>
        !await db.Games.AnyAsync(x => x.Title == title.Trim() && (!excludeId.HasValue || x.Id != excludeId.Value));

    public async Task<bool> IsVerifiedUserAsync(long? userId)
    {
        if (!userId.HasValue) return false;
        return await db.Users.AnyAsync(x => x.Id == userId.Value && x.IsVerified);
    }

    public async Task<GameDto> RegisterAsync(long gameId, long userId)
    {
        var game = await db.Games.FirstOrDefaultAsync(x => x.Id == gameId)
                   ?? throw new BizException(ErrorCodes.NotFound, "球局不存在");
        if (game.Status != 0)
        {
            throw new BizException(2002, "球局状态不允许报名");
        }
        if (await db.Registrations.AnyAsync(x => x.GameId == gameId && x.UserId == userId))
        {
            throw new BizException(ErrorCodes.AlreadyRegistered, "已报名该球局");
        }
        if (await db.Registrations.CountAsync(x => x.GameId == gameId) >= game.MaxPlayers)
        {
            throw new BizException(ErrorCodes.GameFull, "球局人数已满");
        }
        var user = await db.Users.FirstOrDefaultAsync(x => x.Id == userId)
                   ?? throw new BizException(ErrorCodes.NotFound, "用户不存在");
        db.Registrations.Add(new Registration
        {
            GameId = gameId,
            UserId = userId,
            Gender = user.Gender,
            Rating = user.Rating,
            CreateTime = DateTime.Now,
        });
        await db.SaveChangesAsync();
        return await ToDtoAsync(game);
    }

    public async Task<GameDto> CancelRegistrationAsync(long gameId, long userId)
    {
        var row = await db.Registrations.FirstOrDefaultAsync(x => x.GameId == gameId && x.UserId == userId)
                  ?? throw new BizException(2004, "尚未报名该球局");
        row.Deleted = true;
        await db.SaveChangesAsync();
        return await GetAsync(gameId, true);
    }

    public async Task<GameMatchesDto> MatchesAsync(long gameId)
    {
        var game = await db.Games.FirstOrDefaultAsync(x => x.Id == gameId)
                   ?? throw new BizException(ErrorCodes.NotFound, "球局不存在");
        var matches = await db.Matches.Where(x => x.GameId == gameId)
            .OrderBy(x => x.RoundNo).ThenBy(x => x.Court).ThenBy(x => x.Id).ToListAsync();
        var userIds = matches.SelectMany(x => ParseIds(x.TeamA).Concat(ParseIds(x.TeamB)))
            .Concat(matches.Where(x => x.RefereeId.HasValue).Select(x => x.RefereeId!.Value))
            .Distinct().ToList();
        var users = await db.Users.Where(x => userIds.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x);
        var logs = await db.MatchScoreLogs.Where(x => x.GameId == gameId)
            .OrderBy(x => x.CreateTime).ToListAsync();
        var logUsers = logs.Select(x => x.OperatorId).Distinct().ToList();
        var operators = await db.Users.Where(x => logUsers.Contains(x.Id))
            .ToDictionaryAsync(x => x.Id, x => x);

        var items = matches.Select(match =>
        {
            var teamA = ParseIds(match.TeamA);
            var teamB = ParseIds(match.TeamB);
            var referee = match.RefereeId.HasValue && users.TryGetValue(match.RefereeId.Value, out var r) ? r : null;
            return new GameMatchItemDto(
                match.Id, match.Format,
                TeamFormatName(teamA, users), TeamFormatName(teamB, users),
                teamA, teamB,
                teamA.Select(id => DisplayName(users.GetValueOrDefault(id))).ToList(),
                teamB.Select(id => DisplayName(users.GetValueOrDefault(id))).ToList(),
                match.ScoreA, match.ScoreB, match.Winner, match.SettleStatus > 0,
                match.RefereeId, referee is null ? null : DisplayName(referee),
                logs.Where(x => x.MatchId == match.Id).Select(log =>
                {
                    var op = operators.GetValueOrDefault(log.OperatorId);
                    return new ScoreLogDto(log.OperatorId, DisplayName(op), op?.Avatar, log.Action,
                        log.ScoreA, log.ScoreB, log.PrevScoreA, log.PrevScoreB, log.CreateTime);
                }).ToList());
        }).ToList();

        return new GameMatchesDto(
            game.Id, game.Status, game.SchemeId,
            game.SchemeId.HasValue && game.SchemeId.Value < SchemeNames.Length ? SchemeNames[game.SchemeId.Value] : null,
            items.Count(x => x.Winner > 0), items.Count, items);
    }

    public async Task<ArrangeResponseDto> ArrangeAsync(long gameId, ArrangeRequest? request, long operatorId, bool isAdmin)
    {
        var game = await db.Games.FirstOrDefaultAsync(x => x.Id == gameId)
                   ?? throw new BizException(ErrorCodes.NotFound, "球局不存在");
        if (game.CreatorId != operatorId && !isAdmin)
        {
            throw new BizException(ErrorCodes.Forbidden, "仅发起人或管理员可编排");
        }
        if (game.Status != 0)
        {
            throw new BizException(2002, "仅报名中的球局可编排");
        }
        if (await db.Matches.AnyAsync(x => x.GameId == gameId && x.Winner != 0))
        {
            throw new BizException(2002, "已有比赛结果，不能重新编排");
        }

        var players = await (from r in db.Registrations
                             join u in db.Users on r.UserId equals u.Id
                             where r.GameId == gameId
                             orderby u.Rating descending, u.Id
                             select u).ToListAsync();
        var enginePlayers = players.Select(x => new ArrangeEngineService.Player(x.Id, x.Gender, x.Rating)).ToList();
        var result = arrangeEngine.Arrange(enginePlayers, request?.SchemeId, request?.RoundRobin == true);

        foreach (var old in await db.Matches.Where(x => x.GameId == gameId && x.Winner == 0).ToListAsync())
        {
            old.Deleted = true;
        }

        var now = DateTime.Now;
        var matchItems = new List<ArrangeMatchDto>();
        foreach (var match in result.Matches)
        {
            db.Matches.Add(new MatchGame
            {
                GameId = gameId,
                Format = match.Format,
                RoundNo = 0,
                Court = 0,
                TeamA = string.Join(',', match.TeamA),
                TeamB = string.Join(',', match.TeamB),
                ScoreA = 0,
                ScoreB = 0,
                Winner = 0,
                SettleStatus = 0,
                CreateTime = now,
                UpdateTime = now,
            });
            matchItems.Add(new ArrangeMatchDto(match.Format, match.TeamA, match.TeamB));
        }

        game.Status = 1;
        game.SchemeId = result.SchemeId;
        game.UpdateTime = now;
        await db.SaveChangesAsync();
        return new ArrangeResponseDto(gameId, result.SchemeId, result.SchemeName, result.RoundRobin, matchItems);
    }

    private async Task<GameEntity> FindEditableAsync(long id, long userId, bool isAdmin)
    {
        var row = await db.Games.FirstOrDefaultAsync(x => x.Id == id)
                  ?? throw new BizException(ErrorCodes.NotFound, "球局不存在");
        if (!isAdmin && row.CreatorId != userId)
        {
            throw new BizException(ErrorCodes.Forbidden, "仅发起人可操作");
        }
        if (row.Status != 0)
        {
            throw new BizException(2002, "仅报名中的球局可修改");
        }
        return row;
    }

    private async Task<List<GameDto>> ToDtosAsync(IEnumerable<GameEntity> rows)
    {
        var result = new List<GameDto>();
        foreach (var row in rows) result.Add(await ToDtoAsync(row));
        return result;
    }

    private async Task<GameDto> ToDtoAsync(GameEntity x)
    {
        var creator = await db.Users.FirstOrDefaultAsync(u => u.Id == x.CreatorId);
        var court = x.CourtId.HasValue ? await db.Courts.FirstOrDefaultAsync(c => c.Id == x.CourtId.Value) : null;
        var registrations = await (from r in db.Registrations
                                   join u in db.Users on r.UserId equals u.Id
                                   where r.GameId == x.Id
                                   orderby r.CreateTime
                                   select new { r, u }).ToListAsync();
        return new GameDto(
            x.Id, x.Title, x.Mode, x.Location, x.CourtId, court?.Name, court?.Lat, court?.Lng, x.Remark,
            x.PlayDate, x.StartTime, x.EndTime, x.MaxPlayers, x.CourtCount, x.SchemeId, x.Status, x.CreatorId,
            x.Hidden ? 1 : 0, x.IsVerified ? 1 : 0,
            creator is null ? null : DisplayName(creator), creator?.Avatar, creator?.Gender, creator?.Rating,
            x.Cover, registrations.Count,
            registrations.Select(item => new RegistrationItemDto(item.u.Id, item.u.Name, item.u.Avatar, item.u.Gender, item.u.Rating)).ToList());
    }

    private static void Validate(GameCreateRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title)) throw new BizException(ErrorCodes.ParamError, "球局标题不能为空");
        if (request.MaxPlayers < 4 || request.MaxPlayers > 40) throw new BizException(ErrorCodes.ParamError, "人数上限需为 4-40");
        if (request.CourtCount < 1 || request.CourtCount > 20) throw new BizException(ErrorCodes.ParamError, "场地数量需为 1-20");
        if (request.Mode == 0 && (!request.PlayDate.HasValue || !request.StartTime.HasValue))
        {
            throw new BizException(ErrorCodes.ParamError, "预报名球局需要日期和开始时间");
        }
    }

    private static (DateOnly?, TimeSpan?, TimeSpan?) NormalizeSchedule(GameCreateRequest request) =>
        request.Mode == 1
            ? (DateOnly.FromDateTime(DateTime.Today), null, null)
            : (request.PlayDate, request.StartTime, request.EndTime);

    private static int AutoScheme(List<UserEntity> players)
    {
        var hasMale = players.Any(x => x.Gender == 1);
        var hasFemale = players.Any(x => x.Gender == 2);
        if (hasMale && hasFemale) return 2;
        return hasMale ? 3 : 4;
    }

    private static int SchemeFormat(int schemeId) => schemeId switch
    {
        2 or 5 or 7 or 8 => 2,
        3 => 3,
        4 => 4,
        _ => 1,
    };

    private static List<List<UserEntity>> BuildTeams(List<UserEntity> players, int format, int schemeId)
    {
        var teams = new List<List<UserEntity>>();
        if (format == 1)
        {
            for (var i = 0; i + 1 < players.Count; i += 2) teams.Add([players[i], players[i + 1]]);
            return teams;
        }

        if (format == 2)
        {
            var males = players.Where(x => x.Gender == 1).ToList();
            var females = players.Where(x => x.Gender == 2).ToList();
            if (schemeId == 8)
            {
                var all = players.OrderBy(_ => Random.Shared.Next()).ToList();
                for (var i = 0; i + 1 < all.Count; i += 2) teams.Add([all[i], all[i + 1]]);
                return teams;
            }
            var pairCount = Math.Min(males.Count, females.Count);
            for (var i = 0; i < pairCount; i++) teams.Add([males[i], females[i]]);
            var rest = males.Skip(pairCount).Concat(females.Skip(pairCount)).ToList();
            for (var i = 0; i + 1 < rest.Count; i += 2) teams.Add([rest[i], rest[i + 1]]);
            return teams;
        }

        var gender = format == 3 ? 1 : 2;
        var same = players.Where(x => x.Gender == gender).ToList();
        for (var i = 0; i + 3 < same.Count; i += 4) teams.Add(same.Skip(i).Take(4).ToList());
        return teams;
    }

    private static int FormatOfTeam(List<UserEntity> team, List<UserEntity> all)
    {
        if (team.Count == 1) return 1;
        var genders = team.Select(x => x.Gender).Distinct().ToList();
        return genders.Count > 1 ? 4 : genders[0] == 1 ? 2 : 3;
    }

    private static string TeamFormatName(List<long> ids, Dictionary<long, UserEntity> users)
    {
        if (ids.Count == 0) return "";
        if (ids.Count == 1) return "单打";
        var genders = ids.Where(users.ContainsKey).Select(id => users[id].Gender).Distinct().ToList();
        if (genders.Count == 0) return "";
        if (genders.Count > 1) return "混双";
        return genders[0] == 1 ? "男双" : "女双";
    }

    private static string DisplayName(UserEntity? user)
    {
        if (user is null) return "球友";
        return string.IsNullOrWhiteSpace(user.Nickname) ? user.Name : user.Nickname.Trim();
    }

    private static List<long> ParseIds(string? raw) =>
        string.IsNullOrWhiteSpace(raw)
            ? []
            : raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => long.TryParse(x.Trim(), out var id) ? id : 0)
                .Where(x => x > 0).ToList();

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
