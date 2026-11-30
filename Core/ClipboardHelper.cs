using System.Collections.Specialized;
using System.Runtime.InteropServices;

namespace Corrector;

internal static class ClipboardHelper
{
    // Le presse-papier peut être verrouillé quelques ms par une autre app : on réessaie.
    public static void Retry(Action action)
    {
        for (int i = 0; i < 10; i++)
        {
            try { action(); return; }
            catch (ExternalException) { Thread.Sleep(30); }
        }
    }

    public static string? GetText()
    {
        string? result = null;
        Retry(() => result = Clipboard.ContainsText() ? Clipboard.GetText() : null);
        return result;
    }

    public static void SetText(string text) => Retry(() => Clipboard.SetText(text));

    public static void Clear() => Retry(Clipboard.Clear);
}

/// <summary>Sauvegarde (texte, image ou fichiers) puis restaure le contenu du presse-papier.</summary>
internal sealed class ClipboardSnapshot
{
    private string? _text;
    private Image? _image;
    private StringCollection? _files;

    public static ClipboardSnapshot Take()
    {
        var snap = new ClipboardSnapshot();
        ClipboardHelper.Retry(() =>
        {
            if (Clipboard.ContainsFileDropList())
                snap._files = Clipboard.GetFileDropList();
            else if (Clipboard.ContainsText())
                snap._text = Clipboard.GetText();
            else if (Clipboard.ContainsImage())
            {
                var img = Clipboard.GetImage();
                if (img != null) snap._image = new Bitmap(img);
            }
        });
        return snap;
    }

    public void Restore()
    {
        ClipboardHelper.Retry(() =>
        {
            if (_files != null) Clipboard.SetFileDropList(_files);
            else if (_text != null) Clipboard.SetText(_text);
            else if (_image != null) Clipboard.SetImage(_image);
            else Clipboard.Clear();
        });
    }
}
