package com.yuyue.service;

import com.baomidou.mybatisplus.core.conditions.query.LambdaQueryWrapper;
import com.yuyue.dto.DashboardConfigResponse;
import com.yuyue.dto.StatsOverviewResponse;
import com.yuyue.dto.StatsOverviewResponse.BucketCount;
import com.yuyue.dto.StatsOverviewResponse.DayCount;
import com.yuyue.entity.EloBucket;
import com.yuyue.entity.Game;
import com.yuyue.entity.MatchGame;
import com.yuyue.entity.Registration;
import com.yuyue.entity.User;
import com.yuyue.mapper.GameMapper;
import com.yuyue.mapper.MatchGameMapper;
import com.yuyue.mapper.RegistrationMapper;
import com.yuyue.mapper.UserMapper;
import lombok.RequiredArgsConstructor;
import org.springframework.stereotype.Service;

import java.time.LocalDate;
import java.time.LocalDateTime;
import java.time.format.DateTimeFormatter;
import java.util.ArrayList;
import java.util.HashMap;
import java.util.List;
import java.util.Map;

/**
 * 首页数据概览：总量指标 + 近 7 日场次 + ELO 分布。
 * 全部为聚合数字（无个人信息），公开接口使用；查询轻量（count + 两条 group by）。
 */
@Service
@RequiredArgsConstructor
public class StatsService {

    private static final DateTimeFormatter MD = DateTimeFormatter.ofPattern("MM-dd");

    private final UserMapper userMapper;
    private final GameMapper gameMapper;
    private final MatchGameMapper matchGameMapper;
    private final RegistrationMapper registrationMapper;
    private final DashboardConfigService dashboardConfigService;

    public StatsOverviewResponse overview() {
        long users = nullSafe(userMapper.selectCount(new LambdaQueryWrapper<User>()));
        long games = nullSafe(gameMapper.selectCount(new LambdaQueryWrapper<Game>()));
        long matches = nullSafe(matchGameMapper.selectCount(new LambdaQueryWrapper<MatchGame>()));
        long registrations = nullSafe(registrationMapper.selectCount(new LambdaQueryWrapper<Registration>()));

        DashboardConfigResponse cfg = dashboardConfigService.get();
        return StatsOverviewResponse.builder()
                .totalUsers(users)
                .totalGames(games)
                .totalMatches(matches)
                .totalRegistrations(registrations)
                .last7Days(last7Days())
                .ratingBuckets(ratingBuckets())
                .visibility(DashboardConfigResponse.toVisibilityMap(cfg))
                .build();
    }

    /** 近 7 日（含今天）每日对局数，空天补 0，按天升序 */
    private List<DayCount> last7Days() {
        LocalDateTime start = LocalDate.now().minusDays(6).atStartOfDay();
        Map<String, Long> byDay = new HashMap<>();
        for (DayCount d : matchGameMapper.countByDaySince(start)) {
            if (d.getDate() != null && d.getCount() != null) {
                byDay.put(d.getDate(), d.getCount());
            }
        }
        List<DayCount> out = new ArrayList<>(7);
        for (int i = 6; i >= 0; i--) {
            String key = LocalDate.now().minusDays(i).format(MD);
            out.add(DayCount.builder().date(key).count(byDay.getOrDefault(key, 0L)).build());
        }
        return out;
    }

    /** ELO 分布：按管理页自定义分段统计（min/max 含端点；min=max 即精确值） */
    private List<BucketCount> ratingBuckets() {
        List<EloBucket> buckets = dashboardConfigService.buckets();
        List<Integer> ratings = userMapper.allRatings();
        List<BucketCount> out = new ArrayList<>(buckets.size());
        for (EloBucket b : buckets) {
            long count = ratings.stream()
                    .filter(r -> r != null)
                    .filter(r -> b.getMinRating() == null || r >= b.getMinRating())
                    .filter(r -> b.getMaxRating() == null || r <= b.getMaxRating())
                    .count();
            out.add(BucketCount.builder().label(b.getLabel()).count(count).build());
        }
        return out;
    }

    private static long nullSafe(Long v) {
        return v == null ? 0 : v;
    }
}
