namespace Corrector;

/// <summary>Entrée du menu latéral : icône (Segoe MDL2 Assets) + texte, avec barre d'accent quand sélectionnée.</summary>
internal sealed class NavButton : Control
{
    private readonly string _glyph;
    private readonly Font _glyphFont = new("Segoe MDL2 Assets", 11f);
    private readonly Font _textFont = new("Segoe UI", 10f);
    private bool _hover;
    private bool _selected;

    public NavButton(string glyph, string text)
    {
        _glyph = glyph;
        Text = text;

        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Window;
        Cursor = Cursors.Hand;
        Height = Theme.Px(this, 40);
        Margin = Padding.Empty;
    }

    public bool Selected
    {
        get => _selected;
        set { _selected = value; Invalidate(); }
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); _hover = true; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = false; Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        int inset = Theme.Px(this, 2);
        var area = new RectangleF(inset, inset, Width - inset * 2, Height - inset * 2);

        if (_selected || _hover)
        {
            using var path = Theme.RoundedRect(area, Theme.Px(this, 4));
            using var brush = new SolidBrush(_selected ? Theme.Selected : Theme.Hover);
            g.FillPath(brush, path);
        }

        if (_selected)
        {
            float barH = Height * 0.4f;
            using var bar = Theme.RoundedRect(new RectangleF(inset, (Height - barH) / 2f, Theme.Px(this, 3), barH), Theme.Px(this, 2));
            using var barBrush = new SolidBrush(Theme.Accent);
            g.FillPath(barBrush, bar);
        }

        var iconRect = new Rectangle(Theme.Px(this, 14), 0, Theme.Px(this, 24), Height);
        TextRenderer.DrawText(g, _glyph, _glyphFont, iconRect, Theme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        var textRect = new Rectangle(Theme.Px(this, 46), 0, Width - Theme.Px(this, 54), Height);
        TextRenderer.DrawText(g, Text, _textFont, textRect, Theme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _glyphFont.Dispose();
            _textFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
