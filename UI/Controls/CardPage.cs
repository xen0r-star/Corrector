namespace Corrector;

/// <summary>Page défilante qui empile des SettingCard sur toute la largeur.</summary>
internal sealed class CardPage : Panel
{
    private readonly List<SettingCard> _cards = new();

    public CardPage()
    {
        AutoScroll = true;
        BackColor = Theme.Window;
        SetStyle(ControlStyles.Selectable, true);
        TabStop = false;
        AutoScrollMargin = new Size(0, Theme.Px(this, 24));
    }

    public void AddCard(SettingCard card)
    {
        _cards.Add(card);
        Controls.Add(card);
        Relayout();
    }

    /// <summary>À rappeler quand une carte apparaît, disparaît ou change de hauteur.</summary>
    public void Relayout()
    {
        if (ClientSize.Width <= 0) return;

        int margin = Theme.Px(this, 28);
        int gap = Theme.Px(this, 6);
        int width = Math.Max(Theme.Px(this, 200), ClientSize.Width - margin * 2);

        // AutoScrollPosition est négatif quand la page est défilée : on part de l'origine « virtuelle ».
        int y = Theme.Px(this, 4) + AutoScrollPosition.Y;

        SuspendLayout();
        foreach (var card in _cards)
        {
            if (!card.Visible) continue;
            card.SetBounds(margin + AutoScrollPosition.X, y, width, card.Height);
            y += card.Height + gap;
        }
        ResumeLayout(false);
    }

    protected override void OnVisibleChanged(EventArgs e)
    {
        base.OnVisibleChanged(e);
        if (Visible) Relayout();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        Relayout();
    }

    protected override void OnResize(EventArgs eventargs)
    {
        base.OnResize(eventargs);
        Relayout();
    }
}