using Lrp.Application.Common;
using Lrp.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Lrp.Infrastructure.Persistence;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<Agency> Agencies => Set<Agency>();
    public DbSet<User> Users => Set<User>();
    public DbSet<PayeProfile> PayeProfiles => Set<PayeProfile>();
    public DbSet<PhoneVerification> PhoneVerifications => Set<PhoneVerification>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<GeographicUnit> GeographicUnits => Set<GeographicUnit>();
    public DbSet<UserGeoPermission> UserGeoPermissions => Set<UserGeoPermission>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<WhatsAppWebhookEvent> WhatsAppWebhookEvents => Set<WhatsAppWebhookEvent>();
    public DbSet<AnalyticsRun> AnalyticsRuns => Set<AnalyticsRun>();
    public DbSet<DataFreshness> DataFreshness => Set<DataFreshness>();
    public DbSet<RevenueCollection> RevenueCollections => Set<RevenueCollection>();
    public DbSet<EbsSyncCheckpoint> EbsSyncCheckpoints => Set<EbsSyncCheckpoint>();
    public DbSet<ChatConversation> ChatConversations => Set<ChatConversation>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<Agency>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
        });

        modelBuilder.Entity<User>(e =>
        {
            e.HasIndex(x => x.PhoneE164).IsUnique();
            e.HasOne(x => x.Agency).WithMany(a => a.Users).HasForeignKey(x => x.AgencyId);
            e.HasOne(x => x.PayeProfile).WithOne(p => p.User!).HasForeignKey<PayeProfile>(p => p.UserId);
        });

        modelBuilder.Entity<PayeProfile>(e =>
        {
            e.HasIndex(x => x.ProfileId).IsUnique();
            e.HasIndex(x => x.UserId).IsUnique();
        });

        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.UserId);
        });

        modelBuilder.Entity<GeographicUnit>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.HasOne(x => x.Parent).WithMany(x => x.Children).HasForeignKey(x => x.ParentId)
                .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<UserGeoPermission>(e =>
        {
            e.HasIndex(x => new { x.UserId, x.GeographicUnitId }).IsUnique();
            e.HasOne(x => x.User).WithMany(u => u.GeoPermissions).HasForeignKey(x => x.UserId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.GeographicUnit).WithMany().HasForeignKey(x => x.GeographicUnitId);
        });

        modelBuilder.Entity<WhatsAppWebhookEvent>(e =>
        {
            e.HasIndex(x => x.IdempotencyKey).IsUnique();
        });

        modelBuilder.Entity<DataFreshness>(e =>
        {
            e.HasIndex(x => x.DatasetKey).IsUnique();
        });

        modelBuilder.Entity<PhoneVerification>(e => e.HasIndex(x => x.UserId));
        modelBuilder.Entity<AuditLog>(e =>
        {
            e.HasIndex(x => x.ActorUserId);
            e.HasIndex(x => x.Action);
        });
        modelBuilder.Entity<AnalyticsRun>(e => e.HasIndex(x => x.Kind));

        modelBuilder.Entity<RevenueCollection>(e =>
        {
            e.HasIndex(x => x.ExternalRef).IsUnique();
            e.HasIndex(x => x.AgencyId);
            e.HasIndex(x => x.GeographicUnitId);
            e.HasIndex(x => x.CollectedAt);
            e.Property(x => x.Amount).HasPrecision(18, 2);
            e.HasOne(x => x.GeographicUnit).WithMany().HasForeignKey(x => x.GeographicUnitId)
                .OnDelete(DeleteBehavior.Restrict)
                .IsRequired(false);
        });

        modelBuilder.Entity<EbsSyncCheckpoint>(e =>
        {
            e.HasIndex(x => x.AdapterName).IsUnique();
        });

        modelBuilder.Entity<ChatConversation>(e =>
        {
            e.HasIndex(x => x.UserId);
            e.HasMany(x => x.Messages).WithOne(m => m.Conversation!).HasForeignKey(m => m.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ChatMessage>(e =>
        {
            e.HasIndex(x => x.ConversationId);
            e.HasIndex(x => x.CreatedAt);
        });
    }
}
