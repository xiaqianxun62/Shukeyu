using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;

namespace ShukeyuNet.Api.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<UserEntity> Users => Set<UserEntity>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<Permission> Permissions => Set<Permission>();
    public DbSet<UserRole> UserRoles => Set<UserRole>();
    public DbSet<RolePermission> RolePermissions => Set<RolePermission>();
    public DbSet<GameEntity> Games => Set<GameEntity>();
    public DbSet<Registration> Registrations => Set<Registration>();
    public DbSet<MatchGame> Matches => Set<MatchGame>();
    public DbSet<CultureInfo> CultureInfos => Set<CultureInfo>();
    public DbSet<CultureTimeline> CultureTimelines => Set<CultureTimeline>();
    public DbSet<DashboardConfig> DashboardConfigs => Set<DashboardConfig>();
    public DbSet<EloBucket> EloBuckets => Set<EloBucket>();
    public DbSet<Court> Courts => Set<Court>();
    public DbSet<VerificationQuestion> VerificationQuestions => Set<VerificationQuestion>();
    public DbSet<VisitLog> VisitLogs => Set<VisitLog>();
    public DbSet<RatingHistory> RatingHistories => Set<RatingHistory>();
    public DbSet<MatchScoreLog> MatchScoreLogs => Set<MatchScoreLog>();
    public DbSet<Tournament> Tournaments => Set<Tournament>();
    public DbSet<TournamentEntry> TournamentEntries => Set<TournamentEntry>();
    public DbSet<TournamentGroup> TournamentGroups => Set<TournamentGroup>();
    public DbSet<TournamentMatch> TournamentMatches => Set<TournamentMatch>();
    public DbSet<AiConversation> AiConversations => Set<AiConversation>();
    public DbSet<AiMessage> AiMessages => Set<AiMessage>();
    public DbSet<AiUsageLog> AiUsageLogs => Set<AiUsageLog>();
    public DbSet<GearItem> GearItems => Set<GearItem>();
    public DbSet<UserGearItem> UserGearItems => Set<UserGearItem>();
    public DbSet<UserGearPhoto> UserGearPhotos => Set<UserGearPhoto>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<UserRole>().HasKey(x => new { x.UserId, x.RoleId });
        modelBuilder.Entity<RolePermission>().HasKey(x => new { x.RoleId, x.PermissionId });

        foreach (var entityType in modelBuilder.Model.GetEntityTypes()
                     .Where(t => typeof(ISoftDelete).IsAssignableFrom(t.ClrType)))
        {
            var parameter = Expression.Parameter(entityType.ClrType, "e");
            var deleted = Expression.Property(
                Expression.Convert(parameter, typeof(ISoftDelete)), nameof(ISoftDelete.Deleted));
            var filter = Expression.Lambda(Expression.Not(deleted), parameter);
            modelBuilder.Entity(entityType.ClrType).HasQueryFilter(filter);
        }

        modelBuilder.Entity<UserEntity>()
            .HasIndex(x => x.Account)
            .IsUnique();
        modelBuilder.Entity<Registration>()
            .HasIndex(x => new { x.GameId, x.UserId })
            .IsUnique();
        modelBuilder.Entity<UserGearItem>()
            .HasIndex(x => new { x.UserId, x.Category, x.Sort });
        modelBuilder.Entity<UserGearPhoto>()
            .HasIndex(x => new { x.UserId, x.CreateTime });
    }
}
