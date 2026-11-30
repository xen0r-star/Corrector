using System.Text.Json;

namespace Corrector;

/// <summary>Textes par défaut (modifiables ensuite dans les paramètres).</summary>
internal static class Defaults
{
    public const string Model = "qwen2.5:3b";
    public const string OllamaUrl = "http://localhost:11434";
    public const string KeepAlive = "30m";

    public const string SystemPrompt =
        "Tu es un correcteur orthographique et grammatical.\n" +
        "Corrige les fautes (orthographe, grammaire, conjugaison, accords, ponctuation) du texte.\n" +
        "\n" +
        "RÈGLES :\n" +
        "- Conserve le style familier : \"mdrrrr\", \"looooong\", \"jsp\", \"tkt\", emojis, etc. restent EXACTEMENT tels quels.\n" +
        "- Ne reformule pas, ne change pas le sens, ne rajoute rien.\n" +
        "- Réponds UNIQUEMENT avec le texte corrigé, sans explication ni guillemets.\n" +
        "\n" +
        "EXEMPLES :\n" +
        "jsuis troooop fatigué mdrr il on pas compris\n" +
        "=> Je suis troooop fatigué mdrr ils n'ont pas compris\n" +
        "\n" +
        "salut sa va tu fé koi ce soir lol\n" +
        "=> Salut ça va ? Tu fais quoi ce soir lol";
}

internal sealed class AppSettings
{
    public uint Modifiers { get; set; } = NativeMethods.MOD_CONTROL | NativeMethods.MOD_SHIFT;
    public Keys Key { get; set; } = Keys.Space;

    public string Model { get; set; } = Defaults.Model;
    public string OllamaUrl { get; set; } = Defaults.OllamaUrl;

    /// <summary>Durée de maintien du modèle en mémoire : "0" (décharger), "5m", "1h", "-1" (toujours)…</summary>
    public string KeepAlive { get; set; } = Defaults.KeepAlive;
    public string SystemPrompt { get; set; } = Defaults.SystemPrompt;
    public double Temperature { get; set; } = 0.1;
    public int MaxTokens { get; set; } = 4096;

    /// <summary>Démarre « ollama serve » automatiquement s'il n'est pas lancé.</summary>
    public bool AutoStartOllama { get; set; } = true;

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        "Corrector", "settings.json");

    public static bool FileExists => File.Exists(FilePath);

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new AppSettings();
        }
        catch { /* fichier corrompu : on repart sur les valeurs par défaut */ }
        return new AppSettings();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch { /* pas bloquant */ }
    }
}
