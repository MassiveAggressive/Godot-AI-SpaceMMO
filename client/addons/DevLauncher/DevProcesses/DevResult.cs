#if TOOLS
namespace SpaceMMO.Client.DevLauncher;

/// <summary>What a command has to say for the log, and whether it failed.</summary>
public readonly record struct DevResult(string Text, bool Failed = false)
{
    public static DevResult Failure(string text) => new(text, true);

    public static implicit operator DevResult(string text) => new(text);
}
#endif
