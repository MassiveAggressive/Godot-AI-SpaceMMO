using System.Runtime.InteropServices;

namespace SpaceMMO.ZoneServer;

/// <summary>
/// On Windows, asks for a 1 ms system timer while the server runs. Without it <c>Thread.Sleep(1)</c> sleeps about
/// 15 ms, and every packet would wait that long before the server looks at it. Does nothing on other systems,
/// whose sleeps are already fine-grained.
/// </summary>
public sealed class TimerResolution : IDisposable
{
    private readonly bool _active;

    public TimerResolution()
    {
        if (OperatingSystem.IsWindows())
            _active = TimeBeginPeriod(1) == 0;
    }

    public void Dispose()
    {
        if (_active) TimeEndPeriod(1);
    }

    [DllImport("winmm.dll", EntryPoint = "timeBeginPeriod")]
    private static extern uint TimeBeginPeriod(uint milliseconds);

    [DllImport("winmm.dll", EntryPoint = "timeEndPeriod")]
    private static extern uint TimeEndPeriod(uint milliseconds);
}
