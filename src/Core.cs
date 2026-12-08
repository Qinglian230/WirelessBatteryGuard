using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace WirelessBatteryGuard
{
    public sealed class BatteryReading
    {
        private const int AllowedFutureClockSkewMinutes = 5;
        private const int MaximumPercentage = 100;
        public string Id { get; set; }
        public string Name { get; set; }
        public string Source { get; set; }
        public double? Percent { get; set; }
        public bool? Charging { get; set; }
        public bool Coarse { get; set; }
        public DateTimeOffset ObservedUtc { get; set; }

        public bool IsFresh(DateTimeOffset now, int minutes)
        {
            return Percent.HasValue
                && !double.IsNaN(Percent.Value)
                && !double.IsInfinity(Percent.Value)
                && Percent >= 0
                && Percent <= MaximumPercentage
                && IsRecent(now, minutes);
        }

        public bool IsRecent(DateTimeOffset now, int minutes)
        {
            double age = (now - ObservedUtc).TotalMinutes;
            return age >= -AllowedFutureClockSkewMinutes && age <= minutes;
        }

        public override string ToString()
        {
            return Name + ": " + (Percent.HasValue ? Percent.Value.ToString("0.#") + "%" : "未知") + (Coarse ? "（等級）" : "") + (Charging == true ? " · 充電中" : "") + " · " + Source;
        }
    }

    public sealed class ProviderResult
    {
        public readonly List<BatteryReading> Readings = new List<BatteryReading>();
        public readonly List<string> Notes = new List<string>();
    }

    public interface IBatteryProvider
    {
        string Name { get; }

        ProviderResult Read();
    }

    public sealed class Settings
    {
        public int ThresholdPercent { get; set; }
        public int PollSeconds { get; set; }
        public int ReminderMinutes { get; set; }
        public int FreshnessMinutes { get; set; }
        public int PopupSeconds { get; set; }
        public int BackgroundAlpha { get; set; }
        public bool SoundEnabled { get; set; }
        public bool DirectHidEnabled { get; set; }
        public bool XboxEnabled { get; set; }

        public Settings()
        {
            ThresholdPercent = 10;
            PollSeconds = 30;
            ReminderMinutes = 5;
            FreshnessMinutes = 30;
            PopupSeconds = 10;
            BackgroundAlpha = 150;
            SoundEnabled = true;
            DirectHidEnabled = true;
            XboxEnabled = true;
        }

        public static string DataDirectory
        {
            get
            {
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WirelessBatteryGuard");
            }
        }

        public static string FilePath
        {
            get
            {
                return Path.Combine(DataDirectory, "settings.json");
            }
        }

        public void Validate()
        {
            bool invalid = !IsInRange(ThresholdPercent, 1, 99)
                || !IsInRange(PollSeconds, 10, 3600)
                || !IsInRange(ReminderMinutes, 1, 1440)
                || !IsInRange(FreshnessMinutes, 1, 1440)
                || !IsInRange(PopupSeconds, 2, 60)
                || !IsInRange(BackgroundAlpha, 40, 255);
            if (invalid)
            {
                throw new ArgumentException("設定超出允許範圍。");
            }
        }

        private static bool IsInRange(int value, int minimum, int maximum)
        {
            return value >= minimum && value <= maximum;
        }

        public static Settings Load()
        {
            return SettingsStorage.Load(FilePath);
        }

        public void Save()
        {
            SettingsStorage.Save(FilePath, this);
        }

        internal Settings Copy()
        {
            // All persisted properties are value types. Copying retains future value-type settings too.
            return (Settings)MemberwiseClone();
        }

        internal void SaveAndApply(Settings candidate, Action<Settings> save)
        {
            candidate.Validate();
            save(candidate);

            // The shared object is updated only after persistence succeeds.
            ThresholdPercent = candidate.ThresholdPercent;
            PollSeconds = candidate.PollSeconds;
            ReminderMinutes = candidate.ReminderMinutes;
            FreshnessMinutes = candidate.FreshnessMinutes;
            PopupSeconds = candidate.PopupSeconds;
            BackgroundAlpha = candidate.BackgroundAlpha;
            SoundEnabled = candidate.SoundEnabled;
            DirectHidEnabled = candidate.DirectHidEnabled;
            XboxEnabled = candidate.XboxEnabled;
        }
    }

    public sealed class AlertDecision
    {
        public BatteryReading Reading;
        public bool PlaySound;
    }

    public sealed class AlertPolicy
    {
        private const int RecoveryHysteresisPercent = 2;
        class State
        {
            public bool Sounded;
            public DateTimeOffset Next;
        }

        readonly Dictionary<string, State> states = new Dictionary<string, State>();
        public List<AlertDecision> Evaluate(IEnumerable<BatteryReading> readings, Settings settings, DateTimeOffset now)
        {
            var decisions = new List<AlertDecision>();
            foreach (var reading in readings)
            {
                if (string.IsNullOrEmpty(reading.Id) || !reading.IsRecent(now, settings.FreshnessMinutes))
                {
                    continue;
                }

                State state;
                if (!states.TryGetValue(reading.Id, out state))
                {
                    states.Add(reading.Id, state = new State());
                }

                if (reading.Charging == true)
                {
                    state.Sounded = false;
                    state.Next = DateTimeOffset.MinValue;
                    continue;
                }

                if (!reading.IsFresh(now, settings.FreshnessMinutes))
                {
                    continue;
                }

                if (reading.Percent > settings.ThresholdPercent + RecoveryHysteresisPercent)
                {
                    state.Sounded = false;
                    state.Next = DateTimeOffset.MinValue;
                    continue;
                }

                if (reading.Percent > settings.ThresholdPercent || now < state.Next)
                {
                    continue;
                }

                decisions.Add(new AlertDecision { Reading = reading, PlaySound = settings.SoundEnabled && !state.Sounded });
                state.Sounded = true;
                state.Next = now.AddMinutes(settings.ReminderMinutes);
            }

            return decisions;
        }
    }

    public static class ReadingMerger
    {
        public static string ModelKey(string name)
        {
            return new string((name ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray()).Replace("logitech", "");
        }

        public static List<BatteryReading> Merge(IEnumerable<BatteryReading> readings)
        {
            var all = readings.ToList();
            // Only collapse the G HUB model cache when live HID++ already reports that model.
            // Never collapse two distinct physical HID++ devices with the same model name.
            var direct = new HashSet<string>(all.Where(r => r.Source.StartsWith("HID++")).Select(r => ModelKey(r.Name)));
            return all.Where(r => r.Source != "G HUB" || !direct.Contains(ModelKey(r.Name))).GroupBy(r => r.Id).Select(g => g.OrderByDescending(r => r.ObservedUtc).First()).ToList();
        }
    }
}
