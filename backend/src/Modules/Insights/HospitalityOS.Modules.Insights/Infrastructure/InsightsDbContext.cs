using HospitalityOS.BuildingBlocks.Infrastructure.Persistence;
using HospitalityOS.BuildingBlocks.Tenancy;
using HospitalityOS.Modules.Insights.Domain;
using Microsoft.EntityFrameworkCore;

namespace HospitalityOS.Modules.Insights.Infrastructure;

/// <summary>Insights module persistence, schema <c>insights</c> (docs/03-modules/insights.md §7): read models only.</summary>
internal sealed class InsightsDbContext(DbContextOptions<InsightsDbContext> options, ITenantContext tenantContext)
    : ModuleDbContext(options, tenantContext)
{
    public const string Schema = "insights";

    public DbSet<BoardRoom> Rooms => Set<BoardRoom>();

    public DbSet<BoardRoomType> RoomTypes => Set<BoardRoomType>();

    public DbSet<BoardStay> Stays => Set<BoardStay>();

    public DbSet<BoardArrival> Arrivals => Set<BoardArrival>();

    public DbSet<BoardPeriod> Periods => Set<BoardPeriod>();

    public DbSet<InsightsBusinessDate> BusinessDates => Set<InsightsBusinessDate>();

    public DbSet<InsightsProperty> Properties => Set<InsightsProperty>();

    public DbSet<BoardSequence> BoardSequences => Set<BoardSequence>();

    public DbSet<TimelineEntry> Timeline => Set<TimelineEntry>();

    public DbSet<TimelineSequence> TimelineSequences => Set<TimelineSequence>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(InsightsDbContext).Assembly);

        // T1, application layer: a caller only ever sees its own tenant. RLS repeats this in the database (T2).
        modelBuilder.Entity<BoardRoom>().HasQueryFilter(row => row.TenantId == CurrentTenantId);
        modelBuilder.Entity<BoardRoomType>().HasQueryFilter(row => row.TenantId == CurrentTenantId);
        modelBuilder.Entity<BoardStay>().HasQueryFilter(row => row.TenantId == CurrentTenantId);
        modelBuilder.Entity<BoardArrival>().HasQueryFilter(row => row.TenantId == CurrentTenantId);
        modelBuilder.Entity<BoardPeriod>().HasQueryFilter(row => row.TenantId == CurrentTenantId);
        modelBuilder.Entity<InsightsBusinessDate>().HasQueryFilter(row => row.TenantId == CurrentTenantId);
        modelBuilder.Entity<InsightsProperty>().HasQueryFilter(row => row.TenantId == CurrentTenantId);
        modelBuilder.Entity<BoardSequence>().HasQueryFilter(row => row.TenantId == CurrentTenantId);
        modelBuilder.Entity<TimelineEntry>().HasQueryFilter(row => row.TenantId == CurrentTenantId);
        modelBuilder.Entity<TimelineSequence>().HasQueryFilter(row => row.TenantId == CurrentTenantId);
    }
}
