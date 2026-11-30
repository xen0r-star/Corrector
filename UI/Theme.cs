using System.Drawing.Drawing2D;
using Microsoft.Win32;

namespace Corrector;

/// <summary>Couleurs et helpers de style (thème clair/sombre de Windows, look WinUI / PowerToys).</summary>
internal static class Theme
{
    public static readonly bool IsDark = DetectDark();

    public static Color Window => IsDark ? Color.FromArgb(32, 32, 32) : Color.FromArgb(243, 243, 243);
    public static Color Card => IsDark ? Color.FromArgb(43, 43, 43) : Color.White;
    public static Color CardBorder => IsDark ? Color.FromArgb(58, 58, 58) : Color.FromArgb(229, 229, 229);
    public static Color Input => IsDark ? Color.FromArgb(55, 55, 55) : Color.White;
    public static Color Button => IsDark ? Color.FromArgb(60, 60, 60) : Color.FromArgb(251, 251, 251);
    public static Color ButtonBorder => IsDark ? Color.FromArgb(75, 75, 75) : Color.FromArgb(215, 215, 215);
    public static Color Hover => IsDark ? Color.FromArgb(47, 47, 47) : Color.FromArgb(234, 234, 234);
    public static Color Selected => IsDark ? Color.FromArgb(55, 55, 55) : Color.FromArgb(228, 228, 228);
    public static Color Text => IsDark ? Color.White : Color.FromArgb(26, 26, 26);
    public static Color TextSecondary => IsDark ? Color.FromArgb(170, 170, 170) : Color.FromArgb(96, 96, 96);
    public static Color Accent => IsDark ? Color.FromArgb(96, 205, 255) : Color.FromArgb(0, 95, 184);
    public static Color OnAccent => IsDark ? Color.Black : Color.White;

    /// <summary>Convertit une taille en pixels 96 dpi vers l'écran courant.</summary>
    public static int Px(Control control, int value) => (int)Math.Round(value * control.DeviceDpi / 96.0);

    /// <summary>Couleur au format BGR attendu par DWM.</summary>
    public static int ToBgr(Color c) => c.B << 16 | c.G << 8 | c.R;

    public static GraphicsPath RoundedRect(RectangleF r, float radius)
    {
        float d = Math.Min(radius * 2, Math.Min(r.Width, r.Height));
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    /// <summary>Applique les couleurs du thème à un contrôle standard (champ texte, liste, bouton…).</summary>
    public static void StyleInput(Control control)
    {
        switch (control)
        {
            case TextBox textBox:
                textBox.BorderStyle = BorderStyle.FixedSingle;
                textBox.BackColor = Input;
                textBox.ForeColor = Text;
                break;
            case NumericUpDown numeric:
                numeric.BorderStyle = BorderStyle.FixedSingle;
                numeric.BackColor = Input;
                numeric.ForeColor = Text;
                break;
            case ComboBox combo:
                combo.FlatStyle = FlatStyle.Flat;
                combo.BackColor = Input;
                combo.ForeColor = Text;
                break;
        }
    }

    public static void StyleButton(Button button, bool accent)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.UseVisualStyleBackColor = false;
        button.FlatAppearance.BorderColor = accent ? Accent : ButtonBorder;
        button.BackColor = accent ? Accent : Button;
        button.ForeColor = accent ? OnAccent : Text;
        button.Cursor = Cursors.Hand;
    }

    /// <summary>Barres de défilement, listes déroulantes… en sombre quand Windows est en mode sombre.</summary>
    public static void ApplyNativeTheme(Control root)
    {
        if (!IsDark) return;

        void Apply(Control c)
        {
            if (c.IsHandleCreated) NativeMethods.SetControlTheme(c.Handle, "DarkMode_Explorer");
            else c.HandleCreated += (_, _) => NativeMethods.SetControlTheme(c.Handle, "DarkMode_Explorer");
            foreach (Control child in c.Controls) Apply(child);
        }

        foreach (Control child in root.Controls) Apply(child);
    }

    private static bool DetectDark()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch
        {
            return false;
        }
    }
}
