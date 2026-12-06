using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Web.Script.Serialization;
namespace WirelessBatteryGuard {
public sealed class GHubProvider : IBatteryProvider {
 public string Name {get{return "G HUB";}}    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_open_v2(byte[] path,out IntPtr db,int flags,IntPtr vfs);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_prepare_v2(IntPtr db,byte[] sql,int length,out IntPtr stmt,IntPtr tail);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_step(IntPtr stmt);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern IntPtr sqlite3_column_blob(IntPtr stmt,int column);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_column_bytes(IntPtr stmt,int column);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_finalize(IntPtr stmt);
    [DllImport("winsqlite3.dll", CallingConvention=CallingConvention.Cdecl)] static extern int sqlite3_close(IntPtr db);
 public static List<BatteryReading> Parse(string json) {
  var parser=new JavaScriptSerializer{MaxJsonLength=16777216};
  var data=parser.Deserialize<Dictionary<string,object>>(json);
  var results=new List<BatteryReading>();
  if(data==null) return results;
  foreach(var entry in data) {
   if(!entry.Key.StartsWith("battery/",StringComparison.Ordinal) || !entry.Key.EndsWith("/percentage",StringComparison.Ordinal)) continue;
   var reading=entry.Value as Dictionary<string,object>; object rawPercent,rawTime;
   if(reading==null || !reading.TryGetValue("percentage",out rawPercent) || !reading.TryGetValue("time",out rawTime) || rawPercent==null || rawPercent is bool) continue;
   double percent; DateTimeOffset reported;
   if(!double.TryParse(Convert.ToString(rawPercent,CultureInfo.InvariantCulture),NumberStyles.Float,CultureInfo.InvariantCulture,out percent) || double.IsNaN(percent) || double.IsInfinity(percent) || percent<0 || percent>100) continue;
   if(!DateTimeOffset.TryParse(Convert.ToString(rawTime,CultureInfo.InvariantCulture),CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out reported)) continue;
   string model=entry.Key.Substring(8,entry.Key.Length-8-11);
   if(string.IsNullOrWhiteSpace(model)) continue;
   results.Add(new BatteryReading{Id="ghub:"+model,Name=model.Replace('-',' ').Replace('_',' ').ToUpperInvariant(),Source="G HUB",Percent=percent,ObservedUtc=reported});
  }
  return results;
 }
 public ProviderResult Read() {
  var result=new ProviderResult(); IntPtr db=IntPtr.Zero,stmt=IntPtr.Zero;
  try {
   var agents=Process.GetProcessesByName("lghub_agent"); bool running=agents.Length>0;
   foreach(var agent in agents) agent.Dispose();
   if(!running) {result.Notes.Add("G HUB 未執行；G HUB 備援來源未啟用。");return result;}
   string path=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"LGHUB","settings.db");
   if(sqlite3_open_v2(Encoding.UTF8.GetBytes(path+"\0"),out db,1,IntPtr.Zero)!=0) throw new IOException("無法唯讀開啟 G HUB 資料庫。");
   byte[] sql=Encoding.UTF8.GetBytes("SELECT file FROM data ORDER BY _id DESC LIMIT 1\0");
   if(sqlite3_prepare_v2(db,sql,sql.Length,out stmt,IntPtr.Zero)!=0 || sqlite3_step(stmt)!=100) throw new IOException("G HUB 尚無電量快取。");
   int length=sqlite3_column_bytes(stmt,0); if(length<=0 || length>16777216) throw new IOException("G HUB 資料大小無效。");
   byte[] bytes=new byte[length]; Marshal.Copy(sqlite3_column_blob(stmt,0),bytes,0,length);
   result.Readings.AddRange(Parse(Encoding.UTF8.GetString(bytes)));
   if(result.Readings.Count==0) result.Notes.Add("G HUB 未提供可辨識的電量欄位。");
  } catch(Exception ex) {result.Notes.Add("G HUB："+ex.Message);}
  finally {if(stmt!=IntPtr.Zero) sqlite3_finalize(stmt);if(db!=IntPtr.Zero) sqlite3_close(db);}
  return result;
 }
}}
