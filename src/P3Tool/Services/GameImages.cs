using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace P3Tool.Services;

/// <summary>Seekarte und Symbole aus dem installierten Spiel. Was in einer Spielversion fehlt, bleibt leer oder null.</summary>
public sealed class GameImages
{
    private const string MapPath = @"images\Vollansichtskarte.bmp", MatrixPath = @"navdata\nav_matrix.dat", TownPath = @"images\p_global_stadt01.tga",
        FlagPath = @"images\Schiffe\schiffmarker01.tga", GoodsPath = @"images\Ereignisse\Ware_fehlt.bmp";
    private static readonly string[] ShipPaths = // nach Schiffstyp
    {
        @"images\Schiffe\page_mschnigge01.tga", @"images\Schiffe\page_mkraier01.tga", @"images\Schiffe\page_mkogge01.tga", @"images\Schiffe\page_mholk01.tga"
    };
    private static readonly Color Water = Color.FromRgb(0x2B, 0x5B, 0x86), Land = Color.FromRgb(0x7C, 0x8F, 0x55);

    private const int PortraitsPerFolder = 5;
    private static readonly string[] PortraitPaths = // nach Nummer in scripts\Gesichter.ini
        new[] { ("Frauen_nett", "Frau"), ("Frauen_normal", "Frau"), ("Frauen_ernst", "Frau"), ("Mann_nett", "Mann"), ("Mann_normal", "Mann"), ("Mann_ernst", "Mann") }
        .SelectMany(folder => Enumerable.Range(1, PortraitsPerFolder).Select(number => $@"images\Gesichter\{folder.Item1}\{folder.Item2}_{number}.bmp")).ToArray();

    // Ausschnitte wie in scripts\textures.ini.
    private const int TownSize = 26, ShipWidth = 52, ShipHeight = 56, ShipColumns = 4, GoodSize = 20, GoodColumns = 5;
    public const int GoodCount = 20, Directions = 16;

    /// <summary>Seekarte des Spiels in Kartenpunkten (2400 × 1800).</summary>
    public BitmapSource? Map { get; private init; }

    /// <summary>Ersatz ohne Spielkarte: Land und Wasser aus dem Raster der Seewege (640 × 472 Felder).</summary>
    public BitmapSource? Matrix { get; private init; }

    /// <summary>Stadtsymbole: ohne eigenes Kontor, Heimatstadt, mit eigenem Kontor.</summary>
    public IReadOnlyList<BitmapSource> Towns { get; private init; } = Array.Empty<BitmapSource>();

    /// <summary>Schiffsbilder nach Typ und Drehrichtung.</summary>
    public IReadOnlyList<IReadOnlyList<BitmapSource>> Ships { get; private init; } = Array.Empty<IReadOnlyList<BitmapSource>>();
    public BitmapSource? OwnFlag { get; private init; }
    public BitmapSource? RivalFlag { get; private init; }
    public BitmapSource? PirateFlag { get; private init; }

    /// <summary>Warensymbole in der Reihenfolge der Waren.</summary>
    public IReadOnlyList<BitmapSource> Goods { get; private init; } = Array.Empty<BitmapSource>();

    /// <summary>Porträts möglicher Ehepartner: 0 bis 14 Frauen, 15 bis 29 Männer; einzelne können fehlen.</summary>
    public IReadOnlyList<BitmapSource?> Portraits { get; private init; } = Array.Empty<BitmapSource?>();

    public static GameImages Load(string? gameExecutablePath)
    {
        IReadOnlyDictionary<string, byte[]> files = GameArchive.Read(
            gameExecutablePath, new[] { MapPath, MatrixPath, TownPath, FlagPath, GoodsPath }.Concat(ShipPaths).Concat(PortraitPaths).ToArray());
        BitmapSource? towns = Decode(TownPath), flag = Decode(FlagPath), goods = Decode(GoodsPath);
        List<BitmapSource?> ships = ShipPaths.Select(Decode).ToList();
        BitmapSource? map = Decode(MapPath);
        return new GameImages
        {
            Map = map,
            Matrix = map is null && files.TryGetValue(MatrixPath, out byte[]? matrix) ? CreateMatrix(matrix) : null,
            // Die drei Spalten sind normal, unter dem Mauszeiger und gedrückt.
            Towns = Cut(towns, 3, index => new Int32Rect(0, index * TownSize, TownSize, TownSize)),
            Ships = ships.Any(sheet => sheet is null) ? Array.Empty<IReadOnlyList<BitmapSource>>()
                : ships.Select(sheet => Cut(sheet, Directions, index =>
                    new Int32Rect(index % ShipColumns * ShipWidth, index / ShipColumns * ShipHeight, ShipWidth, ShipHeight))).ToList(),
            OwnFlag = Tint(flag, Color.FromRgb(0, 0, 0xFF)),
            RivalFlag = flag,
            PirateFlag = Tint(flag, Colors.Black),
            Goods = Cut(goods, GoodCount, index => new Int32Rect(index % GoodColumns * GoodSize, index / GoodColumns * GoodSize, GoodSize, GoodSize)),
            Portraits = PortraitPaths.Select(path => MakeTransparent(Decode(path))).ToList()
        };

        BitmapSource? Decode(string path) => GameImages.Decode(files, path);
    }

