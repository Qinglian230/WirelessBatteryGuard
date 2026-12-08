using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using WirelessBatteryGuard;

internal static class RobustnessChecks
{
    internal static void Run(Action<bool, string> check)
    {
        string fixture = Path.Combine(AppDomain.CurrentDomain.BaseDirectory,
            "settings-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(fixture);
        CheckSettingsPersistence(fixture, check);
        CheckRecovery(fixture, check);
        CheckSettingsTransaction(fixture, check);
        CheckEndpointIsolation(check);
        CheckProbePaths(check);
        CheckStatusFont(check);
    }

    private static void CheckSettingsPersistence(string fixture, Action<bool, string> check)
    {
        string path = Path.Combine(fixture, "settings.json");
        var settings = new Settings { ThresholdPercent = 17 };
        SettingsStorage.Save(path, settings);
        check(SettingsStorage.Load(path).ThresholdPercent == 17,
            "atomic settings first save creates a valid file");

        settings.ThresholdPercent = 22;
        SettingsStorage.Save(path, settings);
        check(SettingsStorage.Load(path).ThresholdPercent == 22
            && Directory.GetFiles(fixture, "settings.json.tmp-*").Length == 0,
            "atomic replacement updates settings and consumes the temporary file");

        byte[] original = File.ReadAllBytes(path);
        bool failed;
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
        {
            settings.ThresholdPercent = 33;
            failed = Fails(() => SettingsStorage.Save(path, settings));
        }

        check(failed && original.SequenceEqual(File.ReadAllBytes(path))
            && Directory.GetFiles(fixture, "settings.json.tmp-*").Length == 0,
            "failed atomic replacement preserves the old file and cleans the temporary file");

        settings.ThresholdPercent = 0;
        check(Fails(() => SettingsStorage.Save(path, settings))
            && original.SequenceEqual(File.ReadAllBytes(path)),
            "invalid settings cannot overwrite an existing file");
    }

    private static void CheckRecovery(string fixture, Action<bool, string> check)
    {
        string path = Path.Combine(fixture, "invalid.json");
        const string damaged = "{invalid settings payload";
        File.WriteAllText(path, damaged);
        Settings settings;
        bool prompted = false;
        bool loaded = SettingsStorage.TryLoad(path, error =>
        {
            prompted = true;
            return false;
        }, out settings);
        check(prompted && !loaded && settings == null && File.ReadAllText(path) == damaged
            && Directory.GetFiles(fixture, "invalid.json.bad-*").Length == 0,
            "declining recovery preserves the original settings without creating a backup");

        loaded = SettingsStorage.TryLoad(path, error => true, out settings);
        string[] backups = Directory.GetFiles(fixture, "invalid.json.bad-*");
        check(loaded && settings.ThresholdPercent == 10 && !File.Exists(path)
            && backups.Length == 1 && File.ReadAllText(backups[0]) == damaged,
            "approved recovery backs up exact original bytes before using unsaved defaults");

        File.WriteAllText(path, damaged);
        loaded = SettingsStorage.TryLoad(path, error => true, out settings);
        check(loaded && Directory.GetFiles(fixture, "invalid.json.bad-*").Length == 2
            && File.ReadAllText(backups[0]) == damaged,
            "repeated recovery keeps each earlier backup intact");

        bool backupFailed;
        File.WriteAllText(path, damaged);
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
        {
            backupFailed = Fails(() => SettingsStorage.TryLoad(path, error => true, out settings));
        }

        check(backupFailed && File.ReadAllText(path) == damaged,
            "a failed approved backup does not overwrite the original settings");

        File.WriteAllText(path, "{\"ThresholdPercent\":0}");
        check(!SettingsStorage.TryLoad(path, error => false, out settings)
            && File.ReadAllText(path) == "{\"ThresholdPercent\":0}",
            "valid JSON with invalid settings also requires recovery consent");

        bool unexpectedPrompt = false;
        loaded = SettingsStorage.TryLoad(Path.Combine(fixture, "missing.json"), error =>
        {
            unexpectedPrompt = true;
            return false;
        }, out settings);
        check(loaded && !unexpectedPrompt && settings.ThresholdPercent == 10,
            "missing settings still use defaults without a recovery prompt");
    }

    private static void CheckSettingsTransaction(string fixture, Action<bool, string> check)
    {
        var active = new Settings
        {
            ThresholdPercent = 18,
            PollSeconds = 40,
            FreshnessMinutes = 25,
            SoundEnabled = false
        };
        var candidate = active.Copy();
        var serializer = new JavaScriptSerializer();
        check(!ReferenceEquals(active, candidate)
            && serializer.Serialize(active) == serializer.Serialize(candidate),
            "settings copy retains the complete persisted schema without sharing the object");

        candidate.ThresholdPercent = 24;
        candidate.BackgroundAlpha = 90;
        string before = serializer.Serialize(active);
        check(Fails(() => active.SaveAndApply(candidate, value =>
        {
            throw new IOException("synthetic save failure");
        })) && serializer.Serialize(active) == before,
            "failed persistence never changes active in-memory settings");

        bool called = false;
        var invalid = candidate.Copy();
        invalid.PopupSeconds = 0;
        check(Fails(() => active.SaveAndApply(invalid, value => called = true))
            && !called && serializer.Serialize(active) == before,
            "candidate validation precedes persistence and leaves active settings intact");

        bool oldValuesDuringSave = false;
        string path = Path.Combine(fixture, "transaction.json");
        active.SaveAndApply(candidate, value =>
        {
            oldValuesDuringSave = serializer.Serialize(active) == before;
            SettingsStorage.Save(path, value);
        });
        check(oldValuesDuringSave && active.ThresholdPercent == 24 && active.BackgroundAlpha == 90
            && active.PollSeconds == 40 && active.FreshnessMinutes == 25 && !active.SoundEnabled
            && SettingsStorage.Load(path).ThresholdPercent == 24,
            "active settings are applied only after the entire candidate was saved");
    }

    private static void CheckEndpointIsolation(Action<bool, string> check)
    {
        const string sensitive = "private-endpoint-marker";
        var broken = new HidEndpoint { Path = sensitive, Product = "Test broken", ProductId = 1 };
        var healthy = new HidEndpoint { Path = "fixture-healthy", Product = "Test mouse", ProductId = 2 };
        int disposed = 0;
        var provider = new LogitechHidProvider(
            () => new List<HidEndpoint> { broken, healthy },
            endpoint => new FakeHidTransport(endpoint == broken, () => disposed++));
        var result = provider.Read();
        check(result.Readings.Count == 1 && result.Readings[0].Percent == 50
            && result.Readings[0].Name == "Test mouse",
            "an unexpected endpoint failure does not skip a healthy HID endpoint");
        check(result.Notes.Any(note => note.Contains("InvalidOperationException"))
            && result.Notes.All(note => !note.Contains(sensitive)) && disposed == 8,
            "endpoint diagnostics omit paths and transports are disposed on success and failure");

        provider = new LogitechHidProvider(
            () => { throw new IOException(sensitive); },
            endpoint => { throw new InvalidOperationException("must not open"); });
        result = provider.Read();
        check(result.Readings.Count == 0 && result.Notes.Count == 1
            && !result.Notes[0].Contains(sensitive),
            "enumeration error diagnostics also omit private exception messages");
    }

    private static void CheckProbePaths(Action<bool, string> check)
    {
        string relative = Path.Combine("artifacts", "probe-fixture.txt");
        check(MonitorContext.ProbeOutputPath(new[] { "--probe", "--output", relative })
            == Path.GetFullPath(relative),
            "success and error probe reports share absolute output-path resolution");
        check(MonitorContext.ProbeOutputPath(new[] { "--probe", "--output" }) == null
            && MonitorContext.ProbeOutputPath(new[] { "--probe" }) == null,
            "probe output remains optional and ignores a missing path value");
    }

    private static void CheckStatusFont(Action<bool, string> check)
    {
        using (var context = new MonitorContext(new Settings(), true, new string[0]))
        {
            Form form = context.CreateStatusForm();
            Font font = form.Controls.OfType<TextBox>().Single().Font;
            check(font.GetHeight() > 0, "status form owns a usable font while open");
            form.Dispose();
            check(Fails(() => font.GetHeight()), "disposing a status form releases its owned font");
        }
    }

    private static bool Fails(Action action)
    {
        try
        {
            action();
            return false;
        }
        catch
        {
            return true;
        }
    }

    private sealed class FakeHidTransport : IHidTransport
    {
        private readonly bool broken;
        private readonly Action onDispose;

        internal FakeHidTransport(bool broken, Action onDispose)
        {
            this.broken = broken;
            this.onDispose = onDispose;
        }

        public byte[] Request(byte slot, byte feature, byte function, params byte[] payload)
        {
            if (broken)
            {
                throw new InvalidOperationException("private-endpoint-marker");
            }

            if (slot != 1)
            {
                return null;
            }

            if (feature == 0 && function == 1)
            {
                return new byte[] { 2, 0, 0x42 };
            }

            if (feature == 0)
            {
                return new byte[] { payload[0] == 0x10 && payload[1] == 0x04 ? (byte)1 : (byte)0 };
            }

            return function == 0 ? new byte[] { 0, 2 } : new byte[] { 50, 0, 0, 0 };
        }

        public void Dispose()
        {
            onDispose();
        }
    }
}
