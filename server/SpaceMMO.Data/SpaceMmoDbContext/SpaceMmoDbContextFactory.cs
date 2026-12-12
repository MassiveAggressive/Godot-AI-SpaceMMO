using Microsoft.EntityFrameworkCore.Design;

namespace SpaceMMO.Data;

/// <summary>Lets the <c>dotnet ef</c> tool build the context (creating and applying migrations).</summary>
public sealed class SpaceMmoDbContextFactory : IDesignTimeDbContextFactory<SpaceMmoDbContext>
{
    public SpaceMmoDbContext CreateDbContext(string[] args) =>
        new(SpaceMmoDbContext.CreateOptions(ServerConfig.ConnectionString()));
}
