using Godot;

namespace SpaceMMO.Client.Dev;

/// <summary>
/// User arguments given after <c>--</c> on the Godot command line, e.g.
/// <c>Godot --path client -- --name=Pilot1 --autopilot</c>.
/// </summary>
public static class CommandLine
{
    private static readonly string[] Args = OS.GetCmdlineUserArgs();

    /// <summary>True if <c>--flag</c> is present.</summary>
    public static bool Has(string flag) => System.Array.IndexOf(Args, $"--{flag}") >= 0;

    /// <summary>The value of <c>--key=value</c>, or null.</summary>
    public static string? Value(string key)
    {
        var prefix = $"--{key}=";
        foreach (var arg in Args)
            if (arg.StartsWith(prefix))
                return arg[prefix.Length..];
        return null;
    }
}
