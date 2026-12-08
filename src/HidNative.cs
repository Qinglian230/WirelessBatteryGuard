using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Text;
using System.Threading.Tasks;

namespace WirelessBatteryGuard
{
    internal sealed class HidEndpoint
    {
        internal string Path;
        internal string Product;
        internal int InputLength;
        internal int OutputLength;
        internal ushort ProductId;
    }

    internal static class HidNative
    {
        internal const uint ShareReadWrite = 3;
        internal const uint OpenExisting = 3;
        internal const uint ReadWriteAccess = 0xc0000000;
        internal const uint OverlappedIo = 0x40000000;
        private const ushort LogitechVendorId = 0x046d;
        private const int HidPStatusSuccess = 0x110000;
        private const int PresentDeviceInterfaces = 0x12;
        private const int ErrorNoMoreItems = 259;
        private const int MaximumInterfaceDetailBytes = 65536;
        private const int InterfacePathOffset = 4;
        private const int InterfaceHeaderSize64 = 8;
        private const int InterfaceHeaderSize32 = 6;
        private const ushort VendorUsagePageStart = 0xff00;
        private const int MaximumReportLength = 64;
        private const int ProductStringBufferBytes = 256;
        [StructLayout(LayoutKind.Sequential)]
        struct InterfaceData
        {
            public int Size;
            public Guid ClassGuid;
            public int Flags;
            public IntPtr Reserved;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Attributes
        {
            public int Size;
            public ushort VendorId;
            public ushort ProductId;
            public ushort Version;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Caps
        {
            public ushort Usage;
            public ushort UsagePage;
            public ushort InputLength;
            public ushort OutputLength;
            public ushort FeatureLength;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 17)]
            public ushort[] Reserved;
            public ushort LinkNodes;
            public ushort InputButtons;
            public ushort InputValues;
            public ushort InputData;
            public ushort OutputButtons;
            public ushort OutputValues;
            public ushort OutputData;
            public ushort FeatureButtons;
            public ushort FeatureValues;
            public ushort FeatureData;
        }

