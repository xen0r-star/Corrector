namespace Corrector;

/// <summary>Copie la sélection, la fait corriger par le modèle, puis la remplace par collage.</summary>
internal sealed class CorrectionService
{
    private readonly AppSettings _settings;
    private readonly OllamaClient _ollama;
    private bool _busy;

    public CorrectionService(AppSettings settings, OllamaClient ollama)
    {
        _settings = settings;
        _ollama = ollama;
    }

    public async Task RunAsync()
    {
        if (_busy) return;
        _busy = true;

        using var cts = new CancellationTokenSource();
        var toast = new ToastForm();
        toast.Cancelled += cts.Cancel;

        ClipboardSnapshot? snapshot = null;

        try
        {
            // Le raccourci est encore physiquement enfoncé : on attend le relâchement,
            // sinon Ctrl+C simulé deviendrait Ctrl+Maj+C, etc.
            await WaitForModifiersReleasedAsync();

            snapshot = ClipboardSnapshot.Take();
            toast.ShowLoading("Correction en cours…");

            var selected = await CopySelectionAsync(cts.Token);
            if (string.IsNullOrWhiteSpace(selected))
            {
                toast.ShowError("Aucun texte sélectionné");
                return;
            }

            // Ollama pas lancé ? On le démarre (si l'option est activée).
            if (_settings.AutoStartOllama && !await _ollama.IsRunningAsync(_settings.OllamaUrl, cts.Token))
            {
                toast.ShowLoading("Démarrage d'Ollama…");
                if (!await OllamaManager.EnsureRunningAsync(_settings, _ollama, cts.Token))
                {
                    toast.ShowError("Ollama introuvable ou non démarré");
                    return;
                }
                toast.ShowLoading("Correction en cours…");
            }

            var corrected = await _ollama.CorrectAsync(_settings, selected, cts.Token);
            cts.Token.ThrowIfCancellationRequested();

            if (corrected.Length == 0)
            {
                toast.ShowError("Réponse vide du modèle");
                return;
            }

            if (corrected == selected.Trim())
            {
                toast.ShowDone("Aucune faute détectée");
                return;
            }

            ClipboardHelper.SetText(corrected);
            NativeMethods.SendCtrlKey(NativeMethods.VK_V);
            toast.ShowDone("Texte corrigé");

            // Laisse à l'application cible le temps de lire le presse-papier avant restauration.
            await Task.Delay(300);
        }
        catch (OperationCanceledException)
        {
            // Annulé : rien n'a été collé, le texte d'origine est intact.
            toast.Dismiss();
        }
        catch (HttpRequestException)
        {
            toast.ShowError("Ollama injoignable");
        }
        catch (Exception ex)
        {
            toast.ShowError(ex.Message);
        }
        finally
        {
            snapshot?.Restore();
            _busy = false;
        }
    }

    private static async Task WaitForModifiersReleasedAsync()
    {
        for (int i = 0; i < 75 && NativeMethods.IsAnyModifierDown(); i++)
            await Task.Delay(20);
    }

    private static async Task<string?> CopySelectionAsync(CancellationToken ct)
    {
        // On vide d'abord pour être sûr que ce qu'on lit vient bien du Ctrl+C.
        ClipboardHelper.Clear();
        NativeMethods.SendCtrlKey(NativeMethods.VK_C);

        for (int i = 0; i < 30; i++)
        {
            await Task.Delay(25, ct);
            var text = ClipboardHelper.GetText();
            if (!string.IsNullOrEmpty(text)) return text;
        }
        return null;
    }
}
