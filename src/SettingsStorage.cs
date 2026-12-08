using System;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;

namespace WirelessBatteryGuard
{
    internal static class SettingsStorage
    {
        private const int WriteBufferBytes = 4096;

        internal static Settings Load(string filePath)
        {
            if (!File.Exists(filePath))
            {
                return new Settings();
            }

            var settings = new JavaScriptSerializer().Deserialize<Settings>(File.ReadAllText(filePath));
            if (settings == null)
            {
                throw new ArgumentException("設定檔無效。");
            }

            settings.Validate();
            return settings;
        }

        internal static bool TryLoad(string filePath, Func<Exception, bool> confirmBackup, out Settings settings)
        {
            settings = null;
            try
            {
                settings = Load(filePath);
                return true;
            }
            catch (Exception ex)
            {
                if (!confirmBackup(ex))
                {
                    return false;
                }

                // Move, never overwrite. Defaults are used only if the approved backup succeeds.
                string backupPath = filePath + ".bad-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")
                    + "-" + Guid.NewGuid().ToString("N");
                File.Move(filePath, backupPath);
                settings = new Settings();
                return true;
            }
        }

        internal static void Save(string filePath, Settings settings)
        {
            settings.Validate();
            string json = new JavaScriptSerializer().Serialize(settings);
            string destination = Path.GetFullPath(filePath);
            string directory = Path.GetDirectoryName(destination);
            Directory.CreateDirectory(directory);

            // Keeping both files in the same directory allows an atomic rename/replace.
            string temporary = destination + ".tmp-" + Guid.NewGuid().ToString("N");
            try
            {
                byte[] bytes = new UTF8Encoding(false).GetBytes(json);
                using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write,
                    FileShare.None, WriteBufferBytes, FileOptions.WriteThrough))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }

                if (File.Exists(destination))
                {
                    File.Replace(temporary, destination, null);
                }
                else
                {
                    File.Move(temporary, destination);
                }
            }
            finally
            {
                // A failed replacement must leave the existing settings untouched.
                // Cleanup failure must not mask the actual persistence error.
                try
                {
                    if (File.Exists(temporary))
                    {
                        File.Delete(temporary);
                    }
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }
}
