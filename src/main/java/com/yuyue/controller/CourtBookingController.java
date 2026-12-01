package com.yuyue.controller;

import com.yuyue.common.ApiResponse;
import com.yuyue.common.OperationLog;
import com.yuyue.dto.CourtBookingRequest;
import com.yuyue.dto.CourtBookingView;
import com.yuyue.dto.CourtDayBoard;
import com.yuyue.service.CourtBookingService;
import com.yuyue.web.UserContext;
import io.swagger.v3.oas.annotations.Operation;
import io.swagger.v3.oas.annotations.tags.Tag;
import jakarta.validation.Valid;
import lombok.RequiredArgsConstructor;
import org.springframework.format.annotation.DateTimeFormat;
import org.springframework.web.bind.annotation.DeleteMapping;
import org.springframework.web.bind.annotation.GetMapping;
import org.springframework.web.bind.annotation.PathVariable;
import org.springframework.web.bind.annotation.PostMapping;
import org.springframework.web.bind.annotation.RequestBody;
import org.springframework.web.bind.annotation.RequestMapping;
import org.springframework.web.bind.annotation.RequestParam;
import org.springframework.web.bind.annotation.RestController;

import java.time.LocalDate;
import java.util.List;

/**
 * 球场预定：
 * <ul>
 *   <li>普通会员：看某天时段盘面、预定、取消自己的预定、查我的预定；</li>
 *   <li>持 court:manage 者：查看某天全部预定（含预定人）并代为取消。</li>
 * </ul>
 * 所有接口都要求登录——预定本身要落到人头上，匿名没法取消也没法追责。
 */
@Tag(name = "球场预定")
@RestController
@RequestMapping("/court-bookings")
@RequiredArgsConstructor
public class CourtBookingController {

    private final CourtBookingService bookingService;

    /** 某天的时段盘面：日期为空取今天 */
    @GetMapping("/board")
    @Operation(summary = "某天的球场时段盘面（登录可见）",
            description = "返回片场 × 时段的格子，status 取 FREE / TAKEN / MINE / PAST / CLOSED")
    public ApiResponse<CourtDayBoard> board(
            @RequestParam(required = false) @DateTimeFormat(iso = DateTimeFormat.ISO.DATE) LocalDate date) {
        return ApiResponse.ok(bookingService.board(UserContext.require(), date));
    }

    /** 预定一个时段 */
    @PostMapping
    @Operation(summary = "预定球场时段")
    @OperationLog("预定球场")
    public ApiResponse<CourtBookingView> book(@RequestBody @Valid CourtBookingRequest req) {
        return ApiResponse.ok(bookingService.book(UserContext.require(), req));
    }

    /** 取消预定：本人或持 court:manage 者 */
    @DeleteMapping("/{id}")
    @Operation(summary = "取消球场预定（本人或场地管理员）")
    @OperationLog("取消球场预定")
    public ApiResponse<Void> cancel(@PathVariable Long id) {
        bookingService.cancel(UserContext.require(), id);
        return ApiResponse.ok(null);
    }

    /** 我的预定 */
    @GetMapping("/mine")
    @Operation(summary = "我的球场预定")
    public ApiResponse<List<CourtBookingView>> mine() {
        return ApiResponse.ok(bookingService.mine(UserContext.require()));
    }

    /** 管理端：某天全部预定（court:manage） */
    @GetMapping("/day")
    @Operation(summary = "管理端：某天全部预定（需 court:manage）")
    public ApiResponse<List<CourtBookingView>> day(
            @RequestParam(required = false) @DateTimeFormat(iso = DateTimeFormat.ISO.DATE) LocalDate date,
            @RequestParam(required = false) Long courtId) {
        return ApiResponse.ok(bookingService.dayBookings(UserContext.require(), date, courtId));
    }
}
