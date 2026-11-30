namespace Corrector;

/// <summary>Interrupteur façon WinUI (pilule + pastille).</summary>
internal sealed class ToggleSwitch : Control
{
    private bool _checked;

    public event EventHandler? CheckedChanged;

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Size = new Size(Theme.Px(this, 44), Theme.Px(this, 22));
        BackColor = Theme.Card;
        Cursor = Cursors.Hand;
    }

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        Checked = !Checked;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Space) Checked = !Checked;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(BackColor);
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        var track = new RectangleF(1, 1, Width - 2, Height - 2);
        using var path = Theme.RoundedRect(track, track.Height / 2f);

        var outline = Theme.IsDark ? Color.FromArgb(160, 160, 160) : Color.FromArgb(100, 100, 100);

        if (_checked)
        {
            using var fill = new SolidBrush(Theme.Accent);
            g.FillPath(fill, path);
        }
        else
        {
            using var pen = new Pen(outline, 1.2f);
            g.DrawPath(pen, path);
        }

        float d = _checked ? Height * 0.5f : Height * 0.42f;
        float margin = (Height - d) / 2f;
        float x = _checked ? Width - margin - d : margin;
        var knob = new RectangleF(x, margin, d, d);

        using var knobBrush = new SolidBrush(_checked ? Theme.OnAccent : outline);
        g.FillEllipse(knobBrush, knob);
    }
}
