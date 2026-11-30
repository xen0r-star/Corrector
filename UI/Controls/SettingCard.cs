namespace Corrector;

/// <summary>
/// Carte de réglage façon PowerToys : titre + description à gauche, contrôle à droite,
/// et éventuellement un « corps » plus grand en dessous (ex. zone de texte).
/// </summary>
internal sealed class SettingCard : Panel
{
    private readonly Font _titleFont = new("Segoe UI", 10f);
    private readonly Font _descFont = new("Segoe UI", 9f);
    private readonly int _headerHeight;

    private string _title;
    private string _description;
    private Control? _right;
    private Control? _body;
    private int _bodyHeight;

    public SettingCard(string title, string description = "", Control? right = null)
    {
        _title = title;
        _description = description;

        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Window;

        _headerHeight = Theme.Px(this, 68);
        Height = _headerHeight;

        if (right != null)
        {
            _right = right;
            Controls.Add(right);
        }
    }

    public string Title
    {
        get => _title;
        set { _title = value; Invalidate(); }
    }

    public string Description
    {
        get => _description;
        set { _description = value; Invalidate(); }
    }

    /// <summary>Ajoute un contrôle sous l'en-tête (largeur = celle de la carte).</summary>
    public SettingCard WithBody(Control body, int heightAt96Dpi)
    {
        _body = body;
        _bodyHeight = Theme.Px(this, heightAt96Dpi);
        Controls.Add(body);
        Height = _headerHeight + _bodyHeight + Theme.Px(this, 16);
        return this;
    }

    protected override void OnLayout(LayoutEventArgs e)
    {
        base.OnLayout(e);
        int pad = Theme.Px(this, 16);

        if (_right != null)
        {
            _right.Left = Width - pad - _right.Width;
            _right.Top = (_headerHeight - _right.Height) / 2;
        }

        _body?.SetBounds(pad, _headerHeight, Math.Max(0, Width - pad * 2), _bodyHeight);
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        // Donne le focus à la page pour que la molette la fasse défiler.
        if (Parent is CardPage page && !page.ContainsFocus) page.Focus();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        var rect = new RectangleF(0.5f, 0.5f, Width - 1, Height - 1);
        using (var path = Theme.RoundedRect(rect, Theme.Px(this, 4)))
        using (var fill = new SolidBrush(Theme.Card))
        using (var border = new Pen(Theme.CardBorder))
        {
            g.FillPath(fill, path);
            g.DrawPath(border, path);
        }

        int pad = Theme.Px(this, 16);
        int rightWidth = _right?.Width ?? 0;
        int textWidth = Math.Max(10, Width - pad * 3 - rightWidth);

        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.NoPadding;
        var titleSize = TextRenderer.MeasureText(g, _title.Length == 0 ? " " : _title, _titleFont,
            new Size(textWidth, 0), flags | TextFormatFlags.SingleLine);

        if (string.IsNullOrEmpty(_description))
        {
            var rectTitle = new Rectangle(pad, 0, textWidth, _headerHeight);
            TextRenderer.DrawText(g, _title, _titleFont, rectTitle, Theme.Text,
                flags | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
            return;
        }

        int maxDescHeight = Theme.Px(this, 34);
        var descSize = TextRenderer.MeasureText(g, _description, _descFont,
            new Size(textWidth, 0), flags | TextFormatFlags.WordBreak);
        int descHeight = Math.Min(descSize.Height, maxDescHeight);

        int gap = Theme.Px(this, 2);
        int y = Math.Max(Theme.Px(this, 6), (_headerHeight - titleSize.Height - gap - descHeight) / 2);

        TextRenderer.DrawText(g, _title, _titleFont, new Rectangle(pad, y, textWidth, titleSize.Height), Theme.Text,
            flags | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine);
        TextRenderer.DrawText(g, _description, _descFont,
            new Rectangle(pad, y + titleSize.Height + gap, textWidth, descHeight), Theme.TextSecondary,
            flags | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _titleFont.Dispose();
            _descFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
