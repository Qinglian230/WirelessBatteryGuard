using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace WirelessBatteryGuard {
    public static class HidProtocol {
        public static bool IsReply(byte[] report,byte slot,byte feature,byte command) {
            return report!=null && report.Length>=7 && (report[0]==0x10 || report[0]==0x11) && report[1]==slot && report[2]==feature && report[3]==command;
        }
        public static bool IsError(byte[] report,byte slot,byte feature,byte command) {
            return report!=null && report.Length>=7 && report[1]==slot && (report[2]==0xff || report[2]==0x8f) && report[3]==feature && report[4]==command;
        }
        public static BatteryReading ParseBattery(int feature,byte[] payload,bool percentSupported,DateTimeOffset now) {
            if(payload==null || payload.Length<3) return null;
            if(feature!=0x1000 && feature!=0x1004) return null;
            int status=payload[2];
            if(feature==0x1004 && (!percentSupported || status>3)) return null;
            if(feature==0x1000 && status>4) return null;
            double percent=payload[0]; if(percent>100) return null;
            if(status==3) percent=100;
            bool charging=status!=0;
            return new BatteryReading{Percent=feature==0x1000 && charging && status!=3 ? (double?)null : percent,Charging=charging,Coarse=feature==0x1000,ObservedUtc=now,Source="HID++ "+feature.ToString("X4")};
        }
    }
    public sealed class LogitechHidProvider : IBatteryProvider {
        public string Name {get{return "Logitech HID++";}}
        public ProviderResult Read() {
            var result=new ProviderResult(); int endpoints=0,responding=0;
            try {
                var seen=new HashSet<string>();
                foreach(var endpoint in HidNative.Enumerate()) {
                    // One long-report collection per physical HID path; timeout bounded per slot.
                    if(!seen.Add(endpoint.Path)) continue; endpoints++;
                    foreach(byte slot in new byte[]{1,2,3,4,5,6,0xff}) {
                        try {
                            using(var transport=new HidTransport(endpoint)) {
                                var ping=transport.Request(slot,0,1,0,0,0x42);
                                if(ping==null || ping.Length<3 || ping[0]<2 || ping[0]==0x8f || ping[2]!=0x42) continue;
                                responding++;
                                int feature=0x1004;
                                byte index=FindFeature(transport,slot,feature);
                                bool percent=true;
                                if(index!=0) {var caps=transport.Request(slot,index,0);percent=caps!=null && caps.Length>=2 && (caps[1]&2)!=0;}
                                if(index==0 || !percent) {feature=0x1000;index=FindFeature(transport,slot,feature);}
                                if(index==0) {byte voltage=FindFeature(transport,slot,0x1001);result.Notes.Add("HID++ PID "+endpoint.ProductId.ToString("X4")+" slot "+slot+"：無百分比電池功能；電壓功能 index="+voltage+"。");continue;}
                                var payload=transport.Request(slot,index,(byte)(feature==0x1004?1:0));
                                var reading=HidProtocol.ParseBattery(feature,payload,percent,DateTimeOffset.UtcNow);
                                if(reading==null) continue;
                                reading.Name=ReadName(transport,slot,endpoint.Product);
                                using(var sha=SHA256.Create()) reading.Id="hidpp:"+BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(endpoint.Path.ToLowerInvariant()))).Replace("-","").Substring(0,16)+":"+slot;
                                result.Readings.Add(reading);
                            }
                        } catch(TimeoutException) {} catch(System.IO.IOException) {} catch(UnauthorizedAccessException) {}
                    }
                }
                result.Notes.Add("HID++："+endpoints+" 個相容介面，"+responding+" 個協定回應，"+result.Readings.Count+" 個可讀取電量的裝置。");
            } catch(Exception ex) {result.Notes.Add("HID++："+ex.Message);}
            return result;
        }
        static byte FindFeature(HidTransport transport,byte slot,int feature) {
            var reply=transport.Request(slot,0,0,(byte)(feature>>8),(byte)feature);
            return reply!=null && reply.Length>0 ? reply[0] : (byte)0;
        }
        static string ReadName(HidTransport transport,byte slot,string fallback) {
            try {
                byte index=FindFeature(transport,slot,5);if(index==0) return fallback;
                var length=transport.Request(slot,index,0);if(length==null || length.Length==0 || length[0]==0 || length[0]>100) return fallback;
                var name=new List<byte>();
                while(name.Count<length[0]) {
                    var part=transport.Request(slot,index,1,(byte)name.Count);if(part==null || part.Length==0) return fallback;
                    int count=Math.Min(part.Length,length[0]-name.Count);for(int i=0;i<count;i++) name.Add(part[i]);
                }
                return Encoding.UTF8.GetString(name.ToArray()).TrimEnd('\0');
            } catch {return fallback;}
        }
    }
}
