namespace SpaceMMO.Data;

/// <summary>A login. Its game character is the <see cref="Pilot"/>.</summary>
public sealed class Account
{
    public long Id { get; set; }

    /// <summary>As typed at registration (shown back to the user).</summary>
    public required string Username { get; set; }

    /// <summary>Lower-case form, unique: "Ali" and "ali" are the same account.</summary>
    public required string UsernameNormalized { get; set; }

    /// <summary>Salted PBKDF2 hash (ASP.NET Core <c>PasswordHasher</c>); never the password itself.</summary>
    public required string PasswordHash { get; set; }

    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? LastLoginAt { get; set; }
    public bool IsBanned { get; set; }

    public Pilot? Pilot { get; set; }
}
