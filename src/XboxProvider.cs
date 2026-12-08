using System;
using Windows.Gaming.Input;
using Windows.System.Power;

namespace WirelessBatteryGuard
{
    public sealed class XboxProvider : IBatteryProvider
    {
        public string Name
        {
            get
            {
                return "Windows Gamepad";
            }
        }

        public ProviderResult Read()
        {
            var result = new ProviderResult();
            int i = 0;
            try
            {
                foreach (var pad in Gamepad.Gamepads)
                {
                    i++;
                    var report = ((IGameControllerBatteryInfo)pad).TryGetBatteryReport();
                    if (report == null || !report.RemainingCapacityInMilliwattHours.HasValue || !report.FullChargeCapacityInMilliwattHours.HasValue || report.FullChargeCapacityInMilliwattHours.Value <= 0 || report.Status == BatteryStatus.NotPresent)
                    {
                        continue;
                    }

                    // Idle means zero charge rate, not physical charging. Preserve the existing
                    // conservative suppression: only confirmed Discharging can notify. Changing
                    // this mapping also changes AlertPolicy's episode/sound re-arm behavior.
                    result.Readings.Add(new BatteryReading { Id = "xbox:slot:" + i, Name = "Xbox / Windows 搖桿 " + i, Source = Name, Percent = 100.0 * report.RemainingCapacityInMilliwattHours.Value / report.FullChargeCapacityInMilliwattHours.Value, Charging = report.Status != BatteryStatus.Discharging, Coarse = true, ObservedUtc = DateTimeOffset.UtcNow });
                }

                if (i == 0)
                {
                    result.Notes.Add("未連接 Windows Gamepad 搖桿。");
                }
            }
            catch (Exception ex)
            {
                result.Notes.Add("Windows Gamepad：" + ex.Message);
            }

            return result;
        }
    }
}
