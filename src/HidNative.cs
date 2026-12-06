using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using System.Text;
using System.Threading.Tasks;

namespace WirelessBatteryGuard {
    internal sealed class HidEndpoint {
        internal string Path,Product;
        internal int InputLength,OutputLength;
        internal ushort ProductId;
    }
    internal static class HidNative {
        [StructLayout(LayoutKind.Sequential)] struct InterfaceData { public int Size; public Guid ClassGuid; public int Flags; public IntPtr Reserved; }
        [StructLayout(LayoutKind.Sequential)] struct Attributes {public int Size; public ushort VendorId,ProductId,Version;}
        [StructLayout(LayoutKind.Sequential)] struct Caps {
            public ushort Usage,UsagePage,InputLength,OutputLength,FeatureLength;
            [MarshalAs(UnmanagedType.ByValArray,SizeConst=17)] public ushort[] Reserved;
            public ushort LinkNodes,InputButtons,InputValues,InputData,OutputButtons,OutputValues,OutputData,FeatureButtons,FeatureValues,FeatureData;
        }
        [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid guid);
        [DllImport("hid.dll")] static extern bool HidD_GetAttributes(SafeFileHandle file,ref Attributes attributes);
        [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(SafeFileHandle file,out IntPtr data);
        [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr data);
        [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr data,out Caps caps);
        [DllImport("hid.dll")] static extern bool HidD_GetProductString(SafeFileHandle file,byte[] buffer,int length);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern IntPtr SetupDiGetClassDevs(ref Guid guid,string enumerator,IntPtr parent,int flags);
        [DllImport("setupapi.dll",SetLastError=true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set,IntPtr device,ref Guid guid,uint index,ref InterfaceData data);
        [DllImport("setupapi.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set,ref InterfaceData data,IntPtr detail,int length,out int required,IntPtr device);
        [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
        [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] internal static extern SafeFileHandle CreateFile(string path,uint access,uint share,IntPtr security,uint creation,uint flags,IntPtr template);
        internal static List<HidEndpoint> Enumerate() {
            var endpoints=new List<HidEndpoint>(); Guid guid; HidD_GetHidGuid(out guid);
            IntPtr set=SetupDiGetClassDevs(ref guid,null,IntPtr.Zero,0x12);
            if(set==new IntPtr(-1)) throw new IOException("無法列舉 HID 裝置。");
            try {
                for(uint index=0;;index++) {
                    var data=new InterfaceData{Size=Marshal.SizeOf(typeof(InterfaceData))};
                    if(!SetupDiEnumDeviceInterfaces(set,IntPtr.Zero,ref guid,index,ref data)) {
                        int error=Marshal.GetLastWin32Error(); if(error==259) break;
                        throw new System.ComponentModel.Win32Exception(error);
                    }
                    int required; SetupDiGetDeviceInterfaceDetail(set,ref data,IntPtr.Zero,0,out required,IntPtr.Zero);
                    if(required<=0 || required>65536) continue;
                    IntPtr buffer=Marshal.AllocHGlobal(required);
                    try {
                        Marshal.WriteInt32(buffer,IntPtr.Size==8?8:6);
                        if(!SetupDiGetDeviceInterfaceDetail(set,ref data,buffer,required,out required,IntPtr.Zero)) continue;
                        string path=Marshal.PtrToStringUni(IntPtr.Add(buffer,4));
                        using(var file=CreateFile(path,0,3,IntPtr.Zero,3,0,IntPtr.Zero)) {
                            if(file.IsInvalid) continue;
                            var attributes=new Attributes{Size=Marshal.SizeOf(typeof(Attributes))};
                            if(!HidD_GetAttributes(file,ref attributes) || attributes.VendorId!=0x046d) continue;
                            IntPtr parsed; if(!HidD_GetPreparsedData(file,out parsed)) continue;
                            try {
                                Caps caps; if(HidP_GetCaps(parsed,out caps)!=0x110000) continue;
                                // Long HID++ vendor collections only. Never open keyboard/mouse input collections.
                                if(caps.UsagePage<0xff00 || caps.InputLength<20 || caps.OutputLength<20 || caps.InputLength>64 || caps.OutputLength>64) continue;
                                var name=new byte[256]; string product="Logitech "+attributes.ProductId.ToString("X4");
                                if(HidD_GetProductString(file,name,name.Length)) product=Encoding.Unicode.GetString(name).TrimEnd('\0');
                                endpoints.Add(new HidEndpoint{Path=path,Product=product,ProductId=attributes.ProductId,InputLength=caps.InputLength,OutputLength=caps.OutputLength});
                            } finally {HidD_FreePreparsedData(parsed);}
                        }
                    } finally {Marshal.FreeHGlobal(buffer);}
                }
            } finally {SetupDiDestroyDeviceInfoList(set);}
            return endpoints;
        }
    }
    internal sealed class HidTransport : IDisposable {
        readonly FileStream stream;
        readonly HidEndpoint endpoint;
        internal HidTransport(HidEndpoint endpoint) {
            this.endpoint=endpoint;
            var handle=HidNative.CreateFile(endpoint.Path,0xc0000000,3,IntPtr.Zero,3,0x40000000,IntPtr.Zero);
            if(handle.IsInvalid) {handle.Dispose();throw new IOException("HID++ 介面無法開啟。");}
            try {stream=new FileStream(handle,FileAccess.ReadWrite,endpoint.InputLength,true);} catch {handle.Dispose();throw;}
        }
        internal byte[] Request(byte slot,byte feature,byte function,params byte[] payload) {
            return RequestAsync(slot,feature,function,payload).GetAwaiter().GetResult();
        }
        async Task<byte[]> RequestAsync(byte slot,byte feature,byte function,byte[] payload) {
            byte[] request=new byte[endpoint.OutputLength]; request[0]=0x11;request[1]=slot;request[2]=feature;request[3]=(byte)((function<<4)|0x0d);
            Array.Copy(payload,0,request,4,Math.Min(payload.Length,request.Length-4));
            var deadline=DateTime.UtcNow.AddMilliseconds(350);
            await Bounded(stream.WriteAsync(request,0,request.Length),deadline).ConfigureAwait(false);
            while(DateTime.UtcNow<deadline) {
                byte[] response=new byte[endpoint.InputLength];
                var read=stream.ReadAsync(response,0,response.Length);
                await Bounded(read,deadline).ConfigureAwait(false);
                int length=read.Result;
                if(length<7) continue;
                if(HidProtocol.IsError(response,slot,feature,request[3])) return null;
                if(HidProtocol.IsReply(response,slot,feature,request[3])) {
                    var result=new byte[length-4];Array.Copy(response,4,result,0,result.Length);return result;
                }
            }
            throw new TimeoutException("HID++ 回應逾時。");
        }
        async Task Bounded(Task task,DateTime deadline) {
            int remaining=Math.Max(1,(int)(deadline-DateTime.UtcNow).TotalMilliseconds);
            if(await Task.WhenAny(task,Task.Delay(remaining)).ConfigureAwait(false)!=task) {
                stream.Dispose();
                // Observe eventual cancellation/failure after closing the overlapped handle.
                ObserveFailure(task);
                throw new TimeoutException("HID++ 查詢逾時。");
            }
            await task.ConfigureAwait(false);
        }
        static void ObserveFailure(Task task) {task.ContinueWith(t=>{var ignored=t.Exception;},TaskContinuationOptions.OnlyOnFaulted);}
        public void Dispose(){stream.Dispose();}
    }
}
