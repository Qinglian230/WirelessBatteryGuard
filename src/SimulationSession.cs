using System;
using System.Collections.Generic;

namespace WirelessBatteryGuard
{
    // Synthetic readings and a logical clock use their own policy instance.
    // This session never reads/writes hardware, persisted settings or live policy state.
    public sealed class SimulationSession
    {
        readonly Settings settings;
        AlertPolicy policy = new AlertPolicy();
        DateTimeOffset now;
        public bool Muted { get; set; }

        public SimulationSession(Settings current, DateTimeOffset start)
        {
            settings = new Settings
            {
                ThresholdPercent = current.ThresholdPercent,
                ReminderMinutes = current.ReminderMinutes,
                FreshnessMinutes = current.FreshnessMinutes,
                SoundEnabled = current.SoundEnabled
            };
            now = start;
        }

        public void Reset()
        {
            policy = new AlertPolicy();
        }

        public void AdvanceToReminder()
        {
            now = now.AddMinutes(settings.ReminderMinutes);
        }

        public List<AlertDecision> Run(double percent, bool charging, bool stale, bool multiple)
        {
            var readings = new List<BatteryReading>
            {
                Make("mouse", "模擬滑鼠", percent, charging, stale)
            };
            if (multiple)
            {
                readings.Add(Make("keyboard", "模擬鍵盤", percent, charging, stale));
            }

            var decisions = policy.Evaluate(readings, settings, now);
            if (Muted)
            {
                foreach (var decision in decisions)
                {
                    decision.PlaySound = false;
                }
            }

            return decisions;
        }

        BatteryReading Make(string id, string name, double percent, bool charging, bool stale)
        {
            return new BatteryReading
            {
                Id = "simulation:" + id,
                Name = name,
                Percent = percent,
                Charging = charging,
                Source = "模擬測試",
                ObservedUtc = stale ? now.AddMinutes(-settings.FreshnessMinutes - 1) : now
            };
        }
    }
}
