using QuestPDF.Drawing;
using QuestPDF.Infrastructure;

namespace Taza.Infrastructure.Documents;

public static class PdfFontRegistrar
{
    private static readonly Lock Sync = new();
    private static bool _initialized;

    public static string PreferredFontFamily { get; private set; } = "Noto Sans Ethiopic";

    public static string? LogoPath { get; private set; }

    public static void EnsureInitialized()
    {
        if (_initialized)
        {
            return;
        }

        lock (Sync)
        {
            if (_initialized)
            {
                return;
            }

            QuestPDF.Settings.License = LicenseType.Community;

            var logoCandidate = Path.Combine(AppContext.BaseDirectory, "Assets", "taza-logo.png");
            if (File.Exists(logoCandidate))
            {
                LogoPath = logoCandidate;
            }

            var registered = TryRegisterFromDirectory(Path.Combine(AppContext.BaseDirectory, "Assets", "Fonts"));
            if (!registered)
            {
                registered = TryRegisterFromDirectory("/usr/share/fonts/truetype/noto");
            }

            if (!registered)
            {
                // On Windows dev machines without bundled Noto Sans Ethiopic TTFs,
                // Ebrima/Nyala/system fallback renders Ethiopic glyphs cleanly.
                var windowsFonts = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
                var ebrima = Path.Combine(windowsFonts, "ebrima.ttf");
                var ebrimaBold = Path.Combine(windowsFonts, "ebrimabd.ttf");
                if (File.Exists(ebrima))
                {
                    using var stream = File.OpenRead(ebrima);
                    FontManager.RegisterFontFromStream(stream);
                    if (File.Exists(ebrimaBold))
                    {
                        using var boldStream = File.OpenRead(ebrimaBold);
                        FontManager.RegisterFontFromStream(boldStream);
                    }

                    PreferredFontFamily = "Ebrima";
                }
                else
                {
                    PreferredFontFamily = "Lato";
                }
            }
            else
            {
                PreferredFontFamily = "Noto Sans Ethiopic";
            }

            _initialized = true;
        }
    }

    private static bool TryRegisterFromDirectory(string directory)
    {
        if (!Directory.Exists(directory))
        {
            return false;
        }

        var files = Directory.GetFiles(directory, "NotoSansEthiopic*.ttf");
        if (files.Length == 0)
        {
            return false;
        }

        foreach (var file in files)
        {
            using var stream = File.OpenRead(file);
            FontManager.RegisterFontFromStream(stream);
        }

        return true;
    }
}
