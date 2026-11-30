using System.Net;
using System.Text;
using System.Text.Json;

namespace Corrector;

/// <summary>Progression d'une tâche longue (téléchargement, installation…). Fraction = -1 si inconnue.</summary>
internal readonly record struct TaskProgress(string Text, double Fraction);

/// <summary>Appels à l'API HTTP d'Ollama.</summary>
internal sealed class OllamaClient
{
    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };

    private static string Url(string baseUrl, string path) => baseUrl.TrimEnd('/') + path;

    // Ollama accepte un nombre (secondes, -1 = toujours) ou une durée texte ("30m").
    private static object KeepAliveValue(string value) => int.TryParse(value, out var n) ? n : value;

    private static StringContent Json(object body) =>
        new(JsonSerializer.Serialize(body), Encoding.UTF8, "application/json");

    // ------------------------------------------------------------------
    // Correction
    // ------------------------------------------------------------------

    /// <summary>Envoie le texte au modèle (streaming) et renvoie le texte corrigé.</summary>
    public async Task<string> CorrectAsync(AppSettings settings, string text, CancellationToken ct)
    {
        var messages = new List<object>();
        if (!string.IsNullOrWhiteSpace(settings.SystemPrompt))
            messages.Add(new { role = "system", content = settings.SystemPrompt });
        messages.Add(new { role = "user", content = text });

        var body = new
        {
            model = settings.Model,
            stream = true,
            keep_alive = KeepAliveValue(settings.KeepAlive),
            options = new { num_predict = settings.MaxTokens, temperature = settings.Temperature },
            messages
        };

        using var request = new HttpRequestMessage(HttpMethod.Post, Url(settings.OllamaUrl, "/api/chat"))
        {
            Content = Json(body)
        };

        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            if (response.StatusCode == HttpStatusCode.NotFound)
                throw new InvalidOperationException("Modèle introuvable : télécharge-le dans les paramètres");

            var error = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException($"Ollama : {(int)response.StatusCode} {error}".Trim());
        }

        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);
        var result = new StringBuilder();

        string? line;
        while ((line = await reader.ReadLineAsync(ct)) != null)
        {
            if (line.Length == 0) continue;

            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;

            if (root.TryGetProperty("error", out var err))
                throw new InvalidOperationException(err.GetString() ?? "Erreur Ollama");

            if (root.TryGetProperty("message", out var msg) && msg.TryGetProperty("content", out var content))
                result.Append(content.GetString());

            if (root.TryGetProperty("done", out var done) && done.GetBoolean())
            {
                // Sortie coupée : on refuse de remplacer le texte par une version tronquée.
                if (root.TryGetProperty("done_reason", out var reason) && reason.GetString() == "length")
                    throw new InvalidOperationException("Texte trop long pour être corrigé");
                break;
            }
        }

        return result.ToString().Trim();
    }

    /// <summary>Charge le modèle en mémoire pour que la 1re correction soit rapide.</summary>
    public async Task WarmUpAsync(AppSettings settings)
    {
        if (settings.KeepAlive == "0") return; // l'utilisateur veut qu'il soit déchargé tout de suite

        try
        {
            using var content = Json(new { model = settings.Model, keep_alive = KeepAliveValue(settings.KeepAlive) });
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(60));
            await Http.PostAsync(Url(settings.OllamaUrl, "/api/generate"), content, cts.Token);
        }
        catch { /* ollama pas lancé ou modèle absent : pas grave */ }
    }

    // ------------------------------------------------------------------
    // État du serveur et des modèles
    // ------------------------------------------------------------------

    public async Task<bool> IsRunningAsync(string baseUrl, CancellationToken ct = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(2));
            using var response = await Http.GetAsync(Url(baseUrl, "/api/version"), cts.Token);
            return response.IsSuccessStatusCode;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Noms des modèles déjà téléchargés (liste vide si Ollama est injoignable).</summary>
    public async Task<List<string>> ListModelsAsync(string baseUrl, CancellationToken ct = default)
    {
        var names = new List<string>();
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(5));
            using var response = await Http.GetAsync(Url(baseUrl, "/api/tags"), cts.Token);
            if (!response.IsSuccessStatusCode) return names;

            using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cts.Token));
            if (doc.RootElement.TryGetProperty("models", out var models))
            {
                foreach (var model in models.EnumerateArray())
                {
                    if (model.TryGetProperty("name", out var name) && name.GetString() is { Length: > 0 } n)
                        names.Add(n);
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch { /* injoignable : liste vide */ }

        return names;
    }

    // ------------------------------------------------------------------
    // Téléchargement de modèle
    // ------------------------------------------------------------------

    public async Task PullModelAsync(string baseUrl, string model, IProgress<TaskProgress>? progress, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, Url(baseUrl, "/api/pull"))
        {
            Content = Json(new { model, name = model, stream = true })
        };

        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(ct);
            throw new InvalidOperationException($"Ollama : {(int)response.StatusCode} {error}".Trim());
        }

        using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream);

        string? line;
        while ((line = await reader.ReadLineAsync(ct)) != null)
        {
            if (line.Length == 0) continue;

            using var doc = JsonDocument.Parse(line);
            var root = doc.RootElement;

            if (root.TryGetProperty("error", out var err))
                throw new InvalidOperationException(err.GetString() ?? "Erreur Ollama");

            string status = root.TryGetProperty("status", out var s) ? s.GetString() ?? "" : "";
            long total = GetLong(root, "total");
            long completed = GetLong(root, "completed");

            progress?.Report(new TaskProgress(status, total > 0 ? (double)completed / total : -1));
        }
    }

    private static long GetLong(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.TryGetInt64(out var number) ? number : 0;
}
