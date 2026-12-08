using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace WirelessBatteryGuard
{
    public sealed class NotificationPopup : Form
    {
        private const int ExtendedStyleNoActivate = 0x08000000;
        private const int ExtendedStyleToolWindow = 0x00000080;
        private const int ExtendedStyleLayered = 0x00080000;
        private const int ExtendedStyleTransparent = 0x00000020;
        private const byte SourceOverBlend = 0;
        private const byte SourceAlphaBlend = 1;
        private const byte FullyOpaque = 255;
        private const int LayeredWindowAlpha = 2;
        private const int MillisecondsPerSecond = 1000;
        private const int LogicalDpi = 96;
        private const int LogicalWidth = 380;
        private const int LogicalHeight = 110;
        private const int LogicalMargin = 16;
        private int popupDpi = LogicalDpi;
        private bool popupShown;
        internal string Heading;
        internal string Detail;
        int Alpha;
        public NotificationPopup(string heading, string detail, Settings settings, bool sound)
        {
            Heading = heading;
            Detail = detail;
            Alpha = settings.BackgroundAlpha;
            AutoScaleMode = AutoScaleMode.None;
            Size = ScaledSize(LogicalDpi);
            StartPosition = FormStartPosition.Manual;
            var area = Screen.PrimaryScreen.WorkingArea;
            Location = new System.Drawing.Point(area.Right - Width - 16, area.Top + 16);
            ShowInTaskbar = false;
            TopMost = true;
            FormBorderStyle = FormBorderStyle.None;
            var timer = new System.Windows.Forms.Timer
            {
                Interval = settings.PopupSeconds * MillisecondsPerSecond
            };
            timer.Tick += delegate
            {
                Close();
            };
            Shown += delegate
            {
                if (sound)
                {
                    SystemSounds.Hand.Play();
                }

                timer.Start();
            };
            FormClosed += delegate
            {
                timer.Stop();
                timer.Dispose();
            };
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Point
        {
            public int X;
            public int Y;
            public Point(int x, int y)
            {
                X = x;
                Y = y;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct NativeSize
        {
            public int Width;
            public int Height;
            public NativeSize(int w, int h)
            {
                Width = w;
                Height = h;
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        struct Blend
        {
            public byte Op;
            public byte Flags;
            public byte Alpha;
            public byte Format;
        }

        [DllImport("user32.dll")]
        static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")]
        static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")]
        static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")]
        static extern IntPtr SelectObject(IntPtr dc, IntPtr obj);
        [DllImport("gdi32.dll")]
        static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")]
        static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dest, ref Point pos, ref NativeSize size, IntPtr src, ref Point source, int key, ref Blend blend, int flags);
        internal static System.Drawing.Size ScaledSize(int dpi)
        {
            return new System.Drawing.Size(Scale(LogicalWidth, dpi), Scale(LogicalHeight, dpi));
        }

        private static int Scale(int value, int dpi)
        {
            return (int)Math.Round(value * (double)dpi / LogicalDpi, MidpointRounding.AwayFromZero);
        }

        private void ApplyDpi(int dpi, Rectangle workArea)
        {
            popupDpi = dpi;
            Size = ScaledSize(dpi);
            int margin = Scale(LogicalMargin, dpi);
            Location = new System.Drawing.Point(workArea.Right - Width - margin, workArea.Top + margin);
        }

        protected override void OnShown(EventArgs e)
        {
            ApplyDpi(DeviceDpi, Screen.FromControl(this).WorkingArea);
            RenderPopup();
            popupShown = true;
            base.OnShown(e);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            // The layered bitmap owns its scaling; prevent WinForms from scaling it twice.
            e.Cancel = true;
            base.OnDpiChanged(e);
            ApplyDpi(e.DeviceDpiNew, Screen.FromRectangle(e.SuggestedRectangle).WorkingArea);
            if (popupShown)
            {
                RenderPopup();
            }
        }

        private void RenderPopup()
        {
            using (Bitmap bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppArgb))
            {
                // Point-sized fonts scale with bitmap DPI; coordinates scale separately.
                bitmap.SetResolution(popupDpi, popupDpi);
                using (Graphics g = Graphics.FromImage(bitmap))
                {
                    g.Clear(Color.Transparent);
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    using (Brush background = new SolidBrush(Color.FromArgb(Alpha, 100, 16, 28)))
                    {
                        g.FillRectangle(background, 0, 0, Width, Height);
                    }

                    using (Brush accent = new SolidBrush(Color.FromArgb(255, 255, 95, 95)))
                    {
                        g.FillRectangle(accent, 0, 0, Scale(5, popupDpi), Height);
                    }

                    using (Font title = new Font("Microsoft JhengHei", 16, FontStyle.Bold))
                    {
                        g.DrawString(Heading, title, Brushes.White, ScaledRectangle(17, 10, 350, 32));
                    }

                    using (Font text = new Font("Microsoft JhengHei", 10))
                    {
                        g.DrawString(Detail, text, Brushes.White, ScaledRectangle(17, 47, 350, 50));
                    }
                }

                IntPtr screen = GetDC(IntPtr.Zero);
                IntPtr memory = CreateCompatibleDC(screen);
                IntPtr image = bitmap.GetHbitmap(Color.FromArgb(0));
                IntPtr old = SelectObject(memory, image);
                try
                {
                    Point pos = new Point(Left, Top);
                    Point source = new Point(0, 0);
                    NativeSize size = new NativeSize(Width, Height);
                    Blend blend = new Blend
                    {
                        Op = SourceOverBlend,
                        Flags = 0,
                        Alpha = FullyOpaque,
                        Format = SourceAlphaBlend
                    };
                    if (!UpdateLayeredWindow(Handle, screen, ref pos, ref size, memory, ref source, 0, ref blend, LayeredWindowAlpha))
                    {
                        throw new System.ComponentModel.Win32Exception();
                    }
                }
                finally
                {
                    SelectObject(memory, old);
                    DeleteObject(image);
                    DeleteDC(memory);
                    ReleaseDC(IntPtr.Zero, screen);
                }
            }

        }

        private RectangleF ScaledRectangle(int x, int y, int width, int height)
        {
            float factor = popupDpi / (float)LogicalDpi;
            return new RectangleF(x * factor, y * factor, width * factor, height * factor);
        }

        protected override bool ShowWithoutActivation
        {
            get
            {
                return true;
            }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                // Non-activating layered tool window: preserve game focus and allow clicks through.
                cp.ExStyle |= ExtendedStyleNoActivate | ExtendedStyleToolWindow | ExtendedStyleLayered | ExtendedStyleTransparent;
                return cp;
            }
        }
    }
}
