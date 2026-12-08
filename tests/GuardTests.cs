using System;
using System.Linq;
using WirelessBatteryGuard;

class GuardTests
{
    static int passed;
    static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-07T01:00:00Z");
    static void Check(bool condition, string name)
    {
        if (!condition)
        {
            throw new Exception("FAIL: " + name);
        }

        Console.WriteLine("PASS: " + name);
        passed++;
    }

    static BatteryReading Reading(string id, double percent)
    {
        return new BatteryReading
        {
            Id = id,
            Name = id,
            Percent = percent,
            ObservedUtc = Now,
            Source = "test"
        };
    }

    [STAThread]
    static void Main()
    {
        try
        {
            var settings = new Settings();
            var policy = new AlertPolicy();
            var low = Reading("mouse", 10);
            Check(policy.Evaluate(new[] { low }, settings, Now).Single().PlaySound, "10% triggers first sound");
            Check(policy.Evaluate(new[] { low }, settings, Now.AddMinutes(1)).Count == 0, "polling does not repeat early");
            Check(!policy.Evaluate(new[] { low }, settings, Now.AddMinutes(5)).Single().PlaySound, "five-minute follow-up is silent");
            policy.Evaluate(new BatteryReading[0], settings, Now.AddMinutes(6));
            Check(!policy.Evaluate(new[] { low }, settings, Now.AddMinutes(10)).Single().PlaySound, "disconnect does not re-arm sound");
            policy.Evaluate(new[] { Reading("mouse", 11) }, settings, Now.AddMinutes(11));
            Check(!policy.Evaluate(new[] { low }, settings, Now.AddMinutes(15)).Single().PlaySound, "threshold jitter does not re-arm sound");
            policy.Evaluate(new[] { Reading("mouse", 50) }, settings, Now.AddMinutes(16));
            Check(policy.Evaluate(new[] { low }, settings, Now.AddMinutes(17)).Single().PlaySound, "confirmed battery recovery re-arms sound");
            var charging = Reading("mouse", 0);
            charging.Charging = true;
            charging.Percent = null;
            Check(policy.Evaluate(new[] { charging }, settings, Now).Count == 0, "unknown percentage while charging does not alert");
            Check(policy.Evaluate(new[] { low }, settings, Now).Single().PlaySound, "charging re-arms next discharge episode");
            var invalid = Reading("invalid", double.NaN);
            var future = Reading("future", 1);
            future.ObservedUtc = Now.AddMinutes(6);
            Check(new AlertPolicy().Evaluate(new[] { invalid, future, Reading("negative", -1), Reading("too-high", 101) }, settings, Now).Count == 0, "invalid and future readings do not alert");
            Check(new AlertPolicy().Evaluate(new[] { low }, settings, Now.AddMinutes(31)).Count == 0, "stale battery does not alert");
            Check(new AlertPolicy().Evaluate(new[] { Reading("zero", 0) }, settings, Now).Count == 1, "zero percent remains a valid warning");
            Check(new AlertPolicy().Evaluate(new[] { low, Reading("keyboard", 5) }, settings, Now).Count == 2, "devices track low battery independently");
            settings.SoundEnabled = false;
            Check(!new AlertPolicy().Evaluate(new[] { low }, settings, Now).Single().PlaySound, "mute setting prevents first sound");
            string json = "{\"battery/g502x-plus/percentage\":{\"percentage\":50,\"time\":\"2026-12-07T01:00:00Z\"},\"battery/g915/percentage\":{\"percentage\":9,\"time\":\"2026-12-07T01:00:00Z\"},\"private/account\":\"not exported\"}";
            var cached = GHubProvider.Parse(json);
            Check(cached.Count == 2 && cached.Any(r => r.Id == "ghub:g915" && r.Percent == 9), "G HUB discovers multiple model keys without a hardcoded list");
            Check(cached[0].Name == "G502X PLUS", "G HUB model key parsing");
            Check(GHubProvider.Parse("{\"battery/bad/percentage\":{\"percentage\":null,\"time\":\"2026-12-07T01:00:00Z\"},\"battery/invalid/percentage\":{\"percentage\":true,\"time\":\"bad\"}}").Count == 0, "malformed G HUB entries are ignored");
            Check(GHubProvider.Parse("{}").Count == 0, "empty cache does not invent a device");
            var unified = HidProtocol.ParseBattery(0x1004, new byte[] { 9, 1, 0, 0 }, true, Now);
            Check(unified.Percent == 9 && unified.Charging == false, "unified battery percentage and discharge parsing");
            Check(HidProtocol.ParseBattery(0x1004, new byte[] { 0, 1, 0, 0 }, false, Now) == null, "coarse-only 1004 does not become false zero percent");
            Check(HidProtocol.ParseBattery(0x1004, new byte[] { 9, 1, 4, 0 }, true, Now) == null, "charging error does not become discharge");
            Check(HidProtocol.ParseBattery(0x1004, new byte[] { 101, 0, 0, 0 }, true, Now) == null, "invalid HID battery percentage rejected");
            Check(HidProtocol.ParseBattery(0x1000, new byte[] { 0, 0, 1 }, true, Now).Percent == null, "legacy unknown percentage during charging stays unknown");
            Check(HidProtocol.ParseBattery(0x1000, new byte[] { 0, 0, 3 }, true, Now).Percent == 100, "legacy charge complete maps to full");
            Check(HidProtocol.ParseBattery(0x1000, new byte[] { 10 }, true, Now) == null, "truncated HID payload rejected");
            Check(HidProtocol.IsReply(new byte[] { 0x11, 1, 7, 0x1d, 10, 0, 0 }, 1, 7, 0x1d), "HID reply correlation");
            Check(!HidProtocol.IsReply(new byte[] { 0x11, 2, 7, 0x1d, 10, 0, 0 }, 1, 7, 0x1d), "other receiver slot ignored");
            Check(!HidProtocol.IsReply(new byte[] { 0x11, 1, 7, 0x1e, 10, 0, 0 }, 1, 7, 0x1d), "other application software ID ignored");
            Check(HidProtocol.IsError(new byte[] { 0x11, 1, 0xff, 7, 0x1d, 2, 0 }, 1, 7, 0x1d), "HID protocol errors recognized");
            var direct = Reading("physical-1", 42);
            direct.Name = "G502 X PLUS";
            direct.Source = "HID++ 1004";
            var second = Reading("physical-2", 80);
            second.Name = direct.Name;
            second.Source = direct.Source;
            Check(ReadingMerger.Merge(cached.Concat(new[] { direct, second })).Count == 3, "G HUB fallback deduplicated while identical physical models remain separate");
            var simulationSettings = new Settings();
            var simulation = new SimulationSession(simulationSettings, Now);
            Check(simulation.Run(50, false, false, false).Count == 0, "simulation above threshold does not notify");
            Check(simulation.Run(10, false, false, false).Single().PlaySound, "simulation exercises real first-alert policy");
            Check(simulation.Run(10, false, false, false).Count == 0, "simulation preserves cooldown between submissions");
            simulation.AdvanceToReminder();
            Check(!simulation.Run(10, false, false, false).Single().PlaySound, "simulation fast-forward produces a silent reminder without wall-clock wait");
            simulation.Reset();
            Check(simulation.Run(5, false, false, true).Count == 2, "simulation supports independent mouse and keyboard");
            simulation.Reset();
            Check(simulation.Run(5, true, false, false).Count == 0 && simulation.Run(5, false, true, false).Count == 0, "charging and stale simulations suppress notifications");
            simulation.Reset();
            simulation.Muted = true;
            var muted = simulation.Run(5, false, false, false).Single();
            Check(!muted.PlaySound && muted.Reading.Id.StartsWith("simulation:") && muted.Reading.Source == "模擬測試", "test mute and identifiers stay isolated");
            simulation.Muted = false;
            simulation.Reset();
            Check(simulation.Run(5, false, false, false).Single().PlaySound, "simulation reset re-enables first sound");
            var livePolicy = new AlertPolicy();
            livePolicy.Evaluate(new[] { Reading("live", 5) }, simulationSettings, Now);
            simulation.Reset();
            simulation.Run(5, false, false, false);
            Check(!livePolicy.Evaluate(new[] { Reading("live", 5) }, simulationSettings, Now.AddMinutes(5)).Single().PlaySound, "simulation never resets real notification history");
            var snapshot = new SimulationSession(simulationSettings, Now);
            simulationSettings.ThresholdPercent = 20;
            Check(snapshot.Run(15, false, false, false).Count == 0 && simulationSettings.ThresholdPercent == 20, "simulation snapshots threshold without mutating user settings");
            RobustnessChecks.Run(Check);
            MaintenanceChecks.Run(Check);
            Console.WriteLine("All " + passed + " checks passed.");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            Environment.ExitCode = 1;
        }
    }
}
