namespace Corrector;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        // Instance unique : si déjà lancé, on quitte silencieusement.
        using var mutex = new Mutex(true, @"Local\Corrector.SingleInstance", out bool created);
        if (!created) return;

        ApplicationConfiguration.Initialize();
        Application.Run(new TrayApp());
    }
}
