using Microsoft.EntityFrameworkCore;

namespace D2ST.Persistence;

public sealed class D2stDbContext : DbContext
{
    public D2stDbContext(DbContextOptions<D2stDbContext> options)
        : base(options)
    {
    }

    public DbSet<AccountEntity> Accounts => Set<AccountEntity>();

    public DbSet<FriendshipEntity> Friendships => Set<FriendshipEntity>();

    public DbSet<FriendRequestEntity> FriendRequests => Set<FriendRequestEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AccountEntity>()
            .HasIndex(account => account.Username)
            .IsUnique();

        modelBuilder.Entity<FriendshipEntity>()
            .HasKey(friendship => new { friendship.AccountId, friendship.FriendAccountId });

        modelBuilder.Entity<FriendRequestEntity>()
            .HasIndex(request => new { request.ToAccountId, request.Status });

        modelBuilder.Entity<FriendRequestEntity>()
            .HasIndex(request => new { request.FromAccountId, request.Status });
    }
}
