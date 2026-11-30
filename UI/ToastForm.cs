namespace Corrector;

/// <summary>
/// Petite popup en bas à droite, toujours au-dessus, qui ne vole jamais le focus
/// (sinon le Ctrl+V partirait dans la popup au lieu de l'application cible).
/// </summary>
internal sealed class ToastForm : Form
{
    private enum State { Loading, Done, Error }

    private static readonly Color Accent = Color.FromArgb(96, 205, 255);
    private static readonly Color Green = Color.FromArgb(108, 203, 95);
    private static readonly Color Red = Color.FromArgb(255, 99, 97);

    private readonly System.Windows.Forms.Timer _anim = new() { Interval = 16 };
    private readonly System.Windows.Forms.Timer _closeTimer = new();
    private readonly Font _font = new("Segoe UI", 10f);
    private readonly float _scale;

    private State _state = State.Loading;
    private string _text = "";
    private float _angle;
    private bool _closeHover;
    private Rectangle _closeRect;

    public event Action? Cancelled;

    public ToastForm()
    {
        _scale = DeviceDpi / 96f;

        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        BackColor = Color.FromArgb(43, 43, 43);
        ClientSize = new Size((int)(320 * _scale), (int)(60 * _scale));

        _closeRect = new Rectangle(ClientSize.Width - (int)(40 * _scale), ClientSize.Height / 2 - (int)(14 * _scale),
            (int)(28 * _scale), (int)(28 * _scale));

        _anim.Tick += (_, _) => { _angle = (_angle + 6f) % 360f; Invalidate(); };
        _closeTimer.Tick += (_, _) => Dismiss();
    }

    // --- Ne jamais prendre le focus, rester au-dessus, pas dans Alt+Tab ---
    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            const int WS_EX_TOPMOST = 0x8;
            const int WS_EX_TOOLWINDOW = 0x80;
            const int WS_EX_NOACTIVATE = 0x08000000;
            cp.ExStyle |= WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        // Windows 11 : thème sombre, coins arrondis, fine bordure.
        NativeMethods.SetDwmAttribute(Handle, 20, 1);           // DWMWA_USE_IMMERSIVE_DARK_MODE
        NativeMethods.SetDwmAttribute(Handle, 33, 2);           // DWMWA_WINDOW_CORNER_PREFERENCE = ROUND
        NativeMethods.SetDwmAttribute(Handle, 34, 0x505050);    // DWMWA_BORDER_COLOR (BGR)
    }

    // --- API publique ---
    public void ShowLoading(string text)
    {
        _state = State.Loading;
        _text = text;
        _closeTimer.Stop();
        _anim.Start();
        Present();
    }

    public void ShowDone(string text) => ShowFinal(State.Done, text, 1200);

    public void ShowError(string text) => ShowFinal(State.Error, text, 3000);

    public void Dismiss()
    {
        _anim.Stop();
        _closeTimer.Stop();
        if (!IsDisposed) Close();
    }

    private void ShowFinal(State state, string text, int visibleMs)
    {
        _state = state;
        _text = text;
        _anim.Stop();
        Present();
        _closeTimer.Stop();
        _closeTimer.Interval = visibleMs;
        _closeTimer.Start();
    }

    private void Present()
    {
        if (IsDisposed) return;
        if (!Visible)
        {
            var area = Screen.FromPoint(Cursor.Position).WorkingArea;
            int margin = (int)(16 * _scale);
            Location = new Point(area.Right - Width - margin, area.Bottom - Height - margin);
            Show();
        }
        Invalidate();
    }

    // --- Rendu ---
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;

        float s = _scale;
        float cy = ClientSize.Height / 2f;
        var icon = new RectangleF(18 * s, cy - 9 * s, 18 * s, 18 * s);

        switch (_state)
        {
            case State.Loading:
                using (var track = new Pen(Color.FromArgb(70, 255, 255, 255), 2.5f * s))
                    g.DrawEllipse(track, icon);
                using (var arc = new Pen(Accent, 2.5f * s) { StartCap = System.Drawing.Drawing2D.LineCap.Round, EndCap = System.Drawing.Drawing2D.LineCap.Round })
                    g.DrawArc(arc, icon, _angle, 100);
                break;

            case State.Done:
                using (var pen = new Pen(Green, 2.5f * s) { LineJoin = System.Drawing.Drawing2D.LineJoin.Round })
                    g.DrawLines(pen, new[]
                    {
                        new PointF(icon.X + 3 * s, cy),
                        new PointF(icon.X + 8 * s, cy + 5 * s),
                        new PointF(icon.X + 16 * s, cy - 5 * s),
                    });
                break;

            case State.Error:
                using (var pen = new Pen(Red, 2.2f * s))
                {
                    g.DrawEllipse(pen, icon);
                    g.DrawLine(pen, icon.X + 9 * s, cy - 5 * s, icon.X + 9 * s, cy + 1 * s);
                }
                using (var dot = new SolidBrush(Red))
                    g.FillEllipse(dot, icon.X + 9 * s - 1.3f * s, cy + 4 * s, 2.6f * s, 2.6f * s);
                break;
        }

        int right = _state == State.Loading ? (int)(48 * s) : (int)(16 * s);
        var textRect = new Rectangle((int)(50 * s), 0, ClientSize.Width - (int)(50 * s) - right, ClientSize.Height);
        TextRenderer.DrawText(g, _text, _font, textRect, Color.White,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);

        if (_state == State.Loading)
        {
            if (_closeHover)
            {
                using var bg = new SolidBrush(Color.FromArgb(30, 255, 255, 255));
                g.FillRectangle(bg, _closeRect);
            }
            using var x = new Pen(Color.FromArgb(_closeHover ? 255 : 190, 255, 255, 255), 1.5f * s);
            float pad = 9 * s;
            g.DrawLine(x, _closeRect.Left + pad, _closeRect.Top + pad, _closeRect.Right - pad, _closeRect.Bottom - pad);
            g.DrawLine(x, _closeRect.Right - pad, _closeRect.Top + pad, _closeRect.Left + pad, _closeRect.Bottom - pad);
        }
    }

    // --- Souris : bouton ✕ ---
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        bool hover = _state == State.Loading && _closeRect.Contains(e.Location);
        if (hover != _closeHover)
        {
            _closeHover = hover;
            Cursor = hover ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_closeHover) { _closeHover = false; Invalidate(); }
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        if (_state == State.Loading && _closeRect.Contains(e.Location))
        {
            _anim.Stop();
            Cancelled?.Invoke();
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _anim.Dispose();
            _closeTimer.Dispose();
            _font.Dispose();
        }
        base.Dispose(disposing);
    }
}
