using System;
using System.Diagnostics;
using System.Threading;

namespace RunePulseRGB;

internal static class Lights
{
    public const int Idle = -1, Ready = 0x00ff00, Tired = 0xff7400, Critical = 0xff0000, Hit = 0xff1760;
    public static readonly Effect[] Preview = { Effect.Healthy, Effect.LowStamina, Effect.LowHealth, Effect.Damage };


}

public enum ReleaseBehavior { Automatic, RestorePrevious, CustomColor, TurnOff, ReleaseOnly }

// Copy config values on the Unity thread. Output workers never read Unity objects.
internal sealed class ReleaseSettings
{
    public volatile ReleaseBehavior Behavior;
    public volatile int Color = Lights.Ready;

    public int FinalColor(ReleaseBehavior behavior, bool needsFallback = false) => behavior switch
    {
        ReleaseBehavior.Automatic when needsFallback => Color,
        ReleaseBehavior.CustomColor => Color,
        ReleaseBehavior.TurnOff => 0,
        _ => Lights.Idle
    };
}

internal interface IDevice
{
    void Send(int color);
    void Release(ReleaseBehavior behavior, ReleaseSettings settings);
}

// Each device owns a worker. Never queue stale frames or wait for USB/network I/O in Update.
internal sealed class Output
{
    public volatile int Color = Lights.Idle;
    private volatile bool stopping;
    private readonly Thread worker;
    private readonly IDevice device;
    private readonly Action<string> log;

    private readonly ReleaseSettings settings;

    public Output(IDevice device, Action<string> log, ReleaseSettings settings)
    {
        this.settings = settings;
        this.device = device;
        this.log = message => log(device.GetType().Name + ": " + message);
        worker = new Thread(Run) { IsBackground = true, Name = "RunePulseRGB " + device.GetType().Name };
        worker.Start();
    }

    private void Run()
    {
        var clock = Stopwatch.StartNew();
        long due = 0;
        int last = Lights.Idle;
        bool failed = false;
        while (!stopping)
        {
            int current = Color;
            if (current == Lights.Idle)
            {
                if (last != Lights.Idle) Release();
                last = Lights.Idle;
                due = 0;
            }
            else if (clock.ElapsedMilliseconds >= due || (!failed && current != last))
            {
                try
                {
                    device.Send(current);
                    if (failed || last == Lights.Idle) log("output active");
                    last = current;
                    failed = false;
                    due = clock.ElapsedMilliseconds + 750;
                }
                catch (Exception e)
                {
                    if (!failed) log(e.Message + " Retrying every 3 seconds.");
                    failed = true;
                    Release(fault: true);
                    last = Lights.Idle;
                    due = clock.ElapsedMilliseconds + 3000;
                }
            }
            Thread.Sleep(20);
        }
        if (last != Lights.Idle) Release();
    }

    private void Release(bool fault = false)
    {
        try { device.Release(fault ? ReleaseBehavior.ReleaseOnly : settings.Behavior, settings); }
        catch (Exception e) { log("Could not release lighting: " + e.Message); }
    }

    public void Stop()
    {
        stopping = true;
        worker.Join(500);
    }
}
