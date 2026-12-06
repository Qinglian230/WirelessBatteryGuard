using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Media;
using System.Runtime.InteropServices;
using System.Windows.Forms;
namespace WirelessBatteryGuard {
    public sealed class NotificationPopup : Form {
        internal string Heading, Detail; int Alpha;        public NotificationPopup(string heading,string detail,Settings settings,bool sound) {
            Heading=heading; Detail=detail; Alpha=settings.BackgroundAlpha;
            Size=new System.Drawing.Size(380,110); StartPosition=FormStartPosition.Manual;
            var area=Screen.PrimaryScreen.WorkingArea;
            Location=new System.Drawing.Point(area.Right-Width-16,area.Top+16);
            ShowInTaskbar=false; TopMost=true; FormBorderStyle=FormBorderStyle.None;
            var timer=new System.Windows.Forms.Timer{Interval=settings.PopupSeconds*1000};
            timer.Tick+=delegate{Close();};
            Shown+=delegate{if(sound) SystemSounds.Hand.Play();timer.Start();};
            FormClosed+=delegate{timer.Stop();timer.Dispose();};
        }
        [StructLayout(LayoutKind.Sequential)] struct Point { public int X,Y; public Point(int x,int y){X=x;Y=y;} }
        [StructLayout(LayoutKind.Sequential)] struct NativeSize { public int Width,Height; public NativeSize(int w,int h){Width=w;Height=h;} }
        [StructLayout(LayoutKind.Sequential,Pack=1)] struct Blend { public byte Op,Flags,Alpha,Format; }
        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
        [DllImport("gdi32.dll")] static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] static extern bool DeleteDC(IntPtr dc);
        [DllImport("user32.dll",SetLastError=true)] static extern bool UpdateLayeredWindow(IntPtr h,IntPtr dest,ref Point pos,ref NativeSize size,IntPtr src,ref Point source,int key,ref Blend blend,int flags);
        protected override void OnShown(EventArgs e) {
            using(Bitmap bitmap=new Bitmap(Width,Height,PixelFormat.Format32bppArgb)) {
                using(Graphics g=Graphics.FromImage(bitmap)) {
                    g.Clear(Color.Transparent); g.SmoothingMode=SmoothingMode.AntiAlias; g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
                    using(Brush background=new SolidBrush(Color.FromArgb(Alpha,100,16,28))) g.FillRectangle(background,0,0,Width,Height);
                    using(Brush accent=new SolidBrush(Color.FromArgb(255,255,95,95))) g.FillRectangle(accent,0,0,5,Height);
                    using(Font title=new Font("Microsoft JhengHei",16,FontStyle.Bold)) g.DrawString(Heading,title,Brushes.White,new RectangleF(17,10,Width-30,32));
                    using(Font text=new Font("Microsoft JhengHei",10)) g.DrawString(Detail,text,Brushes.White,new RectangleF(17,47,Width-30,50));
                }
                IntPtr screen=GetDC(IntPtr.Zero), memory=CreateCompatibleDC(screen), image=bitmap.GetHbitmap(Color.FromArgb(0)), old=SelectObject(memory,image);
                try {
                    Point pos=new Point(Left,Top), source=new Point(0,0); NativeSize size=new NativeSize(Width,Height);
                    Blend blend=new Blend{Op=0,Flags=0,Alpha=255,Format=1};
                    if(!UpdateLayeredWindow(Handle,screen,ref pos,ref size,memory,ref source,0,ref blend,2)) throw new System.ComponentModel.Win32Exception();
                } finally { SelectObject(memory,old); DeleteObject(image); DeleteDC(memory); ReleaseDC(IntPtr.Zero,screen); }
            }
            base.OnShown(e);
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get { CreateParams cp=base.CreateParams; cp.ExStyle |= 0x08000000 | 0x00000080 | 0x00080000 | 0x00000020; return cp; }
        }
    }
}
