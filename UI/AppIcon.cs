using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace Corrector;

/// <summary>Icône « Aa » dessinée à la volée (pas de fichier .ico à embarquer).</summary>
internal static class AppIcon
{
    public static Icon Create()
    {
        using var bmp = new Bitmap(32, 32);
        using (var g = Graphics.FromImage(bmp))
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            g.Clear(Color.Transparent);

            using var path = new GraphicsPath();
            const int r = 8;
            path.AddArc(0, 0, r * 2, r * 2, 180, 90);
            path.AddArc(32 - r * 2 - 1, 0, r * 2, r * 2, 270, 90);
            path.AddArc(32 - r * 2 - 1, 32 - r * 2 - 1, r * 2, r * 2, 0, 90);
            path.AddArc(0, 32 - r * 2 - 1, r * 2, r * 2, 90, 90);
            path.CloseFigure();

            using var fill = new SolidBrush(Color.FromArgb(0, 120, 212));
            g.FillPath(fill, path);

            using var font = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel);
            using var fmt = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
            g.DrawString("Aa", font, Brushes.White, new RectangleF(0, 0, 32, 32), fmt);
        }

        IntPtr hIcon = bmp.GetHicon();
        try
        {
            using var temp = Icon.FromHandle(hIcon);
            return (Icon)temp.Clone();
        }
        finally
        {
            NativeMethods.DestroyIcon(hIcon);
        }
    }
}
