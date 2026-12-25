using System.Security.Cryptography;

namespace SpaceMMO.Data;

/// <summary>
/// Settings the server programs share: the database connection and the key that signs tokens. Each comes from an
/// environment variable when set (production), otherwise from a file in the repository's <c>.dev</c> folder
/// (local development; the folder is not committed).
/// </summary>
public static class ServerConfig
{
    public const string ConnectionStringVariable = "SPACEMMO_DB";
    public const string SigningKeyVariable = "SPACEMMO_TOKEN_KEY";

    public static string ConnectionString() =>
        Environment.GetEnvironmentVariable(ConnectionStringVariable) is { Length: > 0 } fromEnvironment
            ? fromEnvironment
            : ReadDevFile("db-connection.txt") ??
              throw new InvalidOperationException(
                  $"No database connection: set {ConnectionStringVariable} or create .dev/db-connection.txt.");

    /// <summary>
    /// The secret both the account API (signing) and the zone servers (checking) use for tokens. In development
    /// it is created on first use.
    /// </summary>
    public static byte[] SigningKey()
    {
        if (Environment.GetEnvironmentVariable(SigningKeyVariable) is { Length: > 0 } fromEnvironment)
            return Convert.FromBase64String(fromEnvironment);

        var path = DevFilePath("token-key.txt");
        if (!File.Exists(path))
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var file = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
                using var writer = new StreamWriter(file);
                writer.Write(Convert.ToBase64String(RandomNumberGenerator.GetBytes(64)));
            }
            catch (IOException)
            {
                // Another program created it at the same moment; read theirs.
            }
        }
        return Convert.FromBase64String(File.ReadAllText(path).Trim());
    }

    private static string? ReadDevFile(string name)
    {
        var path = DevFilePath(name);
        return File.Exists(path) ? File.ReadAllText(path).Trim() : null;
    }

    private static string DevFilePath(string name) => Path.Combine(RepositoryRoot(), ".dev", name);

    /// <summary>The folder holding SpaceMMO.slnx, found by walking up from the program's folder.</summary>
    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "SpaceMMO.slnx")))
                return dir.FullName;
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "SpaceMMO.slnx")))
                return dir.FullName;
        throw new InvalidOperationException("Repository root (SpaceMMO.slnx) not found; set the environment variables.");
    }
}
