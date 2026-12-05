using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace WindowsRepairTool;

/// <summary>
/// Faithful client capture via on-screen BitBlt when the window fits the desktop; otherwise
/// PrintWindow (still no compositing). CI runners are often shorter than a 760px client viewport.
/// </summary>
public static class ClientScreenshotCapture
{
    const int ScreenshotOnScreenX = 64;
    const int ScreenshotOnScreenY = 64;
    const int SrcCopy = 0x00CC0020;
    const uint PwClientOnly = 0x00000001;
    const uint PwRenderFullContent = 0x00000002;

    [DllImport("user32.dll")]
    static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("user32.dll")]
    static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

    [DllImport("gdi32.dll")]
    static extern bool BitBlt(IntPtr hdcDest, int x, int y, int width, int height, IntPtr hdcSrc, int xSrc, int ySrc, int rop);

    static bool WindowFitsWorkingArea(Form form, Rectangle wa)
    {
        var b = form.Bounds;
        return b.Left >= wa.Left && b.Top >= wa.Top && b.Right <= wa.Right && b.Bottom <= wa.Bottom;
    }

    public static Bitmap CaptureClient(MainForm form)
    {
        var savedLocation = form.Location;
        var savedState = form.WindowState;
        bool savedTopMost = form.TopMost;
        try
        {
            form.StartPosition = FormStartPosition.Manual;
            form.WindowState = FormWindowState.Normal;
            form.PrepareForClientScreenshotForTest();
            form.PerformLayout();
            var wa = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(ScreenshotOnScreenX, ScreenshotOnScreenY, 1920, 1080);
            int winW = form.Width;
            int winH = form.Height;
            int x = wa.Left + Math.Max(0, (wa.Width - winW) / 2);
            int y = wa.Top + Math.Max(0, (wa.Height - winH) / 2);
            if (x + winW > wa.Right) x = wa.Right - winW;
            if (y + winH > wa.Bottom) y = wa.Bottom - winH;
            x = Math.Max(wa.Left, x);
            y = Math.Max(wa.Top, y);
            form.Location = new Point(x, y);
            form.TopMost = true;
            form.Activate();
            form.BringToFront();
            form.Refresh();
            for (int i = 0; i < 6; i++)
            {
                Application.DoEvents();
                Thread.Sleep(30);
            }

            int w = Math.Max(1, form.ClientSize.Width);
            int h = Math.Max(1, form.ClientSize.Height);
            bool usePrintWindow = !WindowFitsWorkingArea(form, wa);
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(bmp);
            IntPtr hdcDest = g.GetHdc();
            try
            {
                bool ok;
                if (usePrintWindow)
                {
                    ok = PrintWindow(form.Handle, hdcDest, PwClientOnly | PwRenderFullContent);
                }
                else
                {
                    IntPtr hdcSrc = GetDC(form.Handle);
                    try
                    {
                        ok = BitBlt(hdcDest, 0, 0, w, h, hdcSrc, 0, 0, SrcCopy);
                    }
                    finally
                    {
                        ReleaseDC(form.Handle, hdcSrc);
                    }
                }

                if (!ok)
                    throw new InvalidOperationException(usePrintWindow
                        ? "PrintWindow client capture failed"
                        : "BitBlt client capture failed");
            }
            finally
            {
                g.ReleaseHdc(hdcDest);
            }

            form.TopMost = false;
            return bmp;
        }
        finally
        {
            form.TopMost = savedTopMost;
            form.WindowState = savedState;
            form.Location = savedLocation;
        }
    }

    public static void SaveClientPng(MainForm form, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path)) ?? ".");
        using var bmp = CaptureClient(form);
        bmp.Save(path, ImageFormat.Png);
    }
}
