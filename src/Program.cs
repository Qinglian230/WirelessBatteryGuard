using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Windows.Gaming.Input;
using Microsoft.Win32;

namespace WirelessBatteryGuard
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            // Keep this subscription: it initializes WinRT discovery so Gamepad.Gamepads is populated.
            // Removing the apparently empty handler can leave connected controllers undiscovered.
            Gamepad.GamepadAdded += delegate (object sender, Gamepad pad)
            {
            };
            Settings settings;
            try
            {
                if (!SettingsStorage.TryLoad(Settings.FilePath, ConfirmSettingsBackup, out settings))
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("設定檔無法載入：" + ex.Message + "\n請修正 " + Settings.FilePath, "WirelessBatteryGuard");
                return;
            }

            if (args.Contains("--preview"))
            {
                Application.Run(new NotificationPopup("測試：裝置低電量", "半透明提示 · 不搶焦點、不攔截點擊\n這是測試，不是實際電量。", settings, false));
                return;
            }

            if (args.Contains("--test-alert"))
            {
                NotificationPopup testPopup = null;
                using (var form = new SimulationForm(settings, delegate (List<AlertDecision> decisions)
                {
                    if (testPopup != null)
                    {
                        testPopup.Close();
                    }

                    testPopup = CreateTestPopup(decisions, settings);
                    testPopup.FormClosed += delegate
                    {
                        testPopup = null;
                    };
                    testPopup.Show();
                }))
                {
                    Application.Run(form);
                }

                if (testPopup != null)
                {
                    testPopup.Close();
                }

                return;
            }

            bool probe = args.Contains("--probe");
            bool owned = true;
            using (var mutex = new Mutex(true, "Local\\WirelessBatteryGuard", out owned))
            {
                if (!probe && !owned)
                {
                    return;
                }

                using (var context = new MonitorContext(settings, probe, args))
                {
                    Application.Run(context);
                }
            }
        }

        private static bool ConfirmSettingsBackup(Exception error)
        {
            string message = "設定檔無法載入：" + error.Message
                + "\n\n是否備份損毀的檔案（改名為 settings.json.bad-時間戳），並使用預設值啟動？"
                + "\n原檔只會在同意後備份，不會直接覆寫。";
            return MessageBox.Show(message, "WirelessBatteryGuard", MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes;
        }

        internal static NotificationPopup CreateTestPopup(List<AlertDecision> decisions, Settings settings)
        {
            string detail = string.Join(" / ", decisions.Select(d => d.Reading.Name + " " + d.Reading.Percent.Value.ToString("0") + "%")) + "\n模擬資料，不是實際電量。";
            return new NotificationPopup("【測試】低電量提醒", detail, settings, settings.SoundEnabled && decisions.Any(d => d.PlaySound));
        }
    }

    internal sealed class MonitorContext : ApplicationContext
    {
        private const int InitialScanDelayMilliseconds = 2000;
        private const int MillisecondsPerSecond = 1000;
        private const int MaximumPopupDeviceDetails = 2;
        readonly NotifyIcon tray;
        readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
        readonly AlertPolicy policy = new AlertPolicy();
        readonly Settings settings;
        readonly bool probe;
        readonly string[] args;
        bool busy;
        bool exiting;
        List<BatteryReading> readings = new List<BatteryReading>();
        List<string> notes = new List<string>();
        NotificationPopup popup;
        SimulationForm simulation;
        NotificationPopup simulationPopup;
        public MonitorContext(Settings settings, bool probe, string[] args)
        {
            this.settings = settings;
            this.probe = probe;
            this.args = args;
            if (!probe)
            {
                tray = new NotifyIcon
                {
                    Text = "WirelessBatteryGuard · 電量提醒",
                    Icon = System.Drawing.SystemIcons.Information,
                    Visible = true
                };
                var menu = new ContextMenuStrip();
                menu.Items.Add("查看裝置電量", null, delegate
                {
                    ShowStatus();
                });
                menu.Items.Add("立即重新讀取", null, async delegate
                {
                    await Poll();
                });
                menu.Items.Add("設定", null, delegate
                {
                    using (var dialog = new SettingsForm(settings))
                    {
                        dialog.ShowDialog();
                    }

                    timer.Interval = settings.PollSeconds * MillisecondsPerSecond;
                });
                menu.Items.Add("無聲預覽通知", null, delegate
                {
                    ShowPopup("測試：裝置低電量", "這是測試，不是實際電量。\n半透明提示 · 不搶焦點、不攔截點擊", false);
                });
                menu.Items.Add("模擬低電量測試…", null, delegate
                {
                    ShowSimulation();
                });
                menu.Items.Add("結束", null, delegate
                {
                    ExitThread();
                });
                tray.ContextMenuStrip = menu;
                tray.DoubleClick += delegate
                {
                    ShowStatus();
                };
            }

            timer.Interval = InitialScanDelayMilliseconds;
            timer.Tick += async delegate
            {
                timer.Interval = settings.PollSeconds * MillisecondsPerSecond;
                await Poll();
            };
            timer.Start();
        }

        async Task Poll()
        {
            if (busy || exiting)
            {
                return;
            }

            busy = true;
            try
            {
                var providers = CreateProviders();
                var results = await Task.Run(() => ReadProviders(providers));
                if (exiting)
                {
                    return;
                }

                UpdateReadings(results);
                string report = WriteStatusReport();
                if (probe)
                {
                    WriteProbeReport(report);
                    ExitThread();
                    return;
                }

                EvaluateAndShowAlerts();
            }
            catch (Exception ex)
            {
                notes = new List<string>
                {
                    "讀取失敗：" + ex.Message
                };
                if (probe)
                {
                    WriteProbeReport("ERROR: " + ex.Message);
                    ExitThread();
                }
            }
            finally
            {
                busy = false;
            }
        }

        private List<IBatteryProvider> CreateProviders()
        {
            var providers = new List<IBatteryProvider>();
            if (settings.DirectHidEnabled)
            {
                providers.Add(new LogitechHidProvider());
            }

            providers.Add(new GHubProvider());
            if (settings.XboxEnabled)
            {
                providers.Add(new XboxProvider());
            }

            return providers;
        }

        private static List<ProviderResult> ReadProviders(IEnumerable<IBatteryProvider> providers)
        {
            // Keep providers sequential and off the UI thread; one failure does not skip the rest.
            return providers.Select(provider =>
            {
                try
                {
                    return provider.Read();
                }
                catch (Exception ex)
                {
                    var failure = new ProviderResult();
                    failure.Notes.Add(provider.Name + ": " + ex.Message);
                    return failure;
                }
            }).ToList();
        }

        private void UpdateReadings(IEnumerable<ProviderResult> results)
        {
            readings = ReadingMerger.Merge(results.SelectMany(result => result.Readings));
            notes = results.SelectMany(result => result.Notes).ToList();
        }

        private string WriteStatusReport()
        {
            Directory.CreateDirectory(Settings.DataDirectory);
            string report = BuildReport();
            File.WriteAllText(Path.Combine(Settings.DataDirectory, "status.txt"), report);
            return report;
        }

        private void WriteProbeReport(string report)
        {
            string path = ProbeOutputPath(args);
            if (path != null)
            {
                File.WriteAllText(path, report);
            }
        }

        internal static string ProbeOutputPath(string[] arguments)
        {
            int output = Array.IndexOf(arguments, "--output");
            return output >= 0 && output + 1 < arguments.Length
                ? Path.GetFullPath(arguments[output + 1])
                : null;
        }

        private void EvaluateAndShowAlerts()
        {
            var decisions = policy.Evaluate(readings, settings, DateTimeOffset.UtcNow);
            if (decisions.Count == 0)
            {
                return;
            }

            string title = decisions.Count == 1 ? decisions[0].Reading.Name + " 電量過低" : decisions.Count + " 個裝置電量過低";
            string detail = string.Join("\n", decisions.Take(MaximumPopupDeviceDetails).Select(decision => decision.Reading.Name + " · " + decision.Reading.Percent.Value.ToString("0.#") + "%"));
            if (decisions.Count > MaximumPopupDeviceDetails)
            {
                detail += "（另 " + (decisions.Count - MaximumPopupDeviceDetails) + " 個）";
            }

            ShowPopup(title, detail, decisions.Any(decision => decision.PlaySound));
        }

        string BuildReport()
        {
            var now = DateTimeOffset.UtcNow;
            return "WirelessBatteryGuard " + System.Reflection.Assembly.GetExecutingAssembly().GetName().Version.ToString(3) + " · " + DateTimeOffset.Now.ToString("yyyy-MM-dd HH:mm:ss zzz") + Environment.NewLine + string.Join(Environment.NewLine, readings.Select(r => r.ToString() + " · " + r.ObservedUtc.ToLocalTime().ToString("HH:mm") + (r.IsFresh(now, settings.FreshnessMinutes) ? "" : " · 過期／無效，暫不通知"))) + Environment.NewLine + string.Join(Environment.NewLine, notes);
        }

        void ShowPopup(string heading, string detail, bool sound)
        {
            if (popup != null)
            {
                popup.Close();
            }

            popup = new NotificationPopup(heading, detail, settings, sound);
            popup.FormClosed += delegate
            {
                popup = null;
            };
            popup.Show();
        }

        void ShowStatus()
        {
            var form = CreateStatusForm();
            form.Show();
        }

        internal Form CreateStatusForm()
        {
            var form = new Form
            {
                Text = "WirelessBatteryGuard · 裝置電量",
                Width = 820,
                Height = 420,
                StartPosition = FormStartPosition.CenterScreen
            };
            var statusFont = new System.Drawing.Font("Microsoft JhengHei", 11);
            var text = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                Dock = DockStyle.Fill,
                ScrollBars = ScrollBars.Both,
                Text = BuildReport(),
                Font = statusFont
            };
            form.Controls.Add(text);
            // Closing a modeless WinForms form disposes it; also cover explicit Dispose().
            form.Disposed += delegate
            {
                statusFont.Dispose();
            };
            return form;
        }

        void ShowSimulation()
        {
            if (simulation != null)
            {
                simulation.Activate();
                return;
            }

            simulation = new SimulationForm(settings, delegate (List<AlertDecision> decisions)
            {
                if (simulationPopup != null)
                {
                    simulationPopup.Close();
                }

                simulationPopup = Program.CreateTestPopup(decisions, settings);
                simulationPopup.FormClosed += delegate
                {
                    simulationPopup = null;
                };
                simulationPopup.Show();
            });
            simulation.FormClosed += delegate
            {
                simulation = null;
                if (simulationPopup != null)
                {
                    simulationPopup.Close();
                }
            };
            simulation.Show();
        }

        protected override void ExitThreadCore()
        {
            exiting = true;
            timer.Stop();
            if (simulation != null)
            {
                simulation.Close();
            }

            if (popup != null)
            {
                popup.Close();
            }

            if (tray != null)
            {
                tray.Visible = false;
                tray.Dispose();
            }

            base.ExitThreadCore();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                timer.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    internal sealed class SettingsForm : Form
    {
        const string RunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        public SettingsForm(Settings settings)
        {
            Text = "WirelessBatteryGuard 設定";
            Width = 440;
            Height = 420;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                ColumnCount = 2,
                Padding = new Padding(16)
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 60));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 40));
            var threshold = Number(layout, "提醒電量（%）", settings.ThresholdPercent, 1, 99);
            var duration = Number(layout, "提示顯示秒數", settings.PopupSeconds, 2, 60);
            var alpha = Number(layout, "背景不透明度（40–255）", settings.BackgroundAlpha, 40, 255);
            var repeat = Number(layout, "無聲重複提醒（分鐘）", settings.ReminderMinutes, 1, 1440);
            var sound = Check(layout, "首次提醒播放一聲", settings.SoundEnabled);
            var direct = Check(layout, "直接讀取 Logitech HID++", settings.DirectHidEnabled);
            var xbox = Check(layout, "讀取 Xbox／Windows 搖桿", settings.XboxEnabled);
            bool startup;
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                startup = key != null && key.GetValue("WirelessBatteryGuard") != null;
            }

            var start = Check(layout, "登入 Windows 後自動啟動", startup);
            var save = new Button
            {
                Text = "儲存",
                AutoSize = true
            };
            layout.Controls.Add(save);
            save.Click += delegate
            {
                SaveSettings(settings, threshold, duration, alpha, repeat, sound, direct, xbox, start);
            };
            Controls.Add(layout);
        }

        private void SaveSettings(Settings settings, NumericUpDown threshold, NumericUpDown duration, NumericUpDown alpha, NumericUpDown repeat, CheckBox sound, CheckBox direct, CheckBox xbox, CheckBox start)
        {
            try
            {
                var candidate = settings.Copy();
                ApplyControlValues(candidate, threshold, duration, alpha, repeat, sound, direct, xbox);
                settings.SaveAndApply(candidate, value => value.Save());
                // Keep the startup registry update in its original position after persistence.
                SaveStartupSetting(start.Checked);
                Close();
            }
            catch (Exception ex)
            {
                MessageBox.Show("無法儲存：" + ex.Message);
            }
        }

        private static void ApplyControlValues(Settings settings, NumericUpDown threshold, NumericUpDown duration, NumericUpDown alpha, NumericUpDown repeat, CheckBox sound, CheckBox direct, CheckBox xbox)
        {
            settings.ThresholdPercent = (int)threshold.Value;
            settings.PopupSeconds = (int)duration.Value;
            settings.BackgroundAlpha = (int)alpha.Value;
            settings.ReminderMinutes = (int)repeat.Value;
            settings.SoundEnabled = sound.Checked;
            settings.DirectHidEnabled = direct.Checked;
            settings.XboxEnabled = xbox.Checked;
        }

        private static void SaveStartupSetting(bool enabled)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled)
                {
                    key.SetValue("WirelessBatteryGuard", "\"" + Application.ExecutablePath + "\"");
                }
                else
                {
                    key.DeleteValue("WirelessBatteryGuard", false);
                }
            }
        }

        static NumericUpDown Number(TableLayoutPanel layout, string title, int value, int min, int max)
        {
            layout.Controls.Add(new Label { Text = title, AutoSize = true, Padding = new Padding(0, 5, 0, 0) });
            var input = new NumericUpDown
            {
                Minimum = min,
                Maximum = max,
                Value = value,
                Width = 100
            };
            layout.Controls.Add(input);
            return input;
        }

        static CheckBox Check(TableLayoutPanel layout, string title, bool value)
        {
            var checkbox = new CheckBox
            {
                Text = title,
                Checked = value,
                AutoSize = true
            };
            layout.Controls.Add(checkbox);
            layout.SetColumnSpan(checkbox, 2);
            return checkbox;
        }
    }
}
