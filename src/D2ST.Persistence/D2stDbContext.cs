using Microsoft.EntityFrameworkCore;

namespace D2ST.Persistence;

public sealed class D2stDbContext : DbContext
{
    public D2stDbContext(DbContextOptions<D2stDbContext> options)
        : base(options)
    {
    }

    public DbSet<AccountEntity> Accounts => Set<AccountEntity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AccountEntity>()
            .HasIndex(account => account.Username)
            .IsUnique();
    }
}