    /// <summary>Bild aus den gelesenen Dateien; null, wenn es fehlt oder ein unbekanntes Format hat.</summary>
    public static BitmapSource? Decode(IReadOnlyDictionary<string, byte[]> files, string path)
    {
        if (!files.TryGetValue(path, out byte[]? data))
            return null;
        try
        {
            return path.EndsWith(".tga", StringComparison.OrdinalIgnoreCase) ? DecodeTga(data) : DecodeBitmap(data);
        }
        catch (Exception exception) when (exception is NotSupportedException or FileFormatException or ArgumentException or OverflowException)
        {
            return null;
        }
    }

    private static BitmapSource DecodeBitmap(byte[] data)
    {
        using var stream = new MemoryStream(data);
        BitmapSource image = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        // Einheitliche Auflösung; die Dateien nennen verschiedene Werte.
        var converted = new FormatConvertedBitmap(image, PixelFormats.Bgr32, null, 0);
        int stride = converted.PixelWidth * 4;
        var pixels = new byte[stride * converted.PixelHeight];
        converted.CopyPixels(pixels, stride, 0);
        return Create(converted.PixelWidth, converted.PixelHeight, PixelFormats.Bgr32, pixels);
    }

    /// <summary>Unkomprimiertes TGA mit 32 Bit je Bildpunkt; andere kommen bei diesen Symbolen nicht vor.</summary>
    private static BitmapSource? DecodeTga(byte[] data)
    {
        const int headerSize = 18;
        if (data.Length < headerSize || data[2] != 2 || data[16] != 32)
            return null;
        int width = BitConverter.ToUInt16(data, 12), height = BitConverter.ToUInt16(data, 14), stride = width * 4, start = headerSize + data[0];
        if (width == 0 || height == 0 || data.Length < start + stride * height)
            return null;
        bool isTopDown = (data[17] & 0x20) != 0;
        var pixels = new byte[stride * height];
        for (int row = 0; row < height; row++)
            Array.Copy(data, start + stride * (isTopDown ? row : height - 1 - row), pixels, stride * row, stride);
        return Create(width, height, PixelFormats.Bgra32, pixels);
    }

    private static BitmapSource? CreateMatrix(byte[] matrix)
    {
        if (matrix.Length < 4)
            return null;
        int width = BitConverter.ToUInt16(matrix, 0), height = BitConverter.ToUInt16(matrix, 2);
        if (width == 0 || height == 0 || matrix.Length < 4 + width * height)
            return null;

        var pixels = new byte[width * height];
        for (int index = 0; index < pixels.Length; index++)
            pixels[index] = (byte)(matrix[4 + index] == 0 ? 0 : 1);
        BitmapSource image = BitmapSource.Create(width, height, 96, 96, PixelFormats.Indexed8, new BitmapPalette(new[] { Water, Land }), pixels, width);
        image.Freeze();
        return image;
    }

    private static List<BitmapSource> Cut(BitmapSource? sheet, int count, Func<int, Int32Rect> area)
    {
        var parts = new List<BitmapSource>();
        for (int index = 0; sheet is not null && index < count; index++)
        {
            Int32Rect part = area(index);
            if (part.X + part.Width > sheet.PixelWidth || part.Y + part.Height > sheet.PixelHeight)
                return new List<BitmapSource>();
            var image = new CroppedBitmap(sheet, part);
            image.Freeze();
            parts.Add(image);
        }

        return parts;
    }

    /// <summary>Das reine Magenta außerhalb des Bilderrahmens steht im Spiel für „durchsichtig“.</summary>
    private static BitmapSource? MakeTransparent(BitmapSource? image)
    {
        if (image is null)
            return null;
        int stride = image.PixelWidth * 4;
        var pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        for (int index = 0; index < pixels.Length; index += 4)
            pixels[index + 3] = (byte)(pixels[index] == 0xFF && pixels[index + 1] == 0 && pixels[index + 2] == 0xFF ? 0 : 0xFF);
        return Create(image.PixelWidth, image.PixelHeight, PixelFormats.Bgra32, pixels);
    }

    /// <summary>Färbt das weiße Wappen ein, wie es das Spiel beim Zeichnen macht.</summary>
    private static BitmapSource? Tint(BitmapSource? image, Color color)
    {
        if (image is null)
            return null;
        int stride = image.PixelWidth * 4;
        var pixels = new byte[stride * image.PixelHeight];
        image.CopyPixels(pixels, stride, 0);
        for (int index = 0; index < pixels.Length; index += 4)
        {
            pixels[index] = (byte)(pixels[index] * color.B / 255);
            pixels[index + 1] = (byte)(pixels[index + 1] * color.G / 255);
            pixels[index + 2] = (byte)(pixels[index + 2] * color.R / 255);
        }

        return Create(image.PixelWidth, image.PixelHeight, PixelFormats.Bgra32, pixels);
    }

    private static BitmapSource Create(int width, int height, PixelFormat format, byte[] pixels)
    {
        BitmapSource image = BitmapSource.Create(width, height, 96, 96, format, null, pixels, width * 4);
        image.Freeze();
        return image;
    }
}