        [DllImport("hid.dll")]
        static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("hid.dll")]
        static extern bool HidD_GetAttributes(SafeFileHandle file, ref Attributes attributes);
        [DllImport("hid.dll")]
        static extern bool HidD_GetPreparsedData(SafeFileHandle file, out IntPtr data);
        [DllImport("hid.dll")]
        static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")]
        static extern int HidP_GetCaps(IntPtr data, out Caps caps);
        [DllImport("hid.dll")]
        static extern bool HidD_GetProductString(SafeFileHandle file, byte[] buffer, int length);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern IntPtr SetupDiGetClassDevs(ref Guid guid, string enumerator, IntPtr parent, int flags);
        [DllImport("setupapi.dll", SetLastError = true)]
        static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr device, ref Guid guid, uint index, ref InterfaceData data);
        [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref InterfaceData data, IntPtr detail, int length, out int required, IntPtr device);
        [DllImport("setupapi.dll")]
        static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        internal static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
        internal static List<HidEndpoint> Enumerate()
        {
            var endpoints = new List<HidEndpoint>();
            Guid guid;
            HidD_GetHidGuid(out guid);
            IntPtr set = SetupDiGetClassDevs(ref guid, null, IntPtr.Zero, PresentDeviceInterfaces);
            if (set == new IntPtr(-1))
            {
                throw new IOException("無法列舉 HID 裝置。");
            }

            try
            {
                for (uint index = 0;; index++)
                {
                    var data = new InterfaceData
                    {
                        Size = Marshal.SizeOf(typeof(InterfaceData))
                    };
                    if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref guid, index, ref data))
                    {
                        int error = Marshal.GetLastWin32Error();
                        if (error == ErrorNoMoreItems)
                        {
                            break;
                        }

                        throw new System.ComponentModel.Win32Exception(error);
                    }

                    int required;
                    SetupDiGetDeviceInterfaceDetail(set, ref data, IntPtr.Zero, 0, out required, IntPtr.Zero);
                    if (required <= 0 || required > MaximumInterfaceDetailBytes)
                    {
                        continue;
                    }

                    IntPtr buffer = Marshal.AllocHGlobal(required);
                    try
                    {
                        // cbSize includes native alignment; the UTF-16 path still starts at byte 4.
                        Marshal.WriteInt32(buffer, IntPtr.Size == 8 ? InterfaceHeaderSize64 : InterfaceHeaderSize32);
                        if (!SetupDiGetDeviceInterfaceDetail(set, ref data, buffer, required, out required, IntPtr.Zero))
                        {
                            continue;
                        }

                        string path = Marshal.PtrToStringUni(IntPtr.Add(buffer, InterfacePathOffset));
                        using (var file = CreateFile(path, 0, ShareReadWrite, IntPtr.Zero, OpenExisting, 0, IntPtr.Zero))
                        {
                            if (file.IsInvalid)
                            {
                                continue;
                            }

                            var attributes = new Attributes
                            {
                                Size = Marshal.SizeOf(typeof(Attributes))
                            };
                            if (!HidD_GetAttributes(file, ref attributes) || attributes.VendorId != LogitechVendorId)
                            {
                                continue;
                            }

                            IntPtr parsed;
                            if (!HidD_GetPreparsedData(file, out parsed))
                            {
                                continue;
                            }

                            try
                            {
                                Caps caps;
                                if (HidP_GetCaps(parsed, out caps) != HidPStatusSuccess)
                                {
                                    continue;
                                }

                                // Long HID++ vendor collections only. Never open keyboard/mouse input collections.
                                if (caps.UsagePage < VendorUsagePageStart || caps.InputLength < HidProtocol.LongReportLength || caps.OutputLength < HidProtocol.LongReportLength || caps.InputLength > MaximumReportLength || caps.OutputLength > MaximumReportLength)
                                {
                                    continue;
                                }

                                var name = new byte[ProductStringBufferBytes];
                                string product = "Logitech " + attributes.ProductId.ToString("X4");
                                if (HidD_GetProductString(file, name, name.Length))
                                {
                                    product = Encoding.Unicode.GetString(name).TrimEnd('\0');
                                }

                                endpoints.Add(new HidEndpoint { Path = path, Product = product, ProductId = attributes.ProductId, InputLength = caps.InputLength, OutputLength = caps.OutputLength });
                            }
                            finally
                            {
                                HidD_FreePreparsedData(parsed);
                            }
                        }
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(buffer);
                    }
                }
            }
            finally
            {
                SetupDiDestroyDeviceInfoList(set);
            }

            return endpoints;
        }
    }

    internal interface IHidTransport : IDisposable
    {
        byte[] Request(byte slot, byte feature, byte function, params byte[] payload);
    }

    internal sealed class HidTransport : IHidTransport
    {
        private const int RequestTimeoutMilliseconds = 350;
        readonly FileStream stream;
        readonly HidEndpoint endpoint;
        internal HidTransport(HidEndpoint endpoint)
        {
            this.endpoint = endpoint;
            var handle = HidNative.CreateFile(endpoint.Path, HidNative.ReadWriteAccess, HidNative.ShareReadWrite, IntPtr.Zero, HidNative.OpenExisting, HidNative.OverlappedIo, IntPtr.Zero);
            if (handle.IsInvalid)
            {
                handle.Dispose();
                throw new IOException("HID++ 介面無法開啟。");
            }

            try
            {
                stream = new FileStream(handle, FileAccess.ReadWrite, endpoint.InputLength, true);
            }
            catch
            {
                handle.Dispose();
                throw;
            }
        }

        public byte[] Request(byte slot, byte feature, byte function, params byte[] payload)
        {
            return RequestAsync(slot, feature, function, payload).GetAwaiter().GetResult();
        }

        async Task<byte[]> RequestAsync(byte slot, byte feature, byte function, byte[] payload)
        {
            byte[] request = new byte[endpoint.OutputLength];
            request[0] = HidProtocol.LongReportId;
            request[1] = slot;
            request[2] = feature;
            request[3] = (byte)((function << HidProtocol.FunctionShift) | HidProtocol.SoftwareId);
            Array.Copy(payload, 0, request, HidProtocol.ParameterOffset, Math.Min(payload.Length, request.Length - HidProtocol.ParameterOffset));
            var deadline = DateTime.UtcNow.AddMilliseconds(RequestTimeoutMilliseconds);
            await Bounded(stream.WriteAsync(request, 0, request.Length), deadline).ConfigureAwait(false);
            while (DateTime.UtcNow < deadline)
            {
                byte[] response = new byte[endpoint.InputLength];
                var read = stream.ReadAsync(response, 0, response.Length);
                await Bounded(read, deadline).ConfigureAwait(false);
                int length = read.Result;
                if (length < HidProtocol.MinimumReplyLength)
                {
                    continue;
                }

                if (HidProtocol.IsError(response, slot, feature, request[3]))
                {
                    return null;
                }

                if (HidProtocol.IsReply(response, slot, feature, request[3]))
                {
                    var result = new byte[length - HidProtocol.ParameterOffset];
                    Array.Copy(response, HidProtocol.ParameterOffset, result, 0, result.Length);
                    return result;
                }
            }

            throw new TimeoutException("HID++ 回應逾時。");
        }

        async Task Bounded(Task task, DateTime deadline)
        {
            int remaining = Math.Max(1, (int)(deadline - DateTime.UtcNow).TotalMilliseconds);
            if (await Task.WhenAny(task, Task.Delay(remaining)).ConfigureAwait(false) != task)
            {
                stream.Dispose();
                // Observe eventual cancellation/failure after closing the overlapped handle.
                ObserveFailure(task);
                throw new TimeoutException("HID++ 查詢逾時。");
            }

            await task.ConfigureAwait(false);
        }

        static void ObserveFailure(Task task)
        {
            task.ContinueWith(t =>
            {
                var ignored = t.Exception;
            }, TaskContinuationOptions.OnlyOnFaulted);
        }

        public void Dispose()
        {
            stream.Dispose();
        }
    }
}
