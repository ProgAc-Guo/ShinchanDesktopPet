using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

internal sealed class LayeredSurface : IDisposable
{
    private nint dc, dib, previous;
    private Bitmap? bitmap;
    private int width, height;

    public void Draw(nint window, Rectangle bounds, Action<Graphics> paint)
    {
        if (bitmap is null || width != bounds.Width || height != bounds.Height)
            Create(bounds.Size);
        using (var graphics = Graphics.FromImage(bitmap!))
        {
            graphics.Clear(Color.Transparent);
            graphics.CompositingMode = CompositingMode.SourceOver;
            graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
            graphics.SmoothingMode = SmoothingMode.AntiAlias;
            graphics.PixelOffsetMode = PixelOffsetMode.HighQuality;
            paint(graphics);
            graphics.Flush();
        }
        var point = new NativePoint(bounds.X, bounds.Y);
        var origin = new NativePoint(0, 0);
        var size = new NativePoint(width, height);
        var blend = new BlendFunction(0, 0, 255, 1);
        if (!UpdateLayeredWindow(window, 0, ref point, ref size, dc, ref origin, 0, ref blend, 2))
            throw new System.ComponentModel.Win32Exception(Marshal.GetLastPInvokeError());
    }

    private void Create(Size size)
    {
        Dispose();
        width = size.Width;
        height = size.Height;
        dc = CreateCompatibleDC(0);
        var info = new BitmapHeader { Size = 40, Width = width, Height = -height, Planes = 1, Bits = 32 };
        dib = CreateDIBSection(dc, ref info, 0, out var bits, 0, 0);
        if (bits == 0) throw new InvalidOperationException("透明画布启动失败。");
        previous = SelectObject(dc, dib);
        bitmap = new Bitmap(width, height, width * 4, PixelFormat.Format32bppPArgb, bits);
    }

    public void Dispose()
    {
        bitmap?.Dispose();
        bitmap = null;
        if (previous != 0) SelectObject(dc, previous);
        if (dib != 0) DeleteObject(dib);
        if (dc != 0) DeleteDC(dc);
        previous = dib = dc = 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct NativePoint(int X, int Y);

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private readonly record struct BlendFunction(byte Operation, byte Flags, byte Alpha, byte Format);

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, Bits;
        public uint Compression, SizeImage;
        public int XPixels, YPixels;
        public uint ColorsUsed, ColorsImportant;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UpdateLayeredWindow(nint window, nint destination, ref NativePoint point,
        ref NativePoint size, nint source, ref NativePoint origin, uint colorKey, ref BlendFunction blend, uint flags);

    [DllImport("gdi32.dll")] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32.dll")] private static extern nint CreateDIBSection(nint dc, ref BitmapHeader info,
        uint usage, out nint bits, nint section, uint offset);
    [DllImport("gdi32.dll")] private static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(nint obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(nint dc);
}
