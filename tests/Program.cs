using System.Text.Json;
using RunePulseRGB;
using static RunePulseRGB.Lights;

void Check(bool ok, string name)
{
    if (!ok) throw new Exception(name);
    Console.WriteLine("PASS " + name);
}

Check(new ReleaseSettings().Behavior == ReleaseBehavior.Automatic, "automatic release by default");
NetworkChecks.Run(Check);
if (OperatingSystem.IsWindows())
{
    // Route the real WriteFile call to a temporary file instead of touching a live USB device.
    var field = typeof(UsbLamp).GetField("handle",
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
    foreach (var (mode, color) in new[] {
        (ReleaseBehavior.Automatic, 0x012345), (ReleaseBehavior.RestorePrevious, Idle),
        (ReleaseBehavior.CustomColor, 0x012345), (ReleaseBehavior.TurnOff, 0), (ReleaseBehavior.ReleaseOnly, Idle) })
    {
        string path = Path.GetTempFileName();
        try
        {
            using var handle = File.OpenHandle(path, FileMode.Create, FileAccess.Write, FileShare.None);
            var lamp = new UsbLamp();
            var settings = new ReleaseSettings { Color = 0x012345 };
            field.SetValue(lamp, handle);
            lamp.Send(0xff0000);
            lamp.Release(mode, settings);
            lamp.Release(mode, settings);
            var expected = UsbLamp.Report(0xff0000).AsEnumerable();
            if (color != Idle) expected = expected.Concat(UsbLamp.Report(color));
            Check(handle.IsClosed && File.ReadAllBytes(path).SequenceEqual(expected),
                $"USB closes once with correct final reports for {mode}");
        }
        finally { File.Delete(path); }
    }
}
var fx = new Effects();
Check(fx.Preview(Effect.Healthy, 0) == 0x00ff00 && fx.Preview(Effect.Resting,.17f) == 0x00b000
    && fx.Preview(Effect.Comfort,.17f) == 0x66ff00, "green defaults at heartbeat peaks");
foreach (var e in Effects.All.Skip(1))
{
    var custom = new Effects();
    var (main, accent) = Effects.Defaults(e);
    Check(main > 0 && (e == Effect.Respawn || Math.Min(main >> 16, Math.Min(main >> 8 & 255, main & 255)) <= 0x45),
        "saturated default or white respawn " + e);
    custom.SetColor(e, 0x123456);
    float sample = e is Effect.Cold or Effect.Wet ? .12f : 0f;
    Check(custom.Preview(e, sample) != fx.Preview(e, sample), "custom primary " + e);
    if (accent >= 0)
    {
        int baseline = custom.Preview(e, .125f);
        custom.SetColor(e, 0x110077, true);
        Check(baseline != custom.Preview(e, .125f), "custom accent " + e);
    }
}
var live = new Effects();
var night = new Effects();
night.Set(Effect.Healthy, true, 0);
night.Set(Effect.Cold, true, 0);
Check(night.Render(0) == Ready && night.Render(.12f) == 0x00f91e && night.Render(.24f) == Ready, "soft Cold tint over green");
Check(night.Preview(Effect.Cold, .12f) == night.Render(.12f), "Cold preview matches healthy baseline");
night.ColdStrength = 0;
Check(night.Render(.12f) == Ready && night.Current == Effect.Healthy, "zero Cold strength releases priority");
night.ColdStrength = 100;
Check(night.Render(.12f) == 0x00cfff, "adjustable full Cold peak");
night.ColdStrength = 12;
night.Set(Effect.Freezing, true, 0);
Check(night.Render(.12f) == 0x6345ff, "Freezing stays full strength");
night.Set(Effect.Freezing, false, 0);
night.Set(Effect.Healthy, false, 0);
Check(night.Render(.12f) == 0x00181e, "Cold with no background uses black");
night.Set(Effect.Healthy, true, 0);
night.Set(Effect.Wet, true, 0);
Check(night.Render(.12f) == 0x00f91e, "overlapping Cold and Wet do not amplify the tint");
night.Set(Effect.Cold, false, 0);
Check(night.Render(0) == Ready && night.Render(.12f) == 0x00e81e && night.Render(.24f) == Ready, "soft Wet tint over green");
Check(night.Preview(Effect.Wet, .12f) == night.Render(.12f), "Wet preview matches gameplay");
night.WetStrength = 0;
Check(night.Render(.12f) == Ready && night.Current == Effect.Healthy, "zero Wet strength releases priority");
night.WetStrength = 100;
Check(night.Render(.12f) == 0x0045ff, "adjustable full Wet peak");
live.Set(Effect.Healthy, true, 0);
live.SetColor(Effect.Healthy, 0xab12cd);
Check(live.Render(1) == 0xab12cd && live.Preview(Effect.Healthy, 1) == live.Render(1), "live and preview share colors");
Check(live.Preview(Effect.BossDefeated, 0) == 0xff0000 && live.Preview(Effect.BossDefeated, 2.6f / 3) == 0x00ff00,
    "saturated rainbow rotation");
var status = new OverlayStatus();
fx.Set(Effect.Healthy, true, 0);
fx.Set(Effect.EmptyFood, true, 0);
foreach (float time in new[] { 3f, 15f })
{
    int pulse = fx.Render(time);
    status.Update(fx.Current, false, time);
    Check(pulse != Ready && status.Title.Contains("EmptyFood"), "overlay names amber reminder at " + time);
    int normal = fx.Render(time + 1.3f);
    status.Update(fx.Current, false, time + 1.3f);
    Check(normal == Ready && status.Title.Contains("Healthy") && status.Detail.Contains("EmptyFood"), "recent pulse remains readable");
    Check(status.HudTitle == "Healthy" && status.HudDetail == "Was Food slot", "HUD remembers short food pulse");
    status.Update(fx.Current, false, time + 4.4f);
    Check(!status.Detail.Contains("EmptyFood"), "previous label expires");
    Check(status.HudDetail == "", "HUD secondary label clears");
}
status.Update(Effect.Burning, true, 20);
Check(status.Title == "Preview: Burning", "preview identified");
Check(status.HudTitle == "Burning" && status.HudDetail == "Preview", "HUD preview uses secondary text");
status.Reset();
Check(status.Title == "Idle" && status.Detail == "RunePulseRGB", "overlay reset");
Check(status.HudTitle == "Idle" && status.HudDetail == "", "HUD reset");
fx.Clear();
fx.Set(Effect.Healthy, true, 0);
fx.Resources(.31f, .21f, 0, 0, 30, 20, 20, 0);
Check(fx.Render(0) == Ready, "healthy, no Eitr bar");
fx.Resources(.31f,.20f,0,80,30,20,20,0);
Check(fx.Render(0) == Tired, "stamina boundary");
fx.Resources(.30f,.20f,0,80,30,20,20,0);
Check(fx.Render(0) == Critical, "health priority");
fx.Fire(Effect.Damage, 0, .3f);
Check(fx.Render(0) == Hit && fx.Render(.31f) == Critical, "damage priority and expiry");
fx.Resources(.01f,0,0,80,0,0,0,1);
Check(fx.Render(1) == Ready, "warnings disabled");
fx.Resources(1,1,16,80,30,20,20,2);
Check(fx.Winner(2) == Effect.LowEitr, "Eitr threshold");
foreach (var e in Effects.All.Where(Effects.Tick))
{
    fx.Clear();
    fx.Set(Effect.Resting, true, 0);
    fx.Set(e, true, 10);
    Check(fx.Winner(10) == e && fx.Winner(10.26f) == Effect.Resting && fx.Winner(11.49f) == Effect.Resting
        && fx.Winner(11.52f) == e, e + " short tick, 1.5s cadence, underlying effect restored");
}
fx.Clear();
var order = new[] { Effect.Death, Effect.Burning, Effect.Damage, Effect.LowHealth, Effect.Wet, Effect.LowEitr,
    Effect.Parry, Effect.Boss, Effect.Skill, Effect.Sleeping, Effect.Resting, Effect.Healthy };
foreach (var e in order) fx.Set(e, true, 1);
foreach (var e in order)
{
    Check(fx.Winner(1) == e, "priority and toggle " + e);
    fx.Enabled[(int)e] = false;
}
Check(fx.Render(1) == Idle, "all layers disabled");
Check(fx.Color(Effect.Death, 2, 0, false) == 0 && fx.Color(Effect.Respawn, 2, 0, false) == Ready,
    "death to black, respawn to green");
Check(fx.Color(Effect.Resting,.17f,18,false) > fx.Color(Effect.Resting,.17f,0,false), "comfort warmth");
Check(fx.Color(Effect.Burning,0,0,true) == fx.Color(Effect.Burning,.15f,0,true), "reduced flicker");
foreach (var e in Effects.All.Skip(1))
    if (fx.Color(e,.13f,5,false) <= 0 || fx.Color(e,.13f,5,true) <= 0) throw new Exception("Missing preview " + e);
Check(true, "every preview renders in both modes");
fx = new Effects();
fx.Set(Effect.EmptyFood, true, 0);
fx.Fire(Effect.Respawn, 0, 2);
Check(fx.Winner(0) == Effect.Respawn && fx.Winner(3) == Effect.EmptyFood, "respawn before food reminder");
fx.Reduced = true;
Check(fx.Preview(Effect.Poison,.5f) > 0 && fx.Preview(Effect.Poison,.9f) == 0, "reduced tick preview");
Check(Effects.Soften(0, 0xffffff, .02f) == 0x080808 && Effects.Soften(0, Idle, .02f) == Idle,
    "reduced transitions and idle release");
fx.Clear();
fx.Transitions(0, 120, false, false, true, null, false);
Check(fx.Winner(0) == Effect.None, "no false gained or ready on login");
fx.Transitions(60, 60, false, false, true, null, false);
Check(fx.Winner(60) == Effect.RestedExpiring && fx.Winner(62) == Effect.None, "rested countdown gaps");
fx.Transitions(120, null, false, false, true, null, false);
Check(fx.Winner(120) == Effect.RestedExpired, "rested expired");
fx.Transitions(140, 600, false, true, true, null, false);
Check(fx.Winner(140) == Effect.RestedGained, "rested acquired");
fx.Transitions(151, 589, false, false, true, null, false);
Check(fx.Winner(151) == Effect.PowerReady, "cooldown ended");
fx.Transitions(152, 588, true, false, true, null, false);
fx.Transitions(153, 587, true, false, true, null, false);
Check(fx.Winner(153) == Effect.None, "no repeated stagger or ready");
var raid = new object();
fx.Transitions(160, null, false, false, false, raid, true);
Check(fx.Winner(160) == Effect.RaidStart, "raid start");
fx.Transitions(170, null, false, false, false, raid, false);
fx.Transitions(171, null, false, false, false, raid, true);
Check(fx.Winner(171) == Effect.None, "no false raid end or restart on re-entry");
fx.Transitions(180, null, false, false, false, null, false);
Check(fx.Winner(180) == Effect.RaidEnd, "raid ended");
OpenRgbChecks.Run(Check);
Check(UsbLamp.Matches(@"\\?\HID#VID_1038&PID_1500#device") &&
    !UsbLamp.Matches(@"\\?\HID#VID_1038&PID_12AD#other") &&
    !UsbLamp.Matches(@"\\?\HID#VID_1038&PID_15001#other"), "USB device filter");
var report = UsbLamp.Report(0x123456);
Check(report.Length == 33 && report.Take(6).SequenceEqual(new byte[]{0,7,0,18,52,86})
    && report.Skip(6).All(b => b == 0), "UsbLamp RGB report");
if (OperatingSystem.IsWindows()) Console.WriteLine("HID scan: " + (UsbLamp.Find() == null ? "lamp absent" : "found lamp"));
Check(GameSense.ReadPort("{\"address\": \"127.0.0.1:51234\"}") == 51234, "GG discovery");
using var binding = JsonDocument.Parse(GameSense.Binding());
var handlers = binding.RootElement.GetProperty("handlers");
Check(handlers.GetArrayLength() == 104 && handlers[0].GetProperty("zone").GetString() == "one"
    && handlers[102].GetProperty("zone").GetString() == "one-hundred-three" &&
    handlers[103].GetProperty("zone").GetString() == "all", "GG zones");
using var payload = JsonDocument.Parse(GameSense.Payload(0x123456));
var rgb = payload.RootElement.GetProperty("data").GetProperty("frame").GetProperty("status");
Check(rgb.GetProperty("red").GetInt32() == 18 && rgb.GetProperty("green").GetInt32() == 52
    && rgb.GetProperty("blue").GetInt32() == 86, "GG context color");
Check(Wled.Frame(0x123456,2).SequenceEqual(new byte[]{2,2,18,52,86,18,52,86}), "WLED DRGB");
var fake = new Fake();
var policy = new ReleaseSettings();
var output = new Output(fake, Console.WriteLine, policy);
output.Color = Critical;
Check(SpinWait.SpinUntil(() => fake.Current == Critical, 1000), "worker sends");
output.Color = Idle;
Check(SpinWait.SpinUntil(() => fake.Current == Idle, 1000), "worker releases on logout");
output.Color = Ready;
Check(SpinWait.SpinUntil(() => fake.Current == Ready, 1000), "output reacquired");
policy.Behavior = ReleaseBehavior.TurnOff;
output.Stop();
Check(fake.Last == ReleaseBehavior.TurnOff && fake.Releases == 2, "live policy, one release per session");
Check(fake.Current == Idle, "shutdown releases active device before returning");

var failed = new Fake { Fail = true };
var failedOutput = new Output(failed, Console.WriteLine, policy);
failedOutput.Color = Ready;
Check(SpinWait.SpinUntil(() => failed.Releases == 1, 1000), "fault closes device");
failedOutput.Stop();
Check(failed.Last == ReleaseBehavior.ReleaseOnly && failed.Releases == 1, "no final color on failure");

// Auto: GG owns the lamp while it runs; hand over without a final color.
{
    var usbFake = new Fake();
    var ggFake = new Fake();
    var usbPolicy = new ReleaseSettings { Color = 1 };
    var ggPolicy = new ReleaseSettings { Color = 2 };
    bool ggUp = false;
    var logs = new List<string>();
    var auto = new AutoSteelSeries(usbFake, usbPolicy, ggFake, ggPolicy, () => ggUp, logs.Add);
    var recheck = typeof(AutoSteelSeries).GetField("nextCheck",
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
    auto.Send(0x112233);
    Check(usbFake.Current == 0x112233 && ggFake.Current == Idle, "Auto uses USB without GG");
    ggUp = true;
    auto.Send(0x223344);
    Check(ggFake.Current == Idle && usbFake.Current == 0x223344, "Auto waits for the next GG check");
    recheck.SetValue(auto, 0L);
    auto.Send(0x334455);
    Check(usbFake.Releases == 1 && usbFake.Last == ReleaseBehavior.ReleaseOnly && ggFake.Current == 0x334455,
        "Auto hands the lamp to GG silently");
    auto.Release(ReleaseBehavior.Automatic, usbPolicy);
    Check(ggFake.Releases == 1 && ggFake.Last == ReleaseBehavior.Automatic && ggFake.LastSettings == ggPolicy,
        "Auto releases GameSense with its own settings");
    auto.Release(ReleaseBehavior.Automatic, usbPolicy);
    Check(ggFake.Releases == 1 && usbFake.Releases == 1, "Auto releases once");
    auto.Send(0x556677);
    ggUp = false;
    recheck.SetValue(auto, 0L);
    auto.Send(0x445566);
    Check(ggFake.Current == 0x445566, "Auto skips GG probes while GameSense works");
    auto.Release(ReleaseBehavior.ReleaseOnly, usbPolicy);
    auto.Send(0x445566);
    Check(usbFake.Current == 0x445566 && logs.Count == 3, "Auto returns to USB after GG exits and logs each switch");
}
if (OperatingSystem.IsWindows())
{
    var field = typeof(UsbLamp).GetField("handle",
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!;
    foreach (var (mode, color) in new[] { (ReleaseBehavior.Automatic, Idle), (ReleaseBehavior.CustomColor, 0x012345) })
    {
        string path = Path.GetTempFileName();
        try
        {
            using var handle = File.OpenHandle(path, FileMode.Create, FileAccess.Write, FileShare.None);
            var lamp = new UsbLamp { Yield = () => true };
            field.SetValue(lamp, handle);
            lamp.Send(0xff0000);
            lamp.Release(mode, new ReleaseSettings { Color = 0x012345 });
            var expected = UsbLamp.Report(0xff0000).AsEnumerable();
            if (color != Idle) expected = expected.Concat(UsbLamp.Report(color));
            Check(handle.IsClosed && File.ReadAllBytes(path).SequenceEqual(expected), "USB yields fallback to GG for " + mode);
        }
        finally { File.Delete(path); }
    }
}
Console.WriteLine("GG detection: " + (GameSense.Running() ? "running" : "not running"));

if (OperatingSystem.IsWindows() && args.Contains("--check-usb-release"))
{
    if (System.Diagnostics.Process.GetProcessesByName("valheim").Length > 0)
        throw new InvalidOperationException("Close Valheim before running the USB test.");
    if (UsbLamp.Find() == null) throw new IOException("No supported lamp connected.");
    var lamp = new UsbLamp();
    var defaults = new ReleaseSettings();
    try
    {
        lamp.Send(0x0044cc);
        Thread.Sleep(1000);
    }
    finally { lamp.Release(defaults.Behavior, defaults); }
    Console.WriteLine("USB accepted blue and automatic green release reports.");
}

sealed class Fake : IDevice
{
    public volatile int Current = Idle;
    public bool Fail;
    public void Send(int color)
    {
        if (Fail) throw new IOException("Simulated failure");
        Current = color;
    }
    public ReleaseBehavior Last;
    public ReleaseSettings LastSettings;
    public volatile int Releases;
    public void Release(ReleaseBehavior behavior, ReleaseSettings settings)
    {
        Last = behavior;
        LastSettings = settings;
        Releases++;
        Current = Idle;
    }
}
