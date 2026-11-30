using System.Diagnostics;

namespace Corrector;

/// <summary>Installation, détection et démarrage d'Ollama sur la machine locale.</summary>
internal static class OllamaManager
{
    private const string InstallerUrl = "https://ollama.com/download/OllamaSetup.exe";

    private static readonly HttpClient Http = new() { Timeout = Timeout.InfiniteTimeSpan };

    // ------------------------------------------------------------------
    // Détection
    // ------------------------------------------------------------------

    public static string? FindExecutable()
    {
        var candidates = new List<string>
        {
            // Emplacement par défaut de l'installeur officiel (sans droits admin).
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Ollama", "ollama.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Ollama", "ollama.exe"),
        };

        var path = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
            candidates.Add(Path.Combine(dir.Trim().Trim('"'), "ollama.exe"));

        return candidates.FirstOrDefault(File.Exists);
    }

    public static bool IsInstalled => FindExecutable() != null;

    /// <summary>Vrai si l'URL pointe sur cette machine (on ne démarre pas un Ollama distant).</summary>
    public static bool IsLocalUrl(string url) =>
        Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
        (uri.IsLoopback || uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase));

    /// <summary>"qwen2.5" et "qwen2.5:latest" désignent le même modèle.</summary>
    public static bool SameModel(string a, string b) =>
        string.Equals(NormalizeModel(a), NormalizeModel(b), StringComparison.OrdinalIgnoreCase);

    private static string NormalizeModel(string name)
    {
        name = name.Trim();
        return name.Contains(':') ? name : name + ":latest";
    }

    // ------------------------------------------------------------------
    // Démarrage
    // ------------------------------------------------------------------

    /// <summary>Lance « ollama serve » en arrière-plan, sans fenêtre.</summary>
    public static bool TryStartServer(string url)
    {
        var exe = FindExecutable();
        if (exe == null) return false;

        try
        {
            var psi = new ProcessStartInfo
            {
                FileName = exe,
                Arguments = "serve",
                UseShellExecute = false,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
            };

            // Port personnalisé dans l'URL : on le transmet au serveur.
            if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Port != 11434)
                psi.Environment["OLLAMA_HOST"] = $"127.0.0.1:{uri.Port}";

            Process.Start(psi);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>S'assure qu'Ollama répond : le démarre si besoin (uniquement en local). Attend jusqu'à ~20 s.</summary>
    public static async Task<bool> EnsureRunningAsync(AppSettings settings, OllamaClient client, CancellationToken ct)
    {
        if (await client.IsRunningAsync(settings.OllamaUrl, ct)) return true;
        if (!IsLocalUrl(settings.OllamaUrl) || !TryStartServer(settings.OllamaUrl)) return false;

        for (int i = 0; i < 40; i++)
        {
            await Task.Delay(500, ct);
            if (await client.IsRunningAsync(settings.OllamaUrl, ct)) return true;
        }
        return false;
    }

    // ------------------------------------------------------------------
    // Installation
    // ------------------------------------------------------------------

    /// <summary>Télécharge l'installeur officiel d'Ollama et l'exécute (installation utilisateur, sans admin).</summary>
    public static async Task InstallAsync(IProgress<TaskProgress>? progress, CancellationToken ct)
    {
        var installer = Path.Combine(Path.GetTempPath(), "OllamaSetup.exe");

        try
        {
            progress?.Report(new TaskProgress("Téléchargement de l'installeur…", -1));

            using (var response = await Http.GetAsync(InstallerUrl, HttpCompletionOption.ResponseHeadersRead, ct))
            {
                response.EnsureSuccessStatusCode();
                long total = response.Content.Headers.ContentLength ?? 0;

                using var source = await response.Content.ReadAsStreamAsync(ct);
                using var target = File.Create(installer);

                var buffer = new byte[81920];
                long done = 0;
                int read;
                while ((read = await source.ReadAsync(buffer, ct)) > 0)
                {
                    await target.WriteAsync(buffer.AsMemory(0, read), ct);
                    done += read;
                    progress?.Report(new TaskProgress("Téléchargement de l'installeur…", total > 0 ? (double)done / total : -1));
                }
            }

            progress?.Report(new TaskProgress("Installation en cours…", -1));

            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = installer,
                Arguments = "/SILENT",
                UseShellExecute = true,
            }) ?? throw new InvalidOperationException("Impossible de lancer l'installeur d'Ollama.");

            await process.WaitForExitAsync(ct);

            if (!IsInstalled)
                throw new InvalidOperationException("L'installation d'Ollama ne semble pas avoir abouti.");
        }
        finally
        {
            try { File.Delete(installer); } catch { /* peu importe */ }
        }
    }
}
