namespace Corrector;

/// <summary>Ce que la fenêtre de paramètres attend de l'application (évite de la coupler à TrayApp).</summary>
internal interface ISettingsHost
{
    /// <summary>Tente d'enregistrer un nouveau raccourci global. Faux s'il est déjà pris.</summary>
    bool TryApplyHotkey(uint modifiers, Keys key);

    /// <summary>Désactive/réactive le raccourci global (pendant qu'on en capture un nouveau).</summary>
    void SuspendHotkey(bool suspended);

    /// <summary>La fenêtre vient d'être fermée (les réglages sont déjà sauvegardés).</summary>
    void SettingsClosed();
}

/// <summary>Élément de liste déroulante : libellé affiché + valeur stockée.</summary>
internal sealed class Choice
{
    public string Label { get; }
    public string Value { get; }

    public Choice(string label, string value)
    {
        Label = label;
        Value = value;
    }

    public override string ToString() => Label;
}

/// <summary>Fenêtre de paramètres : menu à gauche, cartes de réglages à droite, sauvegarde instantanée.</summary>
internal sealed class SettingsWindow : Form
{
    private enum OllamaState { Unknown, NotInstalled, Stopped, Running }

    private static readonly Choice[] KeepAliveChoices =
    {
        new("Décharger immédiatement", "0"),
        new("5 minutes", "5m"),
        new("30 minutes", "30m"),
        new("1 heure", "1h"),
        new("4 heures", "4h"),
        new("24 heures", "24h"),
        new("Toujours en mémoire", "-1"),
    };

    private static readonly string[] PageTitles = { "Général", "Ollama et modèle", "Invite système" };

    private readonly AppSettings _settings;
    private readonly OllamaClient _client;
    private readonly ISettingsHost _host;
    private readonly System.Windows.Forms.Timer _saveTimer = new() { Interval = 500 };
    private readonly List<CardPage> _pages = new();
    private readonly List<NavButton> _navButtons = new();

    private Label _title = null!;
    private TextBox _hotkeyBox = null!;
    private CardPage _ollamaPage = null!;
    private SettingCard _ollamaCard = null!;
    private Button _ollamaButton = null!;
    private SettingCard _activityCard = null!;
    private ProgressStrip _activityProgress = null!;
    private Button _activityCancel = null!;
    private TextBox _urlBox = null!;
    private ComboBox _modelCombo = null!;
    private Button _refreshButton = null!;
    private TextBox _pullBox = null!;
    private Button _pullButton = null!;
    private TextBox _promptBox = null!;

    private OllamaState _ollamaState = OllamaState.Unknown;
    private CancellationTokenSource? _busyCts;
    private bool _updatingUi;

    public SettingsWindow(AppSettings settings, OllamaClient client, ISettingsHost host, Icon icon)
    {
        _settings = settings;
        _client = client;
        _host = host;

        Text = "Corrector";
        Icon = icon;
        Font = new Font("Segoe UI", 9.5f);
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(Px(940), Px(660));
        MinimumSize = new Size(Px(800), Px(580));

        _saveTimer.Tick += (_, _) =>
        {
            _saveTimer.Stop();
            _settings.Save();
        };

        BuildLayout();
        Theme.ApplyNativeTheme(this);
        ShowPage(0);
    }

    private int Px(int value) => Theme.Px(this, value);

    // ------------------------------------------------------------------
    // Squelette : menu latéral + zone de contenu
    // ------------------------------------------------------------------

    private void BuildLayout()
    {
        // --- Menu latéral ---
        var sidebar = new Panel
        {
            Dock = DockStyle.Left,
            Width = Px(250),
            BackColor = Theme.Window,
            Padding = new Padding(Px(8)),
        };

        sidebar.Controls.Add(new Label
        {
            Text = "Corrector",
            AutoSize = false,
            Dock = DockStyle.Top,
            Height = Px(64),
            Font = new Font("Segoe UI Semibold", 12f),
            ForeColor = Theme.Text,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(Px(10), 0, 0, 0),
        });

        string[] glyphs = { "\uE713", "\uE896", "\uE70F" };
        for (int i = 0; i < PageTitles.Length; i++)
        {
            int index = i;
            var button = new NavButton(glyphs[i], PageTitles[i]) { Dock = DockStyle.Top };
            button.Click += (_, _) => ShowPage(index);
            _navButtons.Add(button);
            sidebar.Controls.Add(button);
            button.BringToFront(); // le 1er bouton ajouté doit rester en haut
        }

        // --- Contenu ---
        _title = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Top,
            Height = Px(76),
            Font = new Font("Segoe UI Semibold", 20f),
            ForeColor = Theme.Text,
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(Px(28), 0, 0, 0),
        };

