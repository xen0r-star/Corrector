namespace Corrector;

/// <summary>Icône de la zone de notification : clic gauche = fenêtre de paramètres, clic droit = petit menu.</summary>
internal sealed class TrayApp : ApplicationContext, ISettingsHost
{
    private readonly bool _firstRun = !AppSettings.FileExists;
    private readonly AppSettings _settings = AppSettings.Load();
    private readonly OllamaClient _ollama = new();
    private readonly CorrectionService _service;
    private readonly HotkeyWindow _hotkey = new();
    private readonly Icon _icon = AppIcon.Create();
    private readonly NotifyIcon _tray;
    private readonly ToolStripMenuItem _infoItem = new() { Enabled = false };

    private SettingsWindow? _window;
    private int _balloonPage;

    public TrayApp()
    {
        _service = new CorrectionService(_settings, _ollama);

        var menu = new ContextMenuStrip();
        menu.Items.Add(_infoItem);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Ouvrir Corrector", null, (_, _) => OpenWindow());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quitter", null, (_, _) => ExitApp());

        _tray = new NotifyIcon
        {
            Icon = _icon,
            ContextMenuStrip = menu,
            Visible = true
        };
        _tray.MouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left) OpenWindow();
        };
        _tray.BalloonTipClicked += (_, _) => OpenWindow(_balloonPage);

        _hotkey.Pressed += () => _ = _service.RunAsync();

        AutoStart.Refresh();

        if (!RegisterHotkey())
        {
            ShowBalloon($"Le raccourci {HotkeyFormat.Format(_settings.Modifiers, _settings.Key)} est déjà utilisé. Change-le dans les paramètres.",
                page: 0);
        }

        // On attend que la boucle de messages tourne (contexte UI en place) avant de toucher au réseau.
        var startup = new System.Windows.Forms.Timer { Interval = 400 };
        startup.Tick += (_, _) =>
        {
            startup.Dispose();
            if (_firstRun) OpenWindow(1);
            _ = StartBackendAsync();
        };
        startup.Start();
    }

    // ------------------------------------------------------------------
    // Fenêtre de paramètres
    // ------------------------------------------------------------------

    private void OpenWindow(int? page = null)
    {
        if (_window is { IsDisposed: false })
        {
            if (_window.WindowState == FormWindowState.Minimized) _window.WindowState = FormWindowState.Normal;
            if (page is { } p) _window.ShowPage(p);
            _window.Activate();
            return;
        }

        _window = new SettingsWindow(_settings, _ollama, this, _icon);
        _window.FormClosed += (_, _) => _window = null;
        if (page is { } initial) _window.ShowPage(initial);
        _window.Show();
        _window.Activate();
    }

    // ------------------------------------------------------------------
    // ISettingsHost
    // ------------------------------------------------------------------

    public bool TryApplyHotkey(uint modifiers, Keys key)
    {
        var oldMods = _settings.Modifiers;
        var oldKey = _settings.Key;

        if (_hotkey.Register(modifiers, key))
        {
            _settings.Modifiers = modifiers;
            _settings.Key = key;
            UpdateInfo();
            return true;
        }

        _hotkey.Register(oldMods, oldKey); // le raccourci est pris : on remet l'ancien
        return false;
    }

    public void SuspendHotkey(bool suspended)
    {
        if (suspended) _hotkey.Unregister();
        else _hotkey.Register(_settings.Modifiers, _settings.Key);
    }

    public void SettingsClosed()
    {
        // Modèle ou durée de maintien peut-être changés : on (re)charge le modèle en mémoire.
        _ = _ollama.WarmUpAsync(_settings);
    }

    // ------------------------------------------------------------------
    // Démarrage d'Ollama / vérifications
    // ------------------------------------------------------------------

    private async Task StartBackendAsync()
    {
        try
        {
            string url = _settings.OllamaUrl;

            if (!OllamaManager.IsInstalled && OllamaManager.IsLocalUrl(url) && !await _ollama.IsRunningAsync(url))
            {
                ShowBalloon("Ollama n'est pas installé. Clique ici pour l'installer.", page: 1);
                return;
            }

            if (_settings.AutoStartOllama)
                await OllamaManager.EnsureRunningAsync(_settings, _ollama, CancellationToken.None);

            if (!await _ollama.IsRunningAsync(url)) return;

            var models = await _ollama.ListModelsAsync(url);
            if (!models.Any(m => OllamaManager.SameModel(m, _settings.Model)))
            {
                ShowBalloon($"Le modèle « {_settings.Model} » n'est pas téléchargé. Clique ici pour le télécharger.", page: 1);
                return;
            }

            await _ollama.WarmUpAsync(_settings);
        }
        catch
        {
            // Démarrage « best effort » : l'utilisateur verra l'état dans la fenêtre de paramètres.
        }
    }

    // ------------------------------------------------------------------
    // Divers
    // ------------------------------------------------------------------

    private bool RegisterHotkey()
    {
        bool ok = _hotkey.Register(_settings.Modifiers, _settings.Key);
        UpdateInfo();
        return ok;
    }

    private void UpdateInfo()
    {
        string hotkey = HotkeyFormat.Format(_settings.Modifiers, _settings.Key);
        _infoItem.Text = $"Raccourci : {hotkey}";
        _tray.Text = $"Corrector - {hotkey}"; // limité à 63 caractères par Windows
    }

    private void ShowBalloon(string message, int page)
    {
        _balloonPage = page;
        _tray.ShowBalloonTip(6000, "Corrector", message, ToolTipIcon.Warning);
    }

    private void ExitApp()
    {
        _window?.Close();
        _tray.Visible = false;
        _tray.Dispose();
        _hotkey.Dispose();
        _icon.Dispose();
        ExitThread();
    }
}
