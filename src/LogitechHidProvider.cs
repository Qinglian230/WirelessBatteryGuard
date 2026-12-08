using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace WirelessBatteryGuard
{
    public static class HidProtocol
    {
        internal const byte ShortReportId = 0x10;
        internal const byte LongReportId = 0x11;
        internal const byte ReceiverSlot = 0xff;
        internal const byte LegacyError = 0x8f;
        internal const byte FeatureError = 0xff;
        internal const byte SoftwareId = 0x0d;
        internal const int FunctionShift = 4;
        internal const int ParameterOffset = 4;
        internal const int MinimumReplyLength = 7;
        internal const int LongReportLength = 20;
        internal const int BatteryLevelFeature = 0x1000;
        internal const int BatteryVoltageFeature = 0x1001;
        internal const int UnifiedBatteryFeature = 0x1004;
        internal const int DeviceNameFeature = 0x0005;
        private const int MinimumBatteryPayloadLength = 3;
        private const int DischargingStatus = 0;
        private const int ChargeCompleteStatus = 3;
        private const int SlowChargingStatus = 4;
        public static bool IsReply(byte[] report, byte slot, byte feature, byte command)
        {
            return report != null && report.Length >= MinimumReplyLength && (report[0] == ShortReportId || report[0] == LongReportId) && report[1] == slot && report[2] == feature && report[3] == command;
        }

        public static bool IsError(byte[] report, byte slot, byte feature, byte command)
        {
            return report != null && report.Length >= MinimumReplyLength && report[1] == slot && (report[2] == FeatureError || report[2] == LegacyError) && report[3] == feature && report[4] == command;
        }

        public static BatteryReading ParseBattery(int feature, byte[] payload, bool percentSupported, DateTimeOffset now)
        {
            if (payload == null || payload.Length < MinimumBatteryPayloadLength)
            {
                return null;
            }

            if (feature != BatteryLevelFeature && feature != UnifiedBatteryFeature)
            {
                return null;
            }

            int status = payload[2];
            if (feature == UnifiedBatteryFeature && (!percentSupported || status > ChargeCompleteStatus))
            {
                return null;
            }

            if (feature == BatteryLevelFeature && status > SlowChargingStatus)
            {
                return null;
            }

            double percent = payload[0];
            if (percent > 100)
            {
                return null;
            }

            if (status == ChargeCompleteStatus)
            {
                percent = 100;
            }

            bool charging = status != DischargingStatus;
            // Legacy 0x1000 reports zero as unknown during charging; it is not an empty battery.
            return new BatteryReading
            {
                Percent = feature == BatteryLevelFeature && charging && status != ChargeCompleteStatus ? (double?)null : percent,
                Charging = charging,
                Coarse = feature == BatteryLevelFeature,
                ObservedUtc = now,
                Source = "HID++ " + feature.ToString("X4")
            };
        }
    }

    public sealed class LogitechHidProvider : IBatteryProvider
    {
        private const byte RootFeatureIndex = 0;
        private const byte GetFeatureFunction = 0;
        private const byte GetProtocolVersionFunction = 1;
        private const byte PingMarker = 0x42;
        private const byte MinimumProtocolMajor = 2;
        private const byte StateOfChargeCapability = 2;
        private const byte GetCapabilitiesFunction = 0;
        private const byte GetUnifiedBatteryStatusFunction = 1;
        private const byte GetBatteryLevelFunction = 0;
        private const byte GetNameLengthFunction = 0;
        private const byte GetNamePartFunction = 1;
        private const int FeatureIdByteShift = 8;
        private const int MaximumDeviceNameLength = 100;
        private const int IdentityHashCharacters = 16;
        private static readonly byte[] DeviceSlots =
        {
            1,
            2,
            3,
            4,
            5,
            6,
            HidProtocol.ReceiverSlot
        };
        private readonly Func<List<HidEndpoint>> enumerateEndpoints;
        private readonly Func<HidEndpoint, IHidTransport> openTransport;

        public LogitechHidProvider()
            : this(HidNative.Enumerate, endpoint => new HidTransport(endpoint))
        {
        }

        internal LogitechHidProvider(Func<List<HidEndpoint>> enumerateEndpoints,
            Func<HidEndpoint, IHidTransport> openTransport)
        {
            this.enumerateEndpoints = enumerateEndpoints;
            this.openTransport = openTransport;
        }
        public string Name
        {
            get
            {
                return "Logitech HID++";
            }
        }

        public ProviderResult Read()
        {
            var result = new ProviderResult();
            int endpoints = 0;
            int responding = 0;
            try
            {
                var seen = new HashSet<string>();
                foreach (var endpoint in enumerateEndpoints())
                {
                    // One long-report collection per physical HID path; timeout bounded per slot.
                    if (!seen.Add(endpoint.Path))
                    {
                        continue;
                    }

                    endpoints++;
                    try
                    {
                        foreach (byte slot in DeviceSlots)
                        {
                            try
                            {
                                using (var transport = openTransport(endpoint))
                                {
                                    var ping = transport.Request(slot, RootFeatureIndex, GetProtocolVersionFunction, 0, 0, PingMarker);
                                    if (ping == null || ping.Length < 3 || ping[0] < MinimumProtocolMajor || ping[0] == HidProtocol.LegacyError || ping[2] != PingMarker)
                                    {
                                        continue;
                                    }

                                    responding++;
                                    int feature = HidProtocol.UnifiedBatteryFeature;
                                    byte index = FindFeature(transport, slot, feature);
                                    bool percent = true;
                                    if (index != 0)
                                    {
                                        var caps = transport.Request(slot, index, GetCapabilitiesFunction);
                                        percent = caps != null && caps.Length >= 2 && (caps[1] & StateOfChargeCapability) != 0;
                                    }

                                    if (index == 0 || !percent)
                                    {
                                        feature = HidProtocol.BatteryLevelFeature;
                                        index = FindFeature(transport, slot, feature);
                                    }

                                    if (index == 0)
                                    {
                                        byte voltage = FindFeature(transport, slot, HidProtocol.BatteryVoltageFeature);
                                        result.Notes.Add("HID++ PID " + endpoint.ProductId.ToString("X4") + " slot " + slot + "：無百分比電池功能；電壓功能 index=" + voltage + "。");
                                        continue;
                                    }

                                    var payload = transport.Request(slot, index, feature == HidProtocol.UnifiedBatteryFeature ? GetUnifiedBatteryStatusFunction : GetBatteryLevelFunction);
                                    var reading = HidProtocol.ParseBattery(feature, payload, percent, DateTimeOffset.UtcNow);
                                    if (reading == null)
                                    {
                                        continue;
                                    }

                                    reading.Name = ReadName(transport, slot, endpoint.Product);
                                    using (var sha = SHA256.Create())
                                    {
                                        reading.Id = "hidpp:" + BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(endpoint.Path.ToLowerInvariant()))).Replace("-", "").Substring(0, IdentityHashCharacters) + ":" + slot;
                                    }

                                    result.Readings.Add(reading);
                                }
                            }
                            catch (TimeoutException)
                            {
                            }
                            catch (System.IO.IOException)
                            {
                            }
                            catch (UnauthorizedAccessException)
                            {
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        // Exception messages can contain HID paths. Record only a non-identifying type/PID.
                        result.Notes.Add("HID++ PID " + endpoint.ProductId.ToString("X4")
                            + "：介面讀取失敗（" + ex.GetType().Name + "）。");
                    }
                }

                result.Notes.Add("HID++：" + endpoints + " 個相容介面，" + responding + " 個協定回應，" + result.Readings.Count + " 個可讀取電量的裝置。");
            }
            catch (Exception ex)
            {
                // Enumeration failures must not expose device paths through exception messages.
                result.Notes.Add("HID++：" + ex.GetType().Name + "。");
            }

            return result;
        }

        static byte FindFeature(IHidTransport transport, byte slot, int feature)
        {
            var reply = transport.Request(slot, RootFeatureIndex, GetFeatureFunction, (byte)(feature >> FeatureIdByteShift), (byte)feature);
            return reply != null && reply.Length > 0 ? reply[0] : (byte)0;
        }

        static string ReadName(IHidTransport transport, byte slot, string fallback)
        {
            try
            {
                byte index = FindFeature(transport, slot, HidProtocol.DeviceNameFeature);
                if (index == 0)
                {
                    return fallback;
                }

                var length = transport.Request(slot, index, GetNameLengthFunction);
                if (length == null || length.Length == 0 || length[0] == 0 || length[0] > MaximumDeviceNameLength)
                {
                    return fallback;
                }

                var name = new List<byte>();
                while (name.Count < length[0])
                {
                    var part = transport.Request(slot, index, GetNamePartFunction, (byte)name.Count);
                    if (part == null || part.Length == 0)
                    {
                        return fallback;
                    }

                    int count = Math.Min(part.Length, length[0] - name.Count);
                    for (int i = 0; i < count; i++)
                    {
                        name.Add(part[i]);
                    }
                }

                return Encoding.UTF8.GetString(name.ToArray()).TrimEnd('\0');
            }
            catch
            {
                return fallback;
            }
        }
    }
}