        var pagesHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Window };
        _pages.Add(BuildGeneralPage());
        _ollamaPage = BuildOllamaPage();
        _pages.Add(_ollamaPage);
        _pages.Add(BuildPromptPage());

        foreach (var page in _pages)
        {
            page.Dock = DockStyle.Fill;
            page.Visible = false;
            pagesHost.Controls.Add(page);
        }

        var content = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Window };
        content.Controls.Add(pagesHost);
        content.Controls.Add(_title);

        // Le contrôle « Fill » en premier, les contrôles ancrés ensuite.
        Controls.Add(content);
        Controls.Add(sidebar);
    }

    public void ShowPage(int index)
    {
        index = Math.Clamp(index, 0, _pages.Count - 1);

        for (int i = 0; i < _pages.Count; i++)
        {
            _pages[i].Visible = i == index;
            _navButtons[i].Selected = i == index;
        }

        _title.Text = PageTitles[index];
        _pages[index].Relayout();

        if (_pages[index] == _ollamaPage) _ = RefreshStatusAsync();
    }

    // ------------------------------------------------------------------
    // Page 1 : Général
    // ------------------------------------------------------------------

    private CardPage BuildGeneralPage()
    {
        var page = new CardPage();

        // Raccourci
        _hotkeyBox = new TextBox
        {
            ReadOnly = true,
            ShortcutsEnabled = false,
            TextAlign = HorizontalAlignment.Center,
            Width = Px(220),
            Text = HotkeyFormat.Format(_settings.Modifiers, _settings.Key),
        };
        Theme.StyleInput(_hotkeyBox);
        _hotkeyBox.KeyDown += OnHotkeyKeyDown;
        _hotkeyBox.GotFocus += (_, _) => _host.SuspendHotkey(true);
        _hotkeyBox.LostFocus += (_, _) =>
        {
            _host.SuspendHotkey(false);
            _hotkeyBox.Text = HotkeyFormat.Format(_settings.Modifiers, _settings.Key);
        };
        page.AddCard(new SettingCard("Raccourci de correction",
            "Clique dans le champ puis appuie sur la combinaison voulue (ex. Ctrl + Maj + Espace).", _hotkeyBox));

        // Lancer avec Windows
        var startWithWindows = new ToggleSwitch { Checked = AutoStart.IsEnabled() };
        startWithWindows.CheckedChanged += (_, _) => AutoStart.Set(startWithWindows.Checked);
        page.AddCard(new SettingCard("Lancer Corrector au démarrage de Windows",
            "L'application démarre en arrière-plan à l'ouverture de session.", startWithWindows));

        // Lancer Ollama automatiquement
        var autoOllama = new ToggleSwitch { Checked = _settings.AutoStartOllama };
        autoOllama.CheckedChanged += (_, _) =>
        {
            _settings.AutoStartOllama = autoOllama.Checked;
            MarkDirty();
        };
        page.AddCard(new SettingCard("Lancer Ollama automatiquement",
            "Démarre Ollama en arrière-plan s'il n'est pas déjà lancé (au démarrage de Corrector ou lors d'une correction).",
            autoOllama));

        return page;
    }

    private void OnHotkeyKeyDown(object? sender, KeyEventArgs e)
    {
        e.SuppressKeyPress = true;
        e.Handled = true;

        uint mods = 0;
        if (e.Control) mods |= NativeMethods.MOD_CONTROL;
        if (e.Alt) mods |= NativeMethods.MOD_ALT;
        if (e.Shift) mods |= NativeMethods.MOD_SHIFT;

        var key = e.KeyCode;
        bool isModifierOnly = key is Keys.ControlKey or Keys.ShiftKey or Keys.Menu or Keys.LWin or Keys.RWin;

        if (isModifierOnly)
        {
            _hotkeyBox.Text = HotkeyFormat.Format(mods, Keys.None) + " + …";
            return;
        }

        if (mods == 0) return; // au moins un modificateur obligatoire

        if (_host.TryApplyHotkey(mods, key))
        {
            _hotkeyBox.Text = HotkeyFormat.Format(mods, key);
            MarkDirty();
            _host.SuspendHotkey(true); // on est toujours dans le champ de capture
        }
        else
        {
            _hotkeyBox.Text = HotkeyFormat.Format(_settings.Modifiers, _settings.Key);
            MessageBox.Show(this, "Ce raccourci est déjà utilisé par une autre application. L'ancien est conservé.",
                "Corrector", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    // ------------------------------------------------------------------
    // Page 2 : Ollama et modèle
    // ------------------------------------------------------------------

    private CardPage BuildOllamaPage()
    {
        var page = new CardPage();

        // Carte d'activité (installation / téléchargement) : cachée tant qu'il n'y a rien en cours.
        _activityProgress = new ProgressStrip();
        _activityCancel = MakeButton("Annuler", 100);
        _activityCancel.Click += (_, _) => _busyCts?.Cancel();
        _activityCard = new SettingCard("", "", _activityCancel).WithBody(_activityProgress, 4);
        _activityCard.Visible = false;
        page.AddCard(_activityCard);

        // État d'Ollama
        _ollamaButton = MakeButton("…", 150, accent: true);
        _ollamaButton.Click += OnOllamaButtonClick;
        _ollamaCard = new SettingCard("Ollama", "Vérification en cours…", _ollamaButton);
        page.AddCard(_ollamaCard);

        // URL
        _urlBox = new TextBox { Width = Px(320), Text = _settings.OllamaUrl };
        Theme.StyleInput(_urlBox);
        _urlBox.TextChanged += (_, _) =>
        {
            var value = _urlBox.Text.Trim();
            if (value.Length == 0) return;
            _settings.OllamaUrl = value;
            MarkDirty();
        };
        _urlBox.Leave += (_, _) => _ = RefreshStatusAsync();
        page.AddCard(new SettingCard("Adresse du serveur Ollama",
            "Par défaut http://localhost:11434 (Ollama lancé sur cet ordinateur).", _urlBox));

        // Choix du modèle
        _modelCombo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Px(240) };
        Theme.StyleInput(_modelCombo);
        _modelCombo.SelectedIndexChanged += (_, _) =>
        {
            if (_updatingUi || _modelCombo.SelectedItem is not Choice choice) return;
            _settings.Model = choice.Value;
            MarkDirty();
        };

        _refreshButton = MakeButton("\uE72C", 38);
        _refreshButton.Font = new Font("Segoe MDL2 Assets", 11f);
        _refreshButton.Click += (_, _) => _ = RefreshStatusAsync();

        page.AddCard(new SettingCard("Modèle utilisé",
            "Choisis parmi les modèles déjà téléchargés sur ton Ollama.", Group(_modelCombo, _refreshButton)));

        // Téléchargement d'un modèle
        _pullBox = new TextBox { Width = Px(190), Text = _settings.Model };
        Theme.StyleInput(_pullBox);
        _pullButton = MakeButton("Télécharger", 120, accent: true);
        _pullButton.Click += OnPullClick;
        page.AddCard(new SettingCard("Télécharger un modèle",
            "Nom du modèle sur ollama.com/library (ex. qwen2.5:3b, llama3.2:3b, mistral).", Group(_pullBox, _pullButton)));

        // Garder en mémoire
        var keepAlive = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = Px(240) };
        Theme.StyleInput(keepAlive);
        keepAlive.Items.AddRange(KeepAliveChoices);
        var current = KeepAliveChoices.FirstOrDefault(c => c.Value == _settings.KeepAlive);
        if (current == null)
        {
            current = new Choice(_settings.KeepAlive, _settings.KeepAlive);
            keepAlive.Items.Add(current);
        }
        keepAlive.SelectedItem = current;
        keepAlive.SelectedIndexChanged += (_, _) =>
        {
            if (keepAlive.SelectedItem is not Choice choice) return;
            _settings.KeepAlive = choice.Value;
            MarkDirty();
        };
        page.AddCard(new SettingCard("Garder le modèle en mémoire",
            "Plus c'est long, plus les corrections suivantes sont rapides (mais la RAM/VRAM reste occupée).", keepAlive));

        // Température
        var temperature = new NumericUpDown
        {
            DecimalPlaces = 1,
            Increment = 0.1m,
            Minimum = 0m,
            Maximum = 2m,
            Width = Px(100),
        };
        temperature.Value = (decimal)Math.Clamp(_settings.Temperature, 0.0, 2.0);
        Theme.StyleInput(temperature);
        temperature.ValueChanged += (_, _) =>
        {
            _settings.Temperature = (double)temperature.Value;
            MarkDirty();
        };
        page.AddCard(new SettingCard("Température",
            "0 = très fidèle au texte. Plus haut = le modèle se permet plus de liberté.", temperature));

        // Longueur max
        var maxTokens = new NumericUpDown
        {
            Minimum = 128,
            Maximum = 32768,
            Increment = 256,
            Width = Px(100),
        };
        maxTokens.Value = Math.Clamp(_settings.MaxTokens, 128, 32768);
        Theme.StyleInput(maxTokens);
        maxTokens.ValueChanged += (_, _) =>
        {
            _settings.MaxTokens = (int)maxTokens.Value;
            MarkDirty();
        };
        page.AddCard(new SettingCard("Longueur maximale de la réponse",
            "En tokens. Si un texte est plus long, la correction est refusée plutôt que tronquée.", maxTokens));

        return page;
    }

    private async void OnOllamaButtonClick(object? sender, EventArgs e)
    {
        switch (_ollamaState)
        {
            case OllamaState.NotInstalled:
                await RunBusyAsync("Installation d'Ollama", async (progress, ct) =>
                {
                    await OllamaManager.InstallAsync(progress, ct);
                    progress.Report(new TaskProgress("Démarrage d'Ollama…", -1));
                    await OllamaManager.EnsureRunningAsync(_settings, _client, ct);
                });
                break;

            case OllamaState.Stopped:
                await RunBusyAsync("Démarrage d'Ollama", async (progress, ct) =>
                {
                    progress.Report(new TaskProgress("Lancement du serveur…", -1));
                    if (!await OllamaManager.EnsureRunningAsync(_settings, _client, ct))
                        throw new InvalidOperationException("Ollama n'a pas pu être démarré.");
                });
                break;

            default:
                await RefreshStatusAsync();
                break;
        }
    }

    private async void OnPullClick(object? sender, EventArgs e)
    {
        var name = _pullBox.Text.Trim();
        if (name.Length == 0) return;

        await RunBusyAsync($"Téléchargement de {name}", async (progress, ct) =>
        {
            if (!await OllamaManager.EnsureRunningAsync(_settings, _client, ct))
                throw new InvalidOperationException("Ollama n'est pas joignable. Installe-le ou démarre-le d'abord.");

            await _client.PullModelAsync(_settings.OllamaUrl, name, progress, ct);

            // Le modèle fraîchement téléchargé devient le modèle utilisé.
            _settings.Model = name;
            MarkDirty();
        });
    }

    /// <summary>Met à jour l'état d'Ollama et la liste des modèles installés.</summary>
    private async Task RefreshStatusAsync()
    {
        if (IsDisposed) return;

        string url = _settings.OllamaUrl;
        bool installed = OllamaManager.IsInstalled;
        bool running = await _client.IsRunningAsync(url);
        var models = running ? await _client.ListModelsAsync(url) : new List<string>();

        if (IsDisposed) return;

        if (running)
        {
            _ollamaState = OllamaState.Running;
            _ollamaCard.Description = installed
                ? "Installé et en cours d'exécution."
                : "Serveur Ollama joignable.";
            _ollamaButton.Text = "Actualiser";
            Theme.StyleButton(_ollamaButton, accent: false);
        }
        else if (installed)
        {
            _ollamaState = OllamaState.Stopped;
            _ollamaCard.Description = "Installé, mais le serveur n'est pas lancé.";
            _ollamaButton.Text = "Démarrer Ollama";
            Theme.StyleButton(_ollamaButton, accent: true);
        }
        else
        {
            _ollamaState = OllamaState.NotInstalled;
            _ollamaCard.Description = "Ollama n'est pas installé sur cet ordinateur.";
            _ollamaButton.Text = "Installer Ollama";
            Theme.StyleButton(_ollamaButton, accent: true);
        }

        FillModelCombo(models);
    }

    private void FillModelCombo(List<string> installedModels)
    {
        _updatingUi = true;
        try
        {
            _modelCombo.Items.Clear();
            foreach (var model in installedModels)
                _modelCombo.Items.Add(new Choice(model, model));

            if (!installedModels.Any(m => OllamaManager.SameModel(m, _settings.Model)))
            {
                string suffix = _ollamaState == OllamaState.Running ? " (non téléchargé)" : "";
                _modelCombo.Items.Insert(0, new Choice(_settings.Model + suffix, _settings.Model));
            }

            foreach (var item in _modelCombo.Items.Cast<Choice>())
            {
                if (OllamaManager.SameModel(item.Value, _settings.Model))
                {
                    _modelCombo.SelectedItem = item;
                    break;
                }
            }
        }
        finally
        {
            _updatingUi = false;
        }
    }

    /// <summary>Exécute une tâche longue en affichant la carte d'activité, puis rafraîchit l'état.</summary>
    private async Task RunBusyAsync(string title, Func<IProgress<TaskProgress>, CancellationToken, Task> work)
    {
        if (_busyCts != null) return; // une seule tâche à la fois

        var cts = new CancellationTokenSource();
        _busyCts = cts;
        SetBusyUi(true, title);

        var progress = new Progress<TaskProgress>(p =>
        {
            if (IsDisposed) return;
            _activityCard.Description = p.Fraction >= 0 ? $"{p.Text} - {p.Fraction:P0}" : p.Text;
            _activityProgress.Value = p.Fraction;
        });

        try
        {
            await work(progress, cts.Token);
        }
        catch (OperationCanceledException)
        {
            // annulé par l'utilisateur
        }
        catch (Exception ex)
        {
            if (!IsDisposed)
                MessageBox.Show(this, ex.Message, "Corrector", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        finally
        {
            _busyCts = null;
            cts.Dispose();
        }

        if (IsDisposed) return;
        SetBusyUi(false, "");
        await RefreshStatusAsync();
    }

    private void SetBusyUi(bool busy, string title)
    {
        _activityCard.Title = title;
        _activityCard.Description = "Patiente un instant…";
        _activityProgress.Value = -1;
        _activityCard.Visible = busy;
        _ollamaButton.Enabled = !busy;
        _pullButton.Enabled = !busy;
        _ollamaPage.Relayout();
    }

    // ------------------------------------------------------------------
    // Page 3 : Invite système
    // ------------------------------------------------------------------

    private CardPage BuildPromptPage()
    {
        var page = new CardPage();

        _promptBox = new TextBox
        {
            Multiline = true,
            AcceptsReturn = true,
            ScrollBars = ScrollBars.Vertical,
            Font = new Font("Consolas", 10f),
            Text = ToWindowsNewlines(_settings.SystemPrompt),
        };
        Theme.StyleInput(_promptBox);
        _promptBox.TextChanged += (_, _) =>
        {
            _settings.SystemPrompt = _promptBox.Text.Replace("\r\n", "\n");
            MarkDirty();
        };

        var reset = MakeButton("Réinitialiser", 130);
        reset.Click += (_, _) => _promptBox.Text = ToWindowsNewlines(Defaults.SystemPrompt);

        page.AddCard(new SettingCard("Invite système",
            "Instructions envoyées au modèle avant chaque texte : c'est ici que tu règles son comportement.", reset)
            .WithBody(_promptBox, 380));

        return page;
    }

    private static string ToWindowsNewlines(string text) => text.Replace("\r\n", "\n").Replace("\n", "\r\n");

    // ------------------------------------------------------------------
    // Helpers
    // ------------------------------------------------------------------

    private Button MakeButton(string text, int width, bool accent = false)
    {
        var button = new Button { Text = text, Width = Px(width), Height = Px(32) };
        Theme.StyleButton(button, accent);
        return button;
    }

    /// <summary>Aligne plusieurs contrôles côte à côte pour les placer à droite d'une carte.</summary>
    private Control Group(params Control[] items)
    {
        int gap = Px(8);
        int height = items.Max(c => c.Height);
        int x = 0;

        var panel = new Panel { BackColor = Theme.Card };
        foreach (var item in items)
        {
            item.Location = new Point(x, (height - item.Height) / 2);
            panel.Controls.Add(item);
            x += item.Width + gap;
        }
        panel.Size = new Size(x - gap, height);
        return panel;
    }

    /// <summary>Sauvegarde différée : évite d'écrire le fichier à chaque frappe.</summary>
    private void MarkDirty()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    // ------------------------------------------------------------------
    // Cycle de vie
    // ------------------------------------------------------------------

    protected override void OnLayout(LayoutEventArgs levent)
    {
        base.OnLayout(levent);
        foreach (var page in _pages)
            if (page.Visible) page.Relayout();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);

        // Windows 11 : barre de titre assortie au fond de la fenêtre (ignoré sur Windows 10).
        if (Theme.IsDark) NativeMethods.SetDwmAttribute(Handle, 20, 1);          // DWMWA_USE_IMMERSIVE_DARK_MODE
        NativeMethods.SetDwmAttribute(Handle, 35, Theme.ToBgr(Theme.Window));    // DWMWA_CAPTION_COLOR
        NativeMethods.SetDwmAttribute(Handle, 36, Theme.ToBgr(Theme.Text));      // DWMWA_TEXT_COLOR
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);

        // Évite que le champ « raccourci » prenne le focus à l'ouverture (il suspend le raccourci global).
        var visible = _pages.FirstOrDefault(p => p.Visible);
        if (visible != null) ActiveControl = visible;

        // La mise en page initiale s'est faite avant la taille définitive de la fenêtre : on la refait.
        foreach (var page in _pages) page.Relayout();
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _busyCts?.Cancel();
        _saveTimer.Stop();
        _settings.Save();
        _saveTimer.Dispose();
        base.OnFormClosed(e);
        _host.SettingsClosed();
    }
}