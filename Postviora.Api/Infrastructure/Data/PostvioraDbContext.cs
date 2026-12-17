using Postviora.Api.Common.Entities;
using Postviora.Api.Common.Security;
using Microsoft.EntityFrameworkCore;

namespace Postviora.Api.Infrastructure.Data;

public class PostvioraDbContext : DbContext
{
    private readonly ICurrentUser? _currentUser;

    public PostvioraDbContext(
        DbContextOptions<PostvioraDbContext> options,
        ICurrentUser? currentUser = null)
        : base(options)
    {
        _currentUser = currentUser;
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<AppSetting> AppSettings => Set<AppSetting>();
    public DbSet<SocialAccount> SocialAccounts => Set<SocialAccount>();
    public DbSet<MediaItem> MediaItems => Set<MediaItem>();
    public DbSet<Post> Posts => Set<Post>();
    public DbSet<PostMedia> PostMedia => Set<PostMedia>();
    public DbSet<PostTarget> PostTargets => Set<PostTarget>();
    public DbSet<PostLog> PostLogs => Set<PostLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // 1. Table Mappings matching schema.sql
        modelBuilder.Entity<User>().ToTable("users");
        modelBuilder.Entity<RefreshToken>().ToTable("refresh_tokens");
        modelBuilder.Entity<AppSetting>().ToTable("app_settings").HasKey(s => s.Key);
        modelBuilder.Entity<SocialAccount>().ToTable("social_accounts");
        modelBuilder.Entity<MediaItem>().ToTable("media_items");
        modelBuilder.Entity<Post>().ToTable("posts");
        modelBuilder.Entity<PostMedia>().ToTable("post_media").HasKey(pm => new { pm.PostId, pm.MediaItemId });
        modelBuilder.Entity<PostTarget>().ToTable("post_targets");
        modelBuilder.Entity<PostLog>().ToTable("post_logs");

        // 2. Soft Delete Query Filters
        modelBuilder.Entity<User>().HasQueryFilter(u => !u.IsDeleted);
        modelBuilder.Entity<RefreshToken>().HasQueryFilter(rt => !rt.IsDeleted);
        modelBuilder.Entity<SocialAccount>().HasQueryFilter(sa => !sa.IsDeleted);
        modelBuilder.Entity<MediaItem>().HasQueryFilter(mi => !mi.IsDeleted);
        modelBuilder.Entity<Post>().HasQueryFilter(p => !p.IsDeleted);

        // 3. Relationships
        modelBuilder.Entity<RefreshToken>()
            .HasOne(rt => rt.User)
            .WithMany(u => u.RefreshTokens)
            .HasForeignKey(rt => rt.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<PostMedia>()
            .HasOne(pm => pm.Post)
            .WithMany(p => p.PostMedia)
            .HasForeignKey(pm => pm.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<PostMedia>()
            .HasOne(pm => pm.MediaItem)
            .WithMany(m => m.PostMedia)
            .HasForeignKey(pm => pm.MediaItemId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<PostTarget>()
            .HasOne(pt => pt.Post)
            .WithMany(p => p.Targets)
            .HasForeignKey(pt => pt.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<PostTarget>()
            .HasOne(pt => pt.SocialAccount)
            .WithMany(sa => sa.PostTargets)
            .HasForeignKey(pt => pt.SocialAccountId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<PostLog>()
            .HasOne(pl => pl.Post)
            .WithMany(p => p.Logs)
            .HasForeignKey(pl => pl.PostId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<PostLog>()
            .HasOne(pl => pl.Target)
            .WithMany()
            .HasForeignKey(pl => pl.TargetId)
            .OnDelete(DeleteBehavior.SetNull);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var entries = ChangeTracker.Entries<BaseAuditableEntity>();
        var now = DateTimeOffset.UtcNow;

        foreach (var entry in entries)
        {
            if (entry.State == EntityState.Added)
            {
                entry.Entity.CreatedAt = now;
                entry.Entity.UpdatedAt = now;
            }
            else if (entry.State == EntityState.Modified)
            {
                entry.Entity.UpdatedAt = now;
            }
        }

        return base.SaveChangesAsync(cancellationToken);
    }
}
