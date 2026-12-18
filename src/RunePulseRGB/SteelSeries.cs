using System;
using System.Diagnostics;

namespace RunePulseRGB;

// Auto mode: while SteelSeries GG runs it owns the lamp, so color it through GameSense.
// Two writers on one HID device make the lamp flicker unpredictably. Without GG, drive USB directly.
internal sealed class AutoSteelSeries : IDevice
{
    private static readonly ReleaseSettings Silent = new() { Behavior = ReleaseBehavior.ReleaseOnly };
    private readonly IDevice usb, engine;
    private readonly ReleaseSettings usbSettings, engineSettings;
    private readonly Func<bool> ggRunning;
    private readonly Action<string> log;
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private long nextCheck;
    private IDevice active, announced;

    public AutoSteelSeries(IDevice usb, ReleaseSettings usbSettings, IDevice engine, ReleaseSettings engineSettings,
        Func<bool> ggRunning, Action<string> log)
    {
        this.usb = usb;
        this.usbSettings = usbSettings;
        this.engine = engine;
        this.engineSettings = engineSettings;
        this.ggRunning = ggRunning;
        this.log = log;
    }

    internal IDevice Active => active;

    public void Send(int color)
    {
        // A working GameSense connection already proves GG is running; a failure releases and re-probes.
        if (active == null || (active == usb && clock.ElapsedMilliseconds >= nextCheck))
        {
            var wanted = ggRunning() ? engine : usb;
            nextCheck = clock.ElapsedMilliseconds + 3000;
            if (wanted != active)
            {
                // Hand over without a final color, which would fight the new owner.
                active?.Release(ReleaseBehavior.ReleaseOnly, Silent);
                active = wanted;
            }
            if (wanted != announced)
            {
                announced = wanted;
                log(wanted == engine ? "SteelSeries GG is running. Using GameSense so GG and RunePulseRGB don't fight over the lamp."
                    : "SteelSeries GG is not running. Using direct USB.");
            }
        }
        active.Send(color);
    }

    public void Release(ReleaseBehavior behavior, ReleaseSettings settings)
    {
        var device = active;
        active = null;
        nextCheck = 0;
        device?.Release(behavior, device == engine ? engineSettings : usbSettings);
    }
}
