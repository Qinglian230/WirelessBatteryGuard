using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace WirelessBatteryGuard
{
    internal sealed class SimulationForm : Form
    {
        readonly SimulationSession session;
        readonly Action<List<AlertDecision>> notify;
        readonly NumericUpDown percent;
        readonly CheckBox charging;
        readonly CheckBox stale;
        readonly CheckBox multiple;
        readonly CheckBox sound;
        readonly TextBox result;
        readonly Label threshold;
        readonly Button repeat;
        readonly Settings settings;
        public SimulationForm(Settings settings, Action<List<AlertDecision>> notify)
        {
            this.settings = settings;
            this.notify = notify;
            testThreshold = settings.ThresholdPercent;
            session = new SimulationSession(settings, DateTimeOffset.UtcNow);
            Text = "WirelessBatteryGuard · 模擬低電量測試";
            ClientSize = new Size(550, 455);
            MinimumSize = new Size(540, 480);
            StartPosition = FormStartPosition.CenterScreen;
            Font = new Font("Microsoft JhengHei", 10);
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(14),
                ColumnCount = 1,
                RowCount = 8
            };
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 32));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.Controls.Add(new Label { Text = "使用模擬電量測試提醒，不必耗電或連接裝置。\n測試結果不是實際電量，不會改變真實裝置的提醒。", Dock = DockStyle.Fill, AutoSize = false });
            threshold = new Label
            {
                Text = "本次測試門檻：" + settings.ThresholdPercent + "%（開啟時的設定）",
                Dock = DockStyle.Fill
            };
            layout.Controls.Add(threshold);
            var input = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill
            };
            input.Controls.Add(new Label { Text = "模擬電量", AutoSize = true, Padding = new Padding(0, 5, 0, 0) });
            percent = new NumericUpDown
            {
                Minimum = 0,
                Maximum = 100,
                Value = settings.ThresholdPercent,
                Width = 80
            };
            input.Controls.Add(percent);
            input.Controls.Add(new Label { Text = "%", AutoSize = true, Padding = new Padding(0, 5, 0, 0) });
            layout.Controls.Add(input);
            var options = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill
            };
            charging = new CheckBox
            {
                Text = "模擬充電中",
                AutoSize = true
            };
            stale = new CheckBox
            {
                Text = "模擬資料過期",
                AutoSize = true
            };
            multiple = new CheckBox
            {
                Text = "同時測試滑鼠＋鍵盤",
                AutoSize = true
            };
            options.Controls.AddRange(new Control[] { charging, stale, multiple });
            layout.Controls.Add(options);
            sound = new CheckBox
            {
                Text = settings.SoundEnabled ? "播放測試提示音（首次一聲）" : "播放提示音（全域音效已關閉）",
                Checked = settings.SoundEnabled,
                Enabled = settings.SoundEnabled,
                AutoSize = true
            };
            layout.Controls.Add(sound);
            var buttons = new FlowLayoutPanel
            {
                Dock = DockStyle.Fill
            };
            var send = new Button
            {
                Text = "送出模擬電量",
                AutoSize = true
            };
            repeat = new Button
            {
                Text = "跳到下次提醒",
                AutoSize = true,
                Enabled = false
            };
            var reset = new Button
            {
                Text = "重新開始測試",
                AutoSize = true
            };
            buttons.Controls.AddRange(new Control[] { send, repeat, reset });
            layout.Controls.Add(buttons);
            layout.Controls.Add(new Label { Text = "「跳到下次提醒」只快轉測試時間，不必真的等幾分鐘。", Dock = DockStyle.Fill });
            result = new TextBox
            {
                Multiline = true,
                ReadOnly = true,
                Dock = DockStyle.Fill,
                ScrollBars = ScrollBars.Vertical,
                Text = "尚未送出測試。按「送出模擬電量」開始。"
            };
            layout.Controls.Add(result);
            send.Click += delegate
            {
                Run(false);
            };
            repeat.Click += delegate
            {
                Run(true);
            };
            reset.Click += delegate
            {
                session.Reset();
                repeat.Enabled = false;
                result.Text = "測試已重設。下次低電量可再次測試首次提示音。";
            };
            Controls.Add(layout);
        }

        void Run(bool advance)
        {
            if (advance)
            {
                session.AdvanceToReminder();
            }

            session.Muted = !sound.Checked || !settings.SoundEnabled;
            var decisions = session.Run((double)percent.Value, charging.Checked, stale.Checked, multiple.Checked);
            repeat.Enabled = true;
            if (decisions.Count > 0)
            {
                notify(decisions);
                result.Text = "【模擬結果】觸發 " + decisions.Count + " 個低電量提醒。\r\n" + (decisions.Any(d => d.PlaySound) ? "播放一聲提示音。" : "本次無聲。") + "\r\n" + string.Join("\r\n", decisions.Select(d => d.Reading.Name + "：" + d.Reading.Percent.Value.ToString("0") + "%")) + "\r\n可按「跳到下次提醒」測試後續無聲提醒。";
            }
            else
            {
                string reason = stale.Checked ? "資料已過期" : charging.Checked ? "裝置充電中" : percent.Value > testThreshold ? "電量高於門檻" : "尚未到下次提醒時間";
                result.Text = "【模擬結果】未觸發通知：" + reason + "。\r\n真實監測仍使用原本的設定及電量。";
            }
        }

        int testThreshold;
    }
}
