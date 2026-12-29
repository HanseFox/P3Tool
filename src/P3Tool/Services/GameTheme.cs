using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace P3Tool.Services;

/// <summary>
/// Holz, Pergament, Schriften und Siegel aus dem installierten Spiel. P3Tool liefert nichts davon mit;
/// solange kein Spielordner bekannt ist, gelten die Ersatzwerte aus Design.xaml.
/// </summary>
public static class GameTheme
{
    private const string WoodPath = @"images\sidemenu\HauptscreenE.bmp", ParchmentPath = @"images\dialogparchment\papier.tga",
        SealPath = @"images\dialogparchment\Siegel_mit_Kogge.tga", BoldFontPath = @"fonts\Tiepolo_bold.ttf", BlackFontPath = @"fonts\Tiepolo_black.ttf";

    // Unbeschädigter Ausschnitt in der Mitte des Pergamentblatts.
    private static readonly Int32Rect ParchmentArea = new(16, 46, 140, 130);
    private static readonly Color ParchmentTint = Color.FromRgb(0xD9, 0xC7, 0xA8), WoodTint = Color.FromRgb(0x26, 0x11, 0x05);
    private const double ParchmentTintShare = 0.8, WoodTintShare = 0.84;

    private static string? _appliedPath;

    private static string DataDirectory => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "P3Tool");

    /// <summary>Beim Start: Aussehen nach dem zuletzt ausgelesenen Spiel.</summary>
    public static void ApplyLastGame()
    {
        try
        {
            string path = Path.Combine(DataDirectory, "app-settings.json");
            if (!File.Exists(path))
                return;
            using JsonDocument settings = JsonDocument.Parse(File.ReadAllText(path));
            if (settings.RootElement.TryGetProperty("LastGamePath", out JsonElement value) && value.ValueKind == JsonValueKind.String)
                Apply(value.GetString());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or JsonException)
        {
            // Dann bleibt es bei den Ersatzwerten, bis ein Spiel läuft.
        }
    }

    public static void Apply(string? gameExecutablePath)
    {
        if (string.IsNullOrEmpty(gameExecutablePath) || gameExecutablePath == _appliedPath || Application.Current is not Application application)
            return;

        _appliedPath = gameExecutablePath;
        IReadOnlyDictionary<string, byte[]> files = GameArchive.Read(gameExecutablePath, WoodPath, ParchmentPath, SealPath, BoldFontPath, BlackFontPath);
        ResourceDictionary resources = application.Resources;
        if (GameImages.Decode(files, ParchmentPath) is BitmapSource parchment
            && parchment.PixelWidth >= ParchmentArea.X + ParchmentArea.Width && parchment.PixelHeight >= ParchmentArea.Y + ParchmentArea.Height)
            resources["PageBackgroundBrush"] = CreateTile(new CroppedBitmap(parchment, ParchmentArea), ParchmentTint, ParchmentTintShare);
        if (GameImages.Decode(files, WoodPath) is BitmapSource wood)
            resources["SidebarBrush"] = CreateTile(wood, WoodTint, WoodTintShare);
        if (GameImages.Decode(files, SealPath) is BitmapSource seal)
            resources["SealImage"] = seal;
        if (LoadFont(files) is FontFamily heading)
            resources["HeadingFont"] = heading;
    }

    /// <summary>Kachel, in die der Farbton schon eingerechnet ist; das spart eine zweite Ebene beim Zeichnen.</summary>
    private static Brush CreateTile(BitmapSource image, Color tint, double share)
    {
        var converted = new FormatConvertedBitmap(image, PixelFormats.Bgr32, null, 0);
        int stride = converted.PixelWidth * 4;
        var pixels = new byte[stride * converted.PixelHeight];
        converted.CopyPixels(pixels, stride, 0);
        for (int index = 0; index < pixels.Length; index += 4)
        {
            pixels[index] = Mix(pixels[index], tint.B);
            pixels[index + 1] = Mix(pixels[index + 1], tint.G);
            pixels[index + 2] = Mix(pixels[index + 2], tint.R);
        }

        BitmapSource mixed = BitmapSource.Create(converted.PixelWidth, converted.PixelHeight, 96, 96, PixelFormats.Bgr32, null, pixels, stride);
        mixed.Freeze();
        // Gespiegelt aneinandergelegt entstehen keine sichtbaren Kanten.
        var brush = new ImageBrush(mixed)
        {
            TileMode = TileMode.FlipXY, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, mixed.PixelWidth, mixed.PixelHeight), Stretch = Stretch.Fill
        };
        brush.Freeze();
        return brush;

        byte Mix(byte value, byte target) => (byte)(value * (1 - share) + target * share);
    }

    /// <summary>WPF lädt Schriften nur aus Dateien; deshalb liegt eine Kopie im Datenordner von P3Tool auf diesem Rechner.</summary>
    private static FontFamily? LoadFont(IReadOnlyDictionary<string, byte[]> files)
    {
        try
        {
            string directory = Path.Combine(DataDirectory, "Schriften") + Path.DirectorySeparatorChar;
            Directory.CreateDirectory(directory);
            foreach (string path in new[] { BoldFontPath, BlackFontPath })
            {
                string file = directory + Path.GetFileName(path);
                if (!files.TryGetValue(path, out byte[]? data) || File.Exists(file) && new FileInfo(file).Length == data.Length)
                    continue;
                // Erst vollständig schreiben, dann umbenennen: Ein zweites P3Tool liest so nie eine halbe Datei.
                string part = file + "." + Environment.ProcessId;
                File.WriteAllBytes(part, data);
                File.Move(part, file, overwrite: true);
            }

            // Beide Dateien bilden eine Familie; der Schnitt richtet sich nach der Schriftstärke.
            string? name = Fonts.GetFontFamilies(new Uri(directory)).FirstOrDefault()?.Source;
            return name is null ? null : new FontFamily(new Uri(directory), name + ", Georgia");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            return null;
        }
    }
}
