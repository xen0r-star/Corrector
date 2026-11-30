namespace Corrector;

/// <summary>Fine barre de progression. Value entre 0 et 1, ou -1 pour une animation « indéterminée ».</summary>
internal sealed class ProgressStrip : Control
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 16 };
    private double _value = -1;
    private float _position;

    public ProgressStrip()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Card;
        Height = Theme.Px(this, 4);

        _timer.Tick += (_, _) =>
        {
            _position = (_position + 0.012f) % 1.3f;
            Invalidate();
        };
        _timer.Start();
    }

    public double Value
    {
        get => _value;
        set
        {
            _value = value;
            if (value < 0) _timer.Start(); else _timer.Stop();
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        var track = new RectangleF(0, 0, Width, Height);
        using (var trackPath = Theme.RoundedRect(track, Height / 2f))
        using (var trackBrush = new SolidBrush(Theme.IsDark ? Color.FromArgb(80, 80, 80) : Color.FromArgb(215, 215, 215)))
            g.FillPath(trackBrush, trackPath);

        float fillX, fillW;
        if (_value >= 0)
        {
            fillX = 0;
            fillW = (float)(Width * Math.Clamp(_value, 0, 1));
        }
        else
        {
            fillW = Width * 0.3f;
            fillX = (_position - 0.3f) * Width;
        }

        // On découpe la partie visible de la barre.
        float left = Math.Max(0, fillX);
        float right = Math.Min(Width, fillX + fillW);
        if (right - left < 1) return;

        using var path = Theme.RoundedRect(new RectangleF(left, 0, right - left, Height), Height / 2f);
        using var brush = new SolidBrush(Theme.Accent);
        g.FillPath(brush, path);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
