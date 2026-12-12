using Microsoft.EntityFrameworkCore;

namespace SpaceMMO.Data;

/// <summary>
/// The game database (PostgreSQL). Tables and columns are snake_case. The schema is changed only through
/// migrations (<c>Migrations/</c>); the account API applies them on start.
/// </summary>
public sealed class SpaceMmoDbContext(DbContextOptions<SpaceMmoDbContext> options) : DbContext(options)
{
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<Pilot> Pilots => Set<Pilot>();
    public DbSet<CreditTransaction> CreditTransactions => Set<CreditTransaction>();
    public DbSet<MapServer> MapServers => Set<MapServer>();

    public static DbContextOptions<SpaceMmoDbContext> CreateOptions(string connectionString) =>
        new DbContextOptionsBuilder<SpaceMmoDbContext>()
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention()
            .Options;

    protected override void OnModelCreating(ModelBuilder model)
    {
        model.Entity<Account>(account =>
        {
            account.Property(a => a.Username).HasMaxLength(32);
            account.Property(a => a.UsernameNormalized).HasMaxLength(32);
            account.HasIndex(a => a.UsernameNormalized).IsUnique();
            account.HasOne(a => a.Pilot).WithOne(p => p.Account).HasForeignKey<Pilot>(p => p.AccountId);
        });

        model.Entity<Pilot>(pilot =>
        {
            pilot.Property(p => p.Name).HasMaxLength(32);
            pilot.Property(p => p.NameNormalized).HasMaxLength(32);
            pilot.HasIndex(p => p.NameNormalized).IsUnique();
            pilot.HasIndex(p => p.AccountId).IsUnique();
            pilot.Property(p => p.Faction).HasConversion<short>();
            pilot.Property(p => p.Hangar).HasColumnType("jsonb");
        });

        model.Entity<CreditTransaction>(transaction =>
        {
            transaction.Property(t => t.Kind).HasMaxLength(32);
            transaction.Property(t => t.Reference).HasMaxLength(200);
            transaction.HasIndex(t => new { t.PilotId, t.CreatedAt });
            transaction.HasOne<Pilot>().WithMany().HasForeignKey(t => t.PilotId);
        });

        model.Entity<MapServer>(server =>
        {
            server.HasKey(s => s.MapId);
            server.Property(s => s.MapId).ValueGeneratedNever();
            server.Property(s => s.Host).HasMaxLength(255);
            server.Property(s => s.ServerId).HasMaxLength(64);
        });
    }
}
