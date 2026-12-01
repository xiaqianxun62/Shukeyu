using Microsoft.EntityFrameworkCore;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Dtos;

namespace ShukeyuNet.Api.Services;

/// <summary>赛事服务：小组循环、淘汰赛、季军赛/决赛、赛程树与名次推进。</summary>
public sealed class TournamentService(
    AppDbContext db,
    TournamentEngineService engine,
    PermissionService permissions)
{
    public async Task<object> ListAsync(long? userId)
    {
        var rows = await db.Tournaments.Where(x => !x.Deleted && x.Status != 4)
            .OrderByDescending(x => x.PlayDate).ThenByDescending(x => x.Id).ToListAsync();
        var entries = await db.TournamentEntries.Where(x => !x.Deleted).ToListAsync();
        var users = await db.Users.ToDictionaryAsync(x => x.Id, x => x);
        return rows.Select(t =>
        {
            var formats = ParseFormats(t.FormatList);
            var mine = userId.HasValue && entries.Any(x => x.TournamentId == t.Id && x.UserId == userId.Value);
            return new
            {
                id = t.Id,
                title = t.Title,
                location = t.Location,
                playDate = t.PlayDate?.ToString("yyyy-MM-dd"),
                status = t.Status,
                statusText = StatusText(t.Status),
                formats,
                formatNames = formats.Select(FormatName).ToList(),
                entryCount = entries.Count(x => x.TournamentId == t.Id),
                maxEntries = t.MaxEntries,
                maxPeople = t.MaxEntries * formats.Max(f => TeamSize(f)),
                joined = mine,
                championName = NameOfEntry(t.ChampionEntryId, entries, users),
            };
        }).ToList();
    }

    public async Task<object> DetailAsync(long id, long? userId, bool admin)
    {
        var t = await FindAsync(id);
        var entries = await db.TournamentEntries.Where(x => x.TournamentId == id && !x.Deleted).ToListAsync();
        var users = await db.Users.ToDictionaryAsync(x => x.Id, x => x);
        var groupCounts = await db.TournamentGroups.Where(x => x.TournamentId == id)
            .GroupBy(x => x.Format)
            .Select(x => new { Format = x.Key, Count = x.Count() })
            .ToDictionaryAsync(x => x.Format, x => x.Count);
        var formats = ParseFormats(t.FormatList).Select(f =>
        {
            var count = entries.Count(x => x.Format == f);
            return new
            {
                format = f,
                formatName = FormatName(f),
                teamSize = TeamSize(f),
                entryCount = count,
                maxEntries = t.MaxEntries,
                maxPeople = t.MaxEntries * TeamSize(f),
                full = count >= t.MaxEntries,
                joined = userId.HasValue && entries.Any(x => x.Format == f && x.UserId == userId.Value),
                groupCount = groupCounts.GetValueOrDefault(f),
            };
        }).ToList();

        var podium = new[] { (rank: 1, id: t.ChampionEntryId), (rank: 2, id: t.RunnerUpEntryId),
            (rank: 3, id: t.ThirdEntryId), (rank: 4, id: t.FourthEntryId) }
            .Where(x => x.id.HasValue)
            .Select(x =>
            {
                var entry = entries.FirstOrDefault(e => e.Id == (x.id ?? 0));
                return entry is null ? null : new
                {
                    rank = x.rank,
                    rankName = x.rank switch { 1 => "冠军", 2 => "亚军", 3 => "季军", _ => "第四名" },
                    format = entry.Format,
                    formatName = FormatName(entry.Format),
                    name = TeamName(entry, users),
                    members = TeamMembers(entry, users),
                };
            }).Where(x => x is not null).ToList();

        return new
        {
            id = t.Id,
            title = t.Title,
            location = t.Location,
            locationName = t.Location,
            playDate = t.PlayDate?.ToString("yyyy-MM-dd"),
            remark = t.Remark,
            status = t.Status,
            statusText = StatusText(t.Status),
            groupSize = t.GroupSize,
            advancePerGroup = t.AdvancePerGroup,
            maxEntries = t.MaxEntries,
            drawn = t.Status >= 1,
            admin,
            openForEntry = t.Status == 0,
            formats,
            podium,
        };
    }

    public async Task<object> BracketAsync(long id, long? userId)
    {
        var t = await FindAsync(id);
        var entries = await db.TournamentEntries.Where(x => x.TournamentId == id && !x.Deleted).ToListAsync();
        var groups = await db.TournamentGroups.Where(x => x.TournamentId == id)
            .OrderBy(x => x.Seq).ToListAsync();
        var matches = await db.TournamentMatches.Where(x => x.TournamentId == id).ToListAsync();
        var users = await db.Users.ToDictionaryAsync(x => x.Id, x => x);
        var referees = await db.Users.ToDictionaryAsync(x => x.Id, x => x.Name);

        var formats = ParseFormats(t.FormatList).Select(f =>
        {
            var formatEntries = entries.Where(x => x.Format == f).ToList();
            var groupBoards = groups.Where(x => x.Format == f).Select(g =>
            {
                var groupEntries = formatEntries.Where(x => x.GroupId == g.Id)
                    .OrderBy(x => x.GroupRank).ThenBy(x => x.Id).ToList();
                var groupMatches = matches.Where(x => x.Stage == 1 && x.GroupId == g.Id)
                    .OrderBy(x => x.RoundNo).ThenBy(x => x.MatchNo).ToList();
                return new
                {
                    groupId = g.Id,
                    groupNo = g.GroupNo,
                    entryCount = g.EntryCount,
                    status = g.Status,
                    standings = groupEntries.Select(e => new
                    {
                        entryId = e.Id,
                        name = TeamName(e, users),
                        members = TeamMembers(e, users),
                        rank = e.GroupRank ?? 0,
                        win = e.GroupWin,
                        loss = e.GroupLoss,
                        pointDiff = e.GroupPointDiff,
                        advance = e.Advance,
                    }).ToList(),
                    matches = MatchItems(groupMatches, formatEntries, users, referees, userId),
                };
            }).ToList();

            var rounds = new List<TournamentRoundView>();
            rounds.AddRange(RoundBoards(matches.Where(x => x.Format == f && x.Stage == 2),
                formatEntries, users, referees, userId));
            rounds.AddRange(RoundBoards(matches.Where(x => x.Format == f && x.Stage == 3),
                formatEntries, users, referees, userId));
            rounds.AddRange(RoundBoards(matches.Where(x => x.Format == f && x.Stage == 4),
                formatEntries, users, referees, userId));
            FillChildMatchIds(rounds);

            return new
            {
                format = f,
                formatName = FormatName(f),
                groups = groupBoards,
                knockouts = rounds,
                ranking = formatEntries.Where(x => x.FinalRank.HasValue)
                    .OrderBy(x => x.FinalRank).ThenBy(x => x.Id)
                    .Select(x => new
                    {
                        rank = x.FinalRank!.Value,
                        entryId = x.Id,
                        name = TeamName(x, users),
                        members = TeamMembers(x, users),
                        groupNo = x.GroupNo,
                        eliminatedText = EliminatedText(x),
                    }).ToList(),
                alive = formatEntries.Where(x => !x.FinalRank.HasValue && x.Status != 0)
                    .Select(x => new
                    {
                        entryId = x.Id,
                        name = TeamName(x, users),
                        members = TeamMembers(x, users),
                        groupNo = x.GroupNo,
                        advance = (bool?)x.Advance,
                        finalRank = x.FinalRank,
                    }).ToList(),
            };
        }).ToList();

        return new { id = t.Id, title = t.Title, status = t.Status, statusText = StatusText(t.Status), formats };
    }

    public async Task<object> MatchesAsync(long id, long? userId, bool admin)
    {
        var t = await FindAsync(id);
        foreach (var format in ParseFormats(t.FormatList)) await AdvanceKnockoutRoundsAsync(t, format);
        var entries = await db.TournamentEntries.Where(x => x.TournamentId == id && !x.Deleted).ToListAsync();
        var matches = await db.TournamentMatches.Where(x => x.TournamentId == id).ToListAsync();
        var users = await db.Users.ToDictionaryAsync(x => x.Id, x => x);
        var referees = await db.Users.ToDictionaryAsync(x => x.Id, x => x.Name);

        var formats = ParseFormats(t.FormatList).Select(f =>
        {
            var source = matches.Where(x => x.Format == f && x.TeamA.HasValue && x.TeamB.HasValue)
                .OrderBy(x => x.Stage).ThenBy(x => x.RoundNo).ThenBy(x => x.MatchNo).ToList();
            var items = MatchItems(source, entries, users, referees, userId);
            return new
            {
                format = f,
                formatName = FormatName(f),
                pending = items.Where(x => !x.Finished).ToList(),
                done = items.Where(x => x.Finished).OrderByDescending(x => x.Id).ToList(),
            };
        }).ToList();
        return new { id = t.Id, title = t.Title, status = t.Status, statusText = StatusText(t.Status), admin, formats };
    }

    public async Task<object> ManageListAsync(int? status, string? keyword)
    {
        var query = db.Tournaments.Where(x => !x.Deleted);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = $"%{keyword.Trim()}%";
            query = query.Where(x => EF.Functions.Like(x.Title, kw));
        }
        var rows = await query.OrderByDescending(x => x.Id).ToListAsync();
        var entries = await db.TournamentEntries.Where(x => !x.Deleted).ToListAsync();
        var matches = await db.TournamentMatches.ToListAsync();
        var users = await db.Users.ToDictionaryAsync(x => x.Id, x => x);
        return rows.Select(t =>
        {
            var formats = ParseFormats(t.FormatList);
            return new
            {
                id = t.Id,
                title = t.Title,
                location = t.Location,
                playDate = t.PlayDate?.ToString("yyyy-MM-dd"),
                remark = t.Remark,
                status = t.Status,
                statusText = StatusText(t.Status),
                formats,
                formatNames = formats.Select(FormatName).ToList(),
                groupSize = t.GroupSize,
                advancePerGroup = t.AdvancePerGroup,
                maxEntries = t.MaxEntries,
                groupRounds = t.GroupRounds,
                knockoutRounds = t.KnockoutRounds,
                entryCount = entries.Count(x => x.TournamentId == t.Id),
                creatorId = t.CreatorId,
                creatorName = users.GetValueOrDefault(t.CreatorId)?.Name ?? "",
                drawn = t.Status >= 1,
                championName = NameOfEntry(t.ChampionEntryId, entries, users),
                createTime = t.CreateTime,
                formatCounts = formats.Select(f => FormatCount(t, f, entries, matches)).ToList(),
            };
        }).ToList();
    }

    public async Task<object> EntriesAsync(long id)
    {
        var entries = await db.TournamentEntries.Where(x => x.TournamentId == id && !x.Deleted)
            .OrderBy(x => x.Format).ThenBy(x => x.SeedNo).ThenBy(x => x.Id).ToListAsync();
        var users = await db.Users.ToDictionaryAsync(x => x.Id, x => x);
        return entries.Select(e => new
        {
            entryId = e.Id,
            tournamentId = e.TournamentId,
            format = e.Format,
            formatName = FormatName(e.Format),
            name = TeamName(e, users),
            members = TeamMembers(e, users),
            contact = e.Contact,
            seedNo = e.SeedNo,
            groupNo = e.GroupNo,
            groupRank = e.GroupRank,
            groupWin = e.GroupWin,
            groupLoss = e.GroupLoss,
            groupPointDiff = e.GroupPointDiff,
            advance = e.Advance,
            status = e.Status,
            statusText = e.Status switch { 0 => "已报名", 1 => "已抽签", 2 => "仍在赛", _ => "已淘汰" },
            eliminatedStage = e.EliminatedStage,
            finalRank = e.FinalRank,
            createTime = e.CreateTime,
        }).ToList();
    }

    public async Task<object> CreateAsync(long userId, TournamentForm form)
    {
        if (string.IsNullOrWhiteSpace(form.Title)) throw new BizException(ErrorCodes.ParamError, "赛事名称不能为空");
        var formats = NormalizeFormats(form.Formats);
        var now = DateTime.Now;
        var t = new Tournament
        {
            Title = form.Title.Trim(), Location = NullIfBlank(form.Location), CourtId = form.CourtId,
            PlayDate = form.PlayDate, Remark = NullIfBlank(form.Remark), FormatList = string.Join(',', formats),
            GroupSize = Math.Clamp(form.GroupSize, 2, 16),
            AdvancePerGroup = Math.Clamp(form.AdvancePerGroup, 1, Math.Max(1, form.GroupSize - 1)),
            MaxEntries = Math.Clamp(form.MaxEntries, 2, 256),
            GroupRounds = Math.Max(0, form.GroupRounds), KnockoutRounds = Math.Max(0, form.KnockoutRounds),
            Status = 0, CreatorId = userId, CreateTime = now, UpdateTime = now,
        };
        db.Tournaments.Add(t);
        await db.SaveChangesAsync();
        return new { tournamentId = t.Id };
    }

    public async Task<object> UpdateAsync(long id, TournamentForm form)
    {
        var t = await FindAsync(id);
        t.Title = form.Title.Trim();
        t.Location = NullIfBlank(form.Location);
        t.CourtId = form.CourtId;
        t.PlayDate = form.PlayDate;
        t.Remark = NullIfBlank(form.Remark);
        if (t.Status == 0)
        {
            t.FormatList = string.Join(',', NormalizeFormats(form.Formats));
            t.GroupSize = Math.Clamp(form.GroupSize, 2, 16);
            t.AdvancePerGroup = Math.Clamp(form.AdvancePerGroup, 1, Math.Max(1, form.GroupSize - 1));
            t.MaxEntries = Math.Clamp(form.MaxEntries, 2, 256);
            t.GroupRounds = Math.Max(0, form.GroupRounds);
            t.KnockoutRounds = Math.Max(0, form.KnockoutRounds);
        }
        t.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        return new { id = t.Id, title = t.Title, configLocked = t.Status != 0 };
    }

    public async Task<object> DrawAsync(long id)
    {
        var t = await FindAsync(id);
        if (t.Status != 0) throw new BizException(ErrorCodes.ParamError, "赛事已抽签，不能重复抽签");
        var formats = ParseFormats(t.FormatList);
        var allEntries = await db.TournamentEntries.Where(x => x.TournamentId == id && !x.Deleted).ToListAsync();
        var plan = new List<(int Format, List<List<long>> Groups, List<List<TournamentEngineService.Pair>> Schedule)>();

        foreach (var format in formats)
        {
            var ids = allEntries.Where(x => x.Format == format).Select(x => x.Id).ToList();
            if (ids.Count < 2) continue;
            var drawn = engine.DrawGroups(ids, t.GroupSize);
            var advanceTotal = drawn.Count * t.AdvancePerGroup;
            if (t.KnockoutRounds <= 0) engine.KnockoutSize(advanceTotal);
            else if (engine.KnockoutBracketSize(advanceTotal, t.KnockoutRounds) > 256)
                throw new BizException(ErrorCodes.ParamError, "淘汰赛规模超过 256");

            var schedule = new List<List<TournamentEngineService.Pair>>();
            foreach (var group in drawn)
            {
                var fullRounds = engine.GroupRounds(group.Count);
                if (t.GroupRounds > fullRounds * 3)
                    throw new BizException(ErrorCodes.ParamError, "小组赛轮数超过上限");
                schedule.AddRange(engine.RoundRobin(group, t.GroupRounds));
            }
            plan.Add((format, drawn, schedule));
        }

        foreach (var oldGroup in await db.TournamentGroups.Where(x => x.TournamentId == id).ToListAsync())
            db.TournamentGroups.Remove(oldGroup);
        foreach (var oldMatch in await db.TournamentMatches.Where(x => x.TournamentId == id).ToListAsync())
            db.TournamentMatches.Remove(oldMatch);
        await db.SaveChangesAsync();

        var summary = new List<object>();
        var now = DateTime.Now;
        foreach (var item in plan)
        {
            for (var g = 0; g < item.Groups.Count; g++)
            {
                var group = new TournamentGroup
                {
                    TournamentId = id, Format = item.Format, GroupNo = engine.GroupNo(g + 1),
                    Seq = g + 1, EntryCount = item.Groups[g].Count, Status = 0,
                    CreateTime = now, UpdateTime = now,
                };
                db.TournamentGroups.Add(group);
                await db.SaveChangesAsync();
                for (var j = 0; j < item.Groups[g].Count; j++)
                {
                    var entry = allEntries.First(x => x.Id == item.Groups[g][j]);
                    entry.GroupId = group.Id;
                    entry.GroupNo = group.GroupNo;
                    entry.SeedNo = j + 1;
                    entry.GroupWin = 0;
                    entry.GroupLoss = 0;
                    entry.GroupPointDiff = 0;
                    entry.GroupRank = null;
                    entry.Advance = false;
                    entry.Status = 1;
                }
            }
            var roundCursor = 0;
            foreach (var group in item.Groups)
            {
                var groupId = await db.TournamentGroups
                    .Where(x => x.TournamentId == id && x.Format == item.Format)
                    .OrderBy(x => x.Seq).Skip(item.Groups.IndexOf(group)).Select(x => x.Id).FirstAsync();
                var groupRounds = engine.GroupRounds(group.Count);
                for (var r = 0; r < groupRounds; r++)
                {
                    var pairs = roundCursor < item.Schedule.Count ? item.Schedule[roundCursor++] : [];
                    for (var k = 0; k < pairs.Count; k++)
                    {
                        db.TournamentMatches.Add(new TournamentMatch
                        {
                            TournamentId = id, Format = item.Format, GroupId = groupId,
                            Stage = 1, RoundNo = r + 1, RoundSize = group.Count,
                            MatchNo = k + 1, Court = k + 1, TeamA = pairs[k].A, TeamB = pairs[k].B,
                            Winner = 0, CreateTime = now, UpdateTime = now,
                        });
                    }
                }
            }
            var advanceTotal = item.Groups.Count * t.AdvancePerGroup;
            summary.Add(new
            {
                format = item.Format,
                formatName = FormatName(item.Format),
                entryCount = item.Groups.Sum(x => x.Count),
                groupCount = item.Groups.Count,
                knockoutSize = engine.KnockoutBracketSize(advanceTotal, t.KnockoutRounds),
            });
        }

        t.Status = 1;
        t.UpdateTime = now;
        await db.SaveChangesAsync();
        return new { tournamentId = id, formats = summary };
    }

    public async Task CancelAsync(long id)
    {
        var t = await FindAsync(id);
        t.Status = 4;
        t.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
    }

    public async Task RemoveEntryAsync(long tournamentId, long entryId, bool admin)
    {
        var entry = await db.TournamentEntries.FirstOrDefaultAsync(x => x.Id == entryId && x.TournamentId == tournamentId)
                     ?? throw new BizException(ErrorCodes.NotFound, "参赛记录不存在");
        var t = await FindAsync(tournamentId);
        if (t.Status >= 2 && !admin) throw new BizException(ErrorCodes.Forbidden, "抽签后仅管理员可移出选手");
        entry.Deleted = true;
        entry.ActiveMarker = null;
        await db.SaveChangesAsync();
    }

    public async Task<object> EntryAsync(long tournamentId, long userId, TournamentEntryRequest request)
    {
        var t = await FindAsync(tournamentId);
        if (t.Status != 0) throw new BizException(ErrorCodes.ParamError, "赛事已停止报名");
        if (!ParseFormats(t.FormatList).Contains(request.Format)) throw new BizException(ErrorCodes.ParamError, "该组别未开设");
        if (await db.TournamentEntries.CountAsync(x => x.TournamentId == tournamentId && x.Format == request.Format) >= t.MaxEntries)
            throw new BizException(ErrorCodes.ParamError, "该组别已满");
        if (await db.TournamentEntries.AnyAsync(x => x.TournamentId == tournamentId && x.Format == request.Format && x.UserId == userId))
            throw new BizException(ErrorCodes.AlreadyRegistered, "已报名该组别");
        if (TeamSize(request.Format) == 2 && !request.PartnerId.HasValue)
            throw new BizException(ErrorCodes.ParamError, "双打组别需要选择搭档");
        var now = DateTime.Now;
        var entry = new TournamentEntry
        {
            TournamentId = tournamentId, Format = request.Format, UserId = userId,
            PartnerId = request.PartnerId, Contact = NullIfBlank(request.Contact),
            ActiveMarker = 1, Status = 0, CreateTime = now, UpdateTime = now,
        };
        db.TournamentEntries.Add(entry);
        await db.SaveChangesAsync();
        return new { entryId = entry.Id };
    }

    public async Task<object> LookupPartnerAsync(string account)
    {
        var user = await db.Users.FirstOrDefaultAsync(x => x.Account == account && !x.Deleted)
                   ?? throw new BizException(ErrorCodes.NotFound, "未找到该账号");
        return new { userId = user.Id, name = user.Name, nickname = user.Nickname, avatar = user.Avatar, gender = user.Gender };
    }

    public async Task<object> ScoreAsync(long matchId, TournamentScoreRequest request, long operatorId)
    {
        var match = await db.TournamentMatches.FirstOrDefaultAsync(x => x.Id == matchId)
                    ?? throw new BizException(ErrorCodes.NotFound, "对阵不存在");
        var t = await FindAsync(match.TournamentId);
        if (t.Status == 4) throw new BizException(ErrorCodes.ParamError, "赛事已取消");
        var codes = await permissions.GetCodesAsync(operatorId);
        var isAdmin = codes.Contains(PermissionService.ManageTournament) || t.CreatorId == operatorId;
        if (!isAdmin && !await IsParticipantAsync(match, operatorId))
            throw new BizException(ErrorCodes.Forbidden, "仅参赛方或管理员可录入比分");

        if (request.Winner == 0) return await RevokeAsync(match, t, operatorId);
        if (request.Winner is not (1 or 2)) throw new BizException(ErrorCodes.ParamError, "胜方不合法");
        if (request.ScoreA.HasValue && request.ScoreB.HasValue && request.ScoreA == request.ScoreB)
            throw new BizException(ErrorCodes.ParamError, "双方比分不能相同");

        var first = match.Winner == 0;
        match.Winner = request.Winner;
        match.ScoreA = request.ScoreA.HasValue ? (short)request.ScoreA.Value : null;
        match.ScoreB = request.ScoreB.HasValue ? (short)request.ScoreB.Value : null;
        if (first) match.RefereeId = operatorId;
        match.UpdateTime = DateTime.Now;
        if (t.Status == 1) t.Status = 2;

        switch (match.Stage)
        {
            case 1: await ApplyGroupScoreAsync(match, t); break;
            case 2: await ApplyKnockoutScoreAsync(match, t); break;
            case 3: await ApplyBronzeScoreAsync(match, t); break;
            case 4: await ApplyFinalScoreAsync(match, t); break;
        }
        await db.SaveChangesAsync();
        return new
        {
            matchId, winner = match.Winner,
            scoreA = match.ScoreA ?? 0, scoreB = match.ScoreB ?? 0,
            advanced = AdvancedText(t),
        };
    }

    public Task<object> SimulateAsync(TournamentSimulateRequest request)
    {
        var formats = NormalizeFormats(request.Formats);
        var boards = formats.Select(f => new
        {
            format = f,
            formatName = FormatName(f),
            groups = new List<object>(),
            knockouts = new List<object>(),
            ranking = Enumerable.Range(1, Math.Max(1, request.EntryCount))
                .Select(i => new { rank = i, entryId = (long)i, name = "模拟队伍" + i, members = new List<object>(), groupNo = (string?)null, eliminatedText = (string?)null }).ToList(),
            alive = new List<object>(),
        }).ToList();
        return Task.FromResult<object>(new { id = 0L, title = "赛程预演", status = 0, statusText = "预演", formats = boards });
    }

    private async Task ApplyGroupScoreAsync(TournamentMatch match, Tournament t)
    {
        var delta = match.ScoreA.HasValue && match.ScoreB.HasValue
            ? Math.Max(1, Math.Abs(match.ScoreA.Value - match.ScoreB.Value)) : 1;
        var winner = await db.TournamentEntries.FirstOrDefaultAsync(x => x.Id == (match.Winner == 1 ? match.TeamA : match.TeamB));
        var loser = await db.TournamentEntries.FirstOrDefaultAsync(x => x.Id == (match.Winner == 1 ? match.TeamB : match.TeamA));
        if (winner is null || loser is null) return;
        winner.GroupWin++;
        winner.GroupPointDiff += delta;
        loser.GroupLoss++;
        loser.GroupPointDiff -= delta;

        if (match.GroupId.HasValue)
        {
            if (await db.TournamentMatches.AnyAsync(x => x.GroupId == match.GroupId && x.Winner == 0)) return;
            await FinishGroupAsync(match.GroupId.Value, t);
            var group = await db.TournamentGroups.FirstOrDefaultAsync(x => x.Id == match.GroupId.Value);
            if (group is not null && await db.TournamentGroups.AllAsync(x => x.TournamentId == t.Id && x.Format == match.Format && x.Status == 2))
            {
                await GenerateKnockoutFirstRoundAsync(t, match.Format);
            }
        }
    }

    private async Task FinishGroupAsync(long groupId, Tournament t)
    {
        var entries = await db.TournamentEntries.Where(x => x.GroupId == groupId)
            .OrderBy(x => x.SeedNo).ThenBy(x => x.Id).ToListAsync();
        var ranked = engine.RankGroup(entries.Select(x => new TournamentEngineService.Standing(
            x.Id, x.GroupWin, x.GroupLoss, x.GroupPointDiff)).ToList());
        foreach (var entry in entries)
        {
            entry.GroupRank = ranked.First(x => x.EntryId == entry.Id).Rank;
            entry.Advance = false;
        }
        var byRank = ranked.Select(r => entries.First(e => e.Id == r.EntryId))
            .OrderBy(x => x.GroupRank).ThenBy(x => x.Id).ToList();
        for (var i = 0; i < Math.Min(t.AdvancePerGroup, byRank.Count); i++) byRank[i].Advance = true;
        var group = await db.TournamentGroups.FirstOrDefaultAsync(x => x.Id == groupId);
        if (group is not null) group.Status = 2;
    }

    private async Task GenerateKnockoutFirstRoundAsync(Tournament t, int format)
    {
        if (await db.TournamentMatches.AnyAsync(x => x.TournamentId == t.Id && x.Format == format && x.Stage == 2)) return;
        var advanced = await db.TournamentEntries
            .Where(x => x.TournamentId == t.Id && x.Format == format && x.Advance)
            .OrderBy(x => x.GroupRank).ThenBy(x => x.GroupNo).ThenBy(x => x.Id)
            .Select(x => x.Id).ToListAsync();
        if (advanced.Count < 2) return;
        var size = engine.KnockoutBracketSize(advanced.Count, t.KnockoutRounds);
        var pairs = engine.SeedPairs(advanced, size);
        var now = DateTime.Now;
        for (var i = 0; i < pairs.Count; i++)
        {
            var pair = pairs[i];
            var winner = pair.A is null ? 2 : pair.B is null ? 1 : 0;
            db.TournamentMatches.Add(new TournamentMatch
            {
                TournamentId = t.Id, Format = format, Stage = 2, RoundNo = 1, RoundSize = size,
                MatchNo = i + 1, Court = i + 1, TeamA = pair.A, TeamB = pair.B,
                Winner = winner, CreateTime = now, UpdateTime = now,
            });
        }
        foreach (var id in advanced)
        {
            var entry = await db.TournamentEntries.FirstOrDefaultAsync(x => x.Id == id);
            if (entry is not null) entry.Status = 2;
        }
        t.Status = 2;
    }

    private async Task ApplyKnockoutScoreAsync(TournamentMatch match, Tournament t)
    {
        var winnerId = match.Winner == 1 ? match.TeamA : match.TeamB;
        var loserId = match.Winner == 1 ? match.TeamB : match.TeamA;
        var loser = await db.TournamentEntries.FirstOrDefaultAsync(x => x.Id == loserId);
        if (loser is not null)
        {
            loser.Status = 3;
            loser.EliminatedStage = 2;
            if (match.RoundSize > 4) loser.FinalRank = match.RoundSize / 2 + 1;
        }
        var round = await db.TournamentMatches
            .Where(x => x.TournamentId == t.Id && x.Format == match.Format && x.Stage == 2 && x.RoundNo == match.RoundNo)
            .ToListAsync();
        if (round.Any(x => x.Winner == 0)) return;

        var winners = round.Select(x => (x.Winner == 1 ? x.TeamA : x.TeamB) ?? 0).Where(x => x > 0).ToList();
        if (match.RoundSize > 4)
        {
            await GenerateNextKnockoutRoundAsync(t, match.Format, match.RoundNo, winners);
        }
        else if (match.RoundSize == 4 && winners.Count >= 2)
        {
            var losers = round.Select(x => (x.Winner == 1 ? x.TeamB : x.TeamA) ?? 0).Where(x => x > 0).ToList();
            if (losers.Count >= 2)
            {
                var now = DateTime.Now;
                db.TournamentMatches.Add(new TournamentMatch
                {
                    TournamentId = t.Id, Format = match.Format, Stage = 3, RoundNo = 0, RoundSize = 0,
                    MatchNo = 1, Court = 1, TeamA = losers[0], TeamB = losers[1], Winner = 0,
                    CreateTime = now, UpdateTime = now,
                });
                db.TournamentMatches.Add(new TournamentMatch
                {
                    TournamentId = t.Id, Format = match.Format, Stage = 4, RoundNo = 0, RoundSize = 0,
                    MatchNo = 1, Court = 1, TeamA = winners[0], TeamB = winners[1], Winner = 0,
                    CreateTime = now, UpdateTime = now,
                });
            }
        }
        _ = winnerId;
    }

    private async Task GenerateNextKnockoutRoundAsync(Tournament t, int format, int currentRound, List<long> winners)
    {
        var pairs = engine.ShufflePairs(winners);
        var now = DateTime.Now;
        for (var i = 0; i < pairs.Count; i++)
        {
            db.TournamentMatches.Add(new TournamentMatch
            {
                TournamentId = t.Id, Format = format, Stage = 2, RoundNo = currentRound + 1,
                RoundSize = winners.Count, MatchNo = i + 1, Court = i + 1,
                TeamA = pairs[i].A, TeamB = pairs[i].B, Winner = 0,
                CreateTime = now, UpdateTime = now,
            });
        }
    }

    private async Task AdvanceKnockoutRoundsAsync(Tournament t, int format)
    {
        for (var guard = 0; guard < 16; guard++)
        {
            var ko = await db.TournamentMatches
                .Where(x => x.TournamentId == t.Id && x.Format == format && x.Stage == 2).ToListAsync();
            if (ko.Count == 0) return;
            var maxRound = ko.Max(x => x.RoundNo);
            var round = ko.Where(x => x.RoundNo == maxRound).OrderBy(x => x.MatchNo).ToList();
            if (round.Any(x => x.Winner == 0) || round[0].RoundSize <= 4) return;
            var winners = round.Select(x => (x.Winner == 1 ? x.TeamA : x.TeamB) ?? 0).Where(x => x > 0).ToList();
            await GenerateNextKnockoutRoundAsync(t, format, maxRound, winners);
            await db.SaveChangesAsync();
        }
    }

    private async Task ApplyBronzeScoreAsync(TournamentMatch match, Tournament t)
    {
        var winnerId = match.Winner == 1 ? match.TeamA : match.TeamB;
        var loserId = match.Winner == 1 ? match.TeamB : match.TeamA;
        var winner = await db.TournamentEntries.FirstOrDefaultAsync(x => x.Id == winnerId);
        var loser = await db.TournamentEntries.FirstOrDefaultAsync(x => x.Id == loserId);
        if (winner is not null) { winner.Status = 3; winner.EliminatedStage = 3; winner.FinalRank = 3; }
        if (loser is not null) { loser.Status = 3; loser.EliminatedStage = 3; loser.FinalRank = 4; }
        t.ThirdEntryId = winnerId;
        t.FourthEntryId = loserId;
    }

    private async Task ApplyFinalScoreAsync(TournamentMatch match, Tournament t)
    {
        var winnerId = match.Winner == 1 ? match.TeamA : match.TeamB;
        var loserId = match.Winner == 1 ? match.TeamB : match.TeamA;
        var winner = await db.TournamentEntries.FirstOrDefaultAsync(x => x.Id == winnerId);
        var loser = await db.TournamentEntries.FirstOrDefaultAsync(x => x.Id == loserId);
        if (winner is not null) { winner.Status = 3; winner.EliminatedStage = 4; winner.FinalRank = 1; }
        if (loser is not null) { loser.Status = 3; loser.EliminatedStage = 4; loser.FinalRank = 2; }
        t.ChampionEntryId = winnerId;
        t.RunnerUpEntryId = loserId;

        var allMatches = await db.TournamentMatches.Where(x => x.TournamentId == t.Id).ToListAsync();
        var formats = ParseFormats(t.FormatList).Where(f => allMatches.Any(x => x.Format == f)).ToList();
        if (formats.All(f => allMatches.Where(x => x.Format == f).All(x => x.Winner != 0))) t.Status = 3;
    }

    private async Task<object> RevokeAsync(TournamentMatch match, Tournament t, long operatorId)
    {
        if (match.Stage == 1)
        {
            var delta = match.ScoreA.HasValue && match.ScoreB.HasValue
                ? Math.Max(1, Math.Abs(match.ScoreA.Value - match.ScoreB.Value)) : 1;
            var winner = await db.TournamentEntries.FirstOrDefaultAsync(x => x.Id == (match.Winner == 1 ? match.TeamA : match.TeamB));
            var loser = await db.TournamentEntries.FirstOrDefaultAsync(x => x.Id == (match.Winner == 1 ? match.TeamB : match.TeamA));
            if (winner is not null) { winner.GroupWin = Math.Max(0, winner.GroupWin - 1); winner.GroupPointDiff -= delta; }
            if (loser is not null) { loser.GroupLoss = Math.Max(0, loser.GroupLoss - 1); loser.GroupPointDiff += delta; }
            if (match.GroupId.HasValue)
            {
                foreach (var entry in await db.TournamentEntries.Where(x => x.GroupId == match.GroupId).ToListAsync())
                {
                    entry.GroupRank = null;
                    entry.Advance = false;
                }
                var group = await db.TournamentGroups.FirstOrDefaultAsync(x => x.Id == match.GroupId);
                if (group is not null) group.Status = 1;
            }
        }

        var downstream = await db.TournamentMatches
            .Where(x => x.TournamentId == t.Id && x.Format == match.Format &&
                        (x.Stage > match.Stage || (x.Stage == match.Stage && x.RoundNo > match.RoundNo)))
            .ToListAsync();
        db.TournamentMatches.RemoveRange(downstream);
        foreach (var entry in await db.TournamentEntries
                     .Where(x => x.TournamentId == t.Id && x.Format == match.Format && x.Status != 0).ToListAsync())
        {
            entry.Status = 1;
            entry.EliminatedStage = null;
            entry.FinalRank = null;
        }
        t.ChampionEntryId = null;
        t.RunnerUpEntryId = null;
        t.ThirdEntryId = null;
        t.FourthEntryId = null;
        var hasKo = await db.TournamentMatches.AnyAsync(x => x.TournamentId == t.Id && x.Stage >= 2);
        t.Status = hasKo ? 2 : 1;

        match.Winner = 0;
        match.ScoreA = null;
        match.ScoreB = null;
        match.RefereeId = null;
        match.UpdateTime = DateTime.Now;
        await db.SaveChangesAsync();
        _ = operatorId;
        return new { matchId = match.Id, winner = 0, revoked = true, advanced = AdvancedText(t) };
    }

    private object FormatCount(Tournament t, int format, List<TournamentEntry> entries, List<TournamentMatch> matches)
    {
        var count = entries.Count(x => x.TournamentId == t.Id && x.Format == format);
        var groupCount = engine.GroupCount(count, t.GroupSize);
        var sizes = new List<int>();
        var baseSize = groupCount == 0 ? 0 : count / groupCount;
        var extra = groupCount == 0 ? 0 : count % groupCount;
        for (var i = 0; i < groupCount; i++) sizes.Add(baseSize + (i < extra ? 1 : 0));

        var fullRounds = sizes.Count == 0 ? 0 : sizes.Max(engine.GroupRounds);
        var groupRounds = t.GroupRounds > 0 ? t.GroupRounds : fullRounds;
        var groupMatches = sizes.Sum(x => engine.GroupTotalMatches(x, t.GroupRounds));
        var advanceTotal = groupCount * t.AdvancePerGroup;
        var size = engine.KnockoutBracketSize(advanceTotal, t.KnockoutRounds);
        var koRounds = engine.KnockoutRounds(size);
        var koMatches = engine.KnockoutMatches(size);
        var finalMatches = size >= 4 ? 2 : size == 2 ? 1 : 0;
        return new
        {
            format,
            formatName = FormatName(format),
            entryCount = count,
            maxEntries = t.MaxEntries,
            full = count >= t.MaxEntries,
            knockoutSize = size,
            knockoutSizeValid = size >= 4 && size <= 256,
            groupCount,
            teamSizePerGroup = sizes.Count == 0 ? 0 : sizes.Max(),
            groupRounds,
            groupMatches,
            groupRoundsConfigured = t.GroupRounds > 0,
            knockoutRounds = koRounds,
            knockoutMatches = koMatches,
            finalMatches,
            byeCount = Math.Max(0, size - advanceTotal),
            totalMatches = groupMatches + koMatches + finalMatches,
        };
    }

    private async Task<bool> IsParticipantAsync(TournamentMatch match, long userId)
    {
        var ids = new[] { match.TeamA, match.TeamB }.Where(x => x.HasValue).Select(x => x!.Value).ToList();
        if (ids.Count == 0) return false;
        return await db.TournamentEntries.AnyAsync(x => ids.Contains(x.Id) &&
            (x.UserId == userId || x.PartnerId == userId));
    }

    private List<TournamentRoundView> RoundBoards(
        IEnumerable<TournamentMatch> source,
        List<TournamentEntry> entries,
        Dictionary<long, UserEntity> users,
        Dictionary<long, string> referees,
        long? userId)
    {
        var list = source.OrderBy(x => x.RoundNo).ThenBy(x => x.MatchNo).ToList();
        return list.GroupBy(x => x.RoundNo).OrderBy(x => x.Key).Select(g => new TournamentRoundView
        {
            RoundNo = g.Key,
            RoundSize = g.First().RoundSize,
            RoundName = RoundName(g.First()),
            Finished = g.All(x => x.Winner != 0),
            Matches = MatchItems(g, entries, users, referees, userId),
        }).ToList();
    }

    private static void FillChildMatchIds(List<TournamentRoundView> rounds)
    {
        var koRounds = rounds.Where(x => x.RoundNo > 0).ToList();
        if (koRounds.Count == 0) return;
        for (var i = 1; i < koRounds.Count; i++) AssignChildren(koRounds[i - 1], koRounds[i]);
        var finals = rounds.Where(x => x.RoundNo == 0).ToList();
        if (finals.Count == 0) return;
        foreach (var final in finals) AssignChildren(koRounds[^1], final);
    }

    private static void AssignChildren(TournamentRoundView previous, TournamentRoundView current)
    {
        var map = new Dictionary<long, long>();
        foreach (var match in previous.Matches)
        {
            if (match.TeamA is not null) map.TryAdd(match.TeamA.EntryId, match.Id);
            if (match.TeamB is not null) map.TryAdd(match.TeamB.EntryId, match.Id);
        }
        foreach (var match in current.Matches)
        {
            var ids = new List<long>();
            if (match.TeamA is not null && map.TryGetValue(match.TeamA.EntryId, out var a) && !ids.Contains(a)) ids.Add(a);
            if (match.TeamB is not null && map.TryGetValue(match.TeamB.EntryId, out var b) && !ids.Contains(b)) ids.Add(b);
            match.ChildMatchIds = ids.Count == 0 ? null : ids;
        }
    }

    private static List<TournamentMatchView> MatchItems(
        IEnumerable<TournamentMatch> matches,
        List<TournamentEntry> entries,
        Dictionary<long, UserEntity> users,
        Dictionary<long, string> referees,
        long? userId)
    {
        return matches.Select(m =>
        {
            var a = entries.FirstOrDefault(x => x.Id == m.TeamA);
            var b = entries.FirstOrDefault(x => x.Id == m.TeamB);
            var involved = userId.HasValue && (a is not null && (a.UserId == userId || a.PartnerId == userId) ||
                                               b is not null && (b.UserId == userId || b.PartnerId == userId));
            return new TournamentMatchView
            {
                Id = m.Id,
                Stage = m.Stage,
                RoundNo = m.RoundNo,
                RoundSize = m.RoundSize,
                RoundName = RoundName(m),
                GroupNo = a?.GroupNo ?? b?.GroupNo,
                MatchNo = m.MatchNo,
                Court = m.Court,
                TeamA = TeamDto(a, users),
                TeamB = TeamDto(b, users),
                Winner = m.Winner,
                ScoreA = m.ScoreA,
                ScoreB = m.ScoreB,
                RefereeName = m.RefereeId.HasValue && referees.TryGetValue(m.RefereeId.Value, out var name) ? name : null,
                Finished = m.Winner != 0,
                Involved = involved,
            };
        }).ToList();
    }

    private static TournamentTeamView? TeamDto(TournamentEntry? entry, Dictionary<long, UserEntity> users) => entry is null
        ? null
        : new TournamentTeamView
        {
            EntryId = entry.Id,
            Name = TeamName(entry, users),
            Members = TeamMembers(entry, users),
            GroupNo = entry.GroupNo,
            Advance = entry.Advance,
            FinalRank = entry.FinalRank,
        };

    private sealed class TournamentMatchView
    {
        public long Id { get; set; }
        public int Stage { get; set; }
        public int RoundNo { get; set; }
        public int RoundSize { get; set; }
        public string RoundName { get; set; } = "";
        public string? GroupNo { get; set; }
        public int MatchNo { get; set; }
        public int? Court { get; set; }
        public TournamentTeamView? TeamA { get; set; }
        public TournamentTeamView? TeamB { get; set; }
        public int Winner { get; set; }
        public short? ScoreA { get; set; }
        public short? ScoreB { get; set; }
        public string? RefereeName { get; set; }
        public bool Finished { get; set; }
        public List<long>? ChildMatchIds { get; set; }
        public bool Involved { get; set; }
    }

    private sealed class TournamentRoundView
    {
        public int RoundNo { get; set; }
        public int RoundSize { get; set; }
        public string RoundName { get; set; } = "";
        public bool Finished { get; set; }
        public List<TournamentMatchView> Matches { get; set; } = [];
    }

    private sealed class TournamentTeamView
    {
        public long EntryId { get; set; }
        public string Name { get; set; } = "";
        public List<TournamentMemberDto> Members { get; set; } = [];
        public string? GroupNo { get; set; }
        public bool Advance { get; set; }
        public int? FinalRank { get; set; }
    }

    private async Task<Tournament> FindAsync(long id) =>
        await db.Tournaments.FirstOrDefaultAsync(x => x.Id == id && !x.Deleted)
        ?? throw new BizException(ErrorCodes.NotFound, "赛事不存在");

    private static List<int> NormalizeFormats(List<int>? formats) =>
        (formats is { Count: > 0 } ? formats : [1, 2, 3, 4])
        .Where(x => x is >= 1 and <= 4).Distinct().ToList();

    private static List<int> ParseFormats(string? raw) => NormalizeFormats(
        string.IsNullOrWhiteSpace(raw)
            ? null
            : raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(x => int.TryParse(x.Trim(), out var v) ? v : 0).ToList());

    private static int TeamSize(int format) => format == 1 ? 1 : 2;

    private static string FormatName(int format) => format switch
    {
        1 => "单打", 2 => "男双", 3 => "女双", 4 => "混双", _ => "未知",
    };

    private static string StatusText(int status) => status switch
    {
        0 => "报名中", 1 => "已抽签", 2 => "进行中", 3 => "已结束", 4 => "已取消", _ => "未知",
    };

    private static string RoundName(TournamentMatch m) => m.Stage switch
    {
        1 => "第 " + m.RoundNo + " 轮",
        3 => "季军赛",
        4 => "决赛",
        _ => m.RoundSize switch
        {
            4 => "四强", 8 => "八强", 16 => "十六强", 32 => "三十二强",
            64 => "六十四强", 128 => "一百二十八强", 256 => "二百五十六强",
            _ => m.RoundSize + " 强",
        },
    };

    private static string AdvancedText(Tournament t) => t.Status switch
    {
        0 => "报名中",
        1 => "小组赛进行中",
        2 => "淘汰赛进行中",
        3 => "赛事已结束，冠军已产生",
        4 => "赛事已取消",
        _ => "",
    };

    private static string? EliminatedText(TournamentEntry entry)
    {
        if (entry.FinalRank is null || entry.FinalRank <= 3) return null;
        return entry.EliminatedStage switch
        {
            1 => "小组赛止步",
            2 => "止步" + RoundSizeName((entry.FinalRank.Value - 1) * 2),
            3 => "季军赛",
            4 => "决赛",
            _ => null,
        };
    }

    private static string RoundSizeName(int size) => size switch
    {
        4 => "四强", 8 => "八强", 16 => "十六强", 32 => "三十二强",
        64 => "六十四强", 128 => "一百二十八强", 256 => "二百五十六强",
        _ => size + " 强",
    };

    private static string? NameOfEntry(long? id, List<TournamentEntry> entries, Dictionary<long, UserEntity> users)
    {
        if (!id.HasValue) return null;
        var entry = entries.FirstOrDefault(x => x.Id == id.Value);
        return entry is null ? null : TeamName(entry, users);
    }

    private static string TeamName(TournamentEntry entry, Dictionary<long, UserEntity> users)
    {
        var names = TeamMembers(entry, users).Select(x => x.Name).ToList();
        return names.Count == 0 ? "队伍" + entry.Id : string.Join(" / ", names);
    }

    private static List<TournamentMemberDto> TeamMembers(TournamentEntry entry, Dictionary<long, UserEntity> users)
    {
        var ids = new List<long> { entry.UserId };
        if (entry.PartnerId.HasValue) ids.Add(entry.PartnerId.Value);
        return ids.Where(users.ContainsKey)
            .Select(id => new TournamentMemberDto(id, users[id].Name, users[id].Avatar, users[id].Gender))
            .ToList();
    }

    private static string? NullIfBlank(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
