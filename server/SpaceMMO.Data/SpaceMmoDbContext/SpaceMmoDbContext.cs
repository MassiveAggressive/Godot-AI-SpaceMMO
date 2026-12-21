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
    public DbSet<PilotTransaction> PilotTransactions => Set<PilotTransaction>();
    public DbSet<HangarHistory> HangarHistory => Set<HangarHistory>();
    public DbSet<MapServer> MapServers => Set<MapServer>();
    public DbSet<OnlinePilot> OnlinePilots => Set<OnlinePilot>();
    public DbSet<Clan> Clans => Set<Clan>();
    public DbSet<ClanMember> ClanMembers => Set<ClanMember>();
    public DbSet<Friend> Friends => Set<Friend>();
    public DbSet<PilotGroup> Groups => Set<PilotGroup>();
    public DbSet<GroupMember> GroupMembers => Set<GroupMember>();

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

        model.Entity<PilotTransaction>(transaction =>
        {
            transaction.Property(t => t.Kind).HasMaxLength(32);
            transaction.Property(t => t.Reference).HasMaxLength(200);
            transaction.HasIndex(t => new { t.PilotId, t.CreatedAt });
            transaction.HasOne<Pilot>().WithMany().HasForeignKey(t => t.PilotId);
        });

        model.Entity<HangarHistory>(copy =>
        {
            copy.ToTable("hangar_history");
            copy.Property(h => h.Reason).HasMaxLength(32);
            copy.Property(h => h.ServerId).HasMaxLength(64);
            copy.Property(h => h.Hangar).HasColumnType("jsonb");
            copy.HasIndex(h => new { h.PilotId, h.CreatedAt });
            copy.HasOne<Pilot>().WithMany().HasForeignKey(h => h.PilotId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<MapServer>(server =>
        {
            server.HasKey(s => s.MapId);
            server.Property(s => s.MapId).ValueGeneratedNever();
            server.Property(s => s.Host).HasMaxLength(255);
            server.Property(s => s.ServerId).HasMaxLength(64);
        });

        model.Entity<OnlinePilot>(online =>
        {
            online.HasKey(o => o.PilotId);
            online.Property(o => o.PilotId).ValueGeneratedNever();
            online.Property(o => o.ServerId).HasMaxLength(64);
            online.HasIndex(o => o.ServerId);
            online.HasOne<Pilot>().WithOne().HasForeignKey<OnlinePilot>(o => o.PilotId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<Clan>(clan =>
        {
            clan.Property(c => c.Name).HasMaxLength(32);
            clan.Property(c => c.NameNormalized).HasMaxLength(32);
            clan.Property(c => c.Tag).HasMaxLength(8);
            clan.HasIndex(c => c.NameNormalized).IsUnique();
            clan.HasIndex(c => c.Tag).IsUnique();
            clan.Property(c => c.Faction).HasConversion<short>();
        });

        model.Entity<ClanMember>(member =>
        {
            member.HasKey(m => m.PilotId);
            member.Property(m => m.PilotId).ValueGeneratedNever();
            member.Property(m => m.Role).HasConversion<short>();
            member.HasIndex(m => m.ClanId);
            member.HasOne<Pilot>().WithOne().HasForeignKey<ClanMember>(m => m.PilotId).OnDelete(DeleteBehavior.Cascade);
            member.HasOne<Clan>().WithMany().HasForeignKey(m => m.ClanId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<Friend>(friend =>
        {
            friend.HasKey(f => new { f.PilotId, f.FriendId });
            friend.HasIndex(f => f.FriendId);
            friend.HasOne<Pilot>().WithMany().HasForeignKey(f => f.PilotId).OnDelete(DeleteBehavior.Cascade);
            friend.HasOne<Pilot>().WithMany().HasForeignKey(f => f.FriendId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<PilotGroup>(group =>
        {
            group.ToTable("groups");
            group.HasOne<Pilot>().WithMany().HasForeignKey(g => g.LeaderPilotId).OnDelete(DeleteBehavior.Cascade);
        });

        model.Entity<GroupMember>(member =>
        {
            member.HasKey(m => m.PilotId);
            member.Property(m => m.PilotId).ValueGeneratedNever();
            member.HasIndex(m => m.GroupId);
            member.HasOne<Pilot>().WithOne().HasForeignKey<GroupMember>(m => m.PilotId).OnDelete(DeleteBehavior.Cascade);
            member.HasOne<PilotGroup>().WithMany().HasForeignKey(m => m.GroupId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
