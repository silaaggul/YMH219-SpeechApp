namespace SpeechApp;

internal static class Program
{
    /// <summary>
    /// Uygulamanin giris noktasi.
    /// </summary>
    [STAThread]
    private static void Main()
    {
        // Yuksek DPI, gorsel stiller ve varsayilan font ayarlari (.NET 6+ WinForms)
        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
    }
}
