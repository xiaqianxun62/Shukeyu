using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.Extensions.FileProviders;
using Microsoft.OpenApi.Models;
using StackExchange.Redis;
using ShukeyuNet.Api.Auth;
using ShukeyuNet.Api.Common;
using ShukeyuNet.Api.Configuration;
using ShukeyuNet.Api.Data;
using ShukeyuNet.Api.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<AppOptions>(builder.Configuration.GetSection(AppOptions.SectionName));
var appOptions = builder.Configuration.GetSection(AppOptions.SectionName).Get<AppOptions>() ?? new AppOptions();
var connectionString = builder.Configuration.GetConnectionString("MariaDb")
                       ?? "Server=localhost;Port=3306;Database=yuyue;Uid=root;Pwd=root;CharSet=utf8mb4";

builder.Services.AddDbContext<AppDbContext>(db =>
    db.UseMySql(connectionString,
        ServerVersion.Create(new Version(10, 11, 2), Pomelo.EntityFrameworkCore.MySql.Infrastructure.ServerType.MariaDb)));

builder.Services.AddSingleton<IConnectionMultiplexer>(
    _ => ConnectionMultiplexer.Connect(appOptions.Redis.Configuration));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(jwt =>
    {
        jwt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = appOptions.Jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = appOptions.Jwt.Audience,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(appOptions.Jwt.Secret)),
            ClockSkew = TimeSpan.Zero,
            NameClaimType = ClaimTypes.NameIdentifier,
        };
        jwt.Events = new JwtBearerEvents
        {
            OnTokenValidated = context =>
            {
                var token = context.Request.Headers.Authorization.ToString()
                    .Replace("Bearer ", string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
                var blacklist = context.HttpContext.RequestServices.GetRequiredService<TokenBlacklist>();
                var userId = long.TryParse(context.Principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id)
                    ? id
                    : 0;
                if (blacklist.IsBlacklisted(token) || blacklist.IsBeforeReset(userId, DateTime.UtcNow))
                {
                    context.Fail("token revoked");
                }
                return Task.CompletedTask;
            },
        };
    });
builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();

builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddSingleton<PhotoUploadService>();
builder.Services.AddSingleton<TokenBlacklist>();
builder.Services.AddSingleton(_ => new SqlMigrationRunner(
    connectionString,
    _.GetRequiredService<ILogger<SqlMigrationRunner>>()));
builder.Services.AddScoped<PermissionService>();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<CaptchaService>();
builder.Services.AddScoped<WeChatService>();
builder.Services.AddScoped<AiService>();
builder.Services.AddScoped<AiDataToolService>();
builder.Services.AddSingleton<AiKnowledgeService>();
builder.Services.AddScoped<AiGatewayService>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<UserService>();
builder.Services.AddScoped<GearItemService>();
builder.Services.AddScoped<UserGearService>();
builder.Services.AddScoped<GameService>();
builder.Services.AddScoped<ArrangeEngineService>();
builder.Services.AddScoped<DashboardConfigService>();
builder.Services.AddScoped<StatsService>();
builder.Services.AddScoped<CultureInfoService>();
builder.Services.AddScoped<CultureTimelineService>();
builder.Services.AddScoped<RankingService>();
builder.Services.AddScoped<EloService>();
builder.Services.AddScoped<SettingsService>();
builder.Services.AddScoped<CourtService>();
builder.Services.AddScoped<CourtBookingService>();
builder.Services.AddScoped<FeeService>();
builder.Services.AddScoped<McpService>();
builder.Services.AddScoped<OperationLogService>();
builder.Services.AddScoped<VerificationService>();
builder.Services.AddScoped<VisitLogService>();
builder.Services.AddScoped<TournamentService>();
builder.Services.AddScoped<TournamentEngineService>();
builder.Services.AddScoped<RotationService>();
builder.Services.AddScoped<MatchService>();
builder.Services.AddHostedService<RankingSyncHostedService>();
builder.Services.AddHostedService<GameCleanupHostedService>();

builder.Services.AddControllers(options => options.Filters.Add<GlobalOperationLogFilter>());
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(swagger =>
{
    swagger.SwaggerDoc("v1", new OpenApiInfo { Title = "数科羽 shukeyu-net API", Version = "v1" });
    var scheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
    };
    swagger.AddSecurityDefinition("Bearer", scheme);
    swagger.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [scheme] = [],
    });
});

var app = builder.Build();

// 与原后端一致：所有接口挂在 /api 下
app.UsePathBase("/api");
app.UseMiddleware<VisitLogMiddleware>();
app.UseMiddleware<ApiExceptionMiddleware>();

// 相对路径按程序所在目录解析，避免面板以其他工作目录启动时上传目录漂移
var uploadDir = Path.IsPathRooted(appOptions.Upload.Dir)
    ? appOptions.Upload.Dir
    : Path.Combine(AppContext.BaseDirectory, appOptions.Upload.Dir);
Directory.CreateDirectory(uploadDir);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(uploadDir),
    RequestPath = "/uploads",
});

app.UseSwagger();
app.UseSwaggerUI(ui =>
{
    ui.SwaggerEndpoint("v1/swagger.json", "shukeyu-net v1");
    ui.RoutePrefix = "swagger";
});

app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    await scope.ServiceProvider.GetRequiredService<SqlMigrationRunner>().ApplyAsync();
}

app.Run();
