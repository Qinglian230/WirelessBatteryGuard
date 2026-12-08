using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using WirelessBatteryGuard;

internal static class MaintenanceChecks
{
    internal static void Run(Action<bool, string> check)
    {
        CheckFailedSave(check);
        CheckOpenFailure(check);
        check(NotificationPopup.ScaledSize(96) == new Size(380, 110),
            "96 DPI preserves original popup dimensions");
        check(NotificationPopup.ScaledSize(144) == new Size(570, 165),
            "150 percent DPI scales popup dimensions");
        check(NotificationPopup.ScaledSize(192) == new Size(760, 220),
            "200 percent DPI scales popup dimensions");
        using (var small = new Bitmap(10, 10))
        using (var large = new Bitmap(10, 10))
        using (var font = new Font("Microsoft JhengHei", 16, FontStyle.Bold))
        {
            small.SetResolution(96, 96);
            large.SetResolution(192, 192);
            using (Graphics first = Graphics.FromImage(small))
            using (Graphics second = Graphics.FromImage(large))
            {
                check(Math.Abs(font.GetHeight(second) / font.GetHeight(first) - 2) < 0.01,
                    "point-sized text scales once with bitmap DPI");
            }
        }
    }

    private static void CheckFailedSave(Action<bool, string> check)
    {
        string fixture = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
            "save-transaction-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fixture);
        string path = Path.Combine(fixture, "settings.json");
        var active = new Settings { ThresholdPercent = 17 };
        SettingsStorage.Save(path, active);
        var serializer = new JavaScriptSerializer();
        string before = serializer.Serialize(active);
        byte[] diskBefore = File.ReadAllBytes(path);
        var candidate = active.Copy();
        candidate.ThresholdPercent = 29;
        bool failed = false;
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            try
            {
                active.SaveAndApply(candidate, value => SettingsStorage.Save(path, value));
            }
            catch (IOException)
            {
                failed = true;
            }
        }

        check(failed && serializer.Serialize(active) == before
            && File.ReadAllBytes(path).SequenceEqual(diskBefore)
            && Directory.GetFiles(fixture, "*.tmp-*").Length == 0,
            "real replacement failure preserves active settings and disk bytes without temporary files");
        File.Delete(path);
        Directory.Delete(fixture);
    }

    private static void CheckOpenFailure(Action<bool, string> check)
    {
        const string sensitive = "private-open-marker";
        var first = new HidEndpoint { Path = sensitive, ProductId = 1 };
        var second = new HidEndpoint { Path = "fixture-second", ProductId = 2 };
        bool reachedSecond = false;
        var provider = new LogitechHidProvider(
            () => new List<HidEndpoint> { first, second },
            endpoint =>
            {
                reachedSecond |= endpoint == second;
                throw new InvalidOperationException(sensitive);
            });
        var result = provider.Read();
        check(reachedSecond && result.Notes.Count(note => note.Contains("InvalidOperationException")) == 2
            && result.Notes.All(note => !note.Contains(sensitive)),
            "opening one HID endpoint can fail without skipping the next or exposing private data");
    }
}
