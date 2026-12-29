using System.Globalization;
using System.IO;
using System.Text;

namespace Diagnostic;

/// <summary>Ein Eintrag des Feldkatalogs (Aufbau: Kopf von GameFields.txt).</summary>
public sealed record GameField(
    int Offset, string Type, int Count, string Series, int SeriesStep, string Kind, char State, string Name, string Note)
{
    public bool IsNested => Type.StartsWith('@');

    public int ElementSize => Type switch
    {
        "u8" or "i8" or "roh" or "text" or "block" => 1,
        "u16" or "i16" => 2,
        "u32" or "i32" or "f32" => 4,
        "@brief." => 8,
        "@termin." => 16,
        _ when IsNested && GameFieldCatalog.Records.TryGetValue(Type[1..], out GameRecordType? nested) => nested.Size,
        _ => 0
    };

    public int Size => ElementSize * Count;

    /// <summary>Namen einer Aufzählung „0=…,1=…“.</summary>
    public IEnumerable<string> EnumNames => Kind.Contains('=') ? Kind.Split(',').Select(part => part[(part.IndexOf('=') + 1)..]) : Enumerable.Empty<string>();
}

public sealed record GameRecordType(string Key, string Title, int Size, IReadOnlyList<GameField> Fields);

/// <summary>Beschreibung jedes Bytes der Spieldaten, eingelesen aus der eingebetteten Datei GameFields.txt.</summary>
public static class GameFieldCatalog
{
    private static readonly Lazy<IReadOnlyDictionary<string, GameRecordType>> LazyRecords = new(Load);

    public static IReadOnlyDictionary<string, GameRecordType> Records => LazyRecords.Value;

    /// <summary>Datensatz zu einer Art, z. B. „termin.“ und 0x32; unbekannte Arten liefern den allgemeinen Eintrag.</summary>
    public static GameRecordType GetVariant(string prefix, int variant) =>
        Records.TryGetValue($"{prefix}{variant:X2}", out GameRecordType? record) ? record : Records[$"{prefix}*"];

    public static string GetStateText(char state) => state switch
    {
        'g' => L.T("geprüft"),
        'c' => L.T("aus dem Spielcode"),
        'v' => L.T("vermutet"),
        'o' => L.T("Bedeutung offen"),
        _ => L.T("ungenutzt")
    };

    /// <summary>Lücken, Überschneidungen und unbekannte Typen; leer, wenn jedes Byte genau einmal beschrieben ist.</summary>
    public static IReadOnlyList<string> FindErrors()
    {
        var errors = new List<string>();
        foreach (GameRecordType record in Records.Values)
        {
            int position = 0;
            foreach (GameField field in record.Fields)
            {
                if (field.ElementSize == 0)
                    errors.Add(L.F($"{record.Key} +0x{field.Offset:X}: unbekannter Typ {field.Type}"));
                if (field.Offset != position)
                    errors.Add(L.F($"{record.Key} +0x{field.Offset:X} ({field.Name}): erwartet +0x{position:X}"));
                if (!"gcvo-".Contains(field.State))
                    errors.Add(L.F($"{record.Key} +0x{field.Offset:X}: unbekannter Stand {field.State}"));
                position = field.Offset + field.Size;
            }

            if (position != record.Size)
                errors.Add(L.F($"{record.Key}: endet bei 0x{position:X} statt 0x{record.Size:X}"));
        }

        return errors;
    }

    /// <summary>Bytes je Stand (g, c, v, o, -) über alle Datensatzarten.</summary>
    public static IReadOnlyDictionary<char, int> CountBytes() => Records.Values
        .SelectMany(record => record.Fields)
        .Where(field => !field.IsNested)
        .GroupBy(field => field.State)
        .ToDictionary(group => group.Key, group => group.Sum(field => field.Size));

    private static IReadOnlyDictionary<string, GameRecordType> Load()
    {
        using Stream stream = typeof(GameFieldCatalog).Assembly.GetManifestResourceStream("GameFields.txt")
            ?? throw new InvalidOperationException(L.T("Der Feldkatalog GameFields.txt fehlt im Programm."));
        using var reader = new StreamReader(stream, Encoding.UTF8);
        var records = new Dictionary<string, GameRecordType>();
        List<GameField>? fields = null;
        while (reader.ReadLine() is string line)
        {
            if (line.Length == 0 || line[0] == '#')
                continue;

            if (line[0] == '[')
            {
                string[] head = line.Trim('[', ']').Split('|');
                fields = new List<GameField>();
                records.Add(head[0], new GameRecordType(head[0], L.T(head[1]), ParseSize(head[2]), fields));
                continue;
            }

            string[] parts = line.Split(';', 7);
            string[] type = parts[1].Split('*');
            string[] series = parts[2].Split(':');
            fields!.Add(new GameField(
                int.Parse(parts[0], NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                type[0],
                type.Length > 1 ? int.Parse(type[1], CultureInfo.InvariantCulture) : 1,
                series[0],
                series.Length > 1 ? int.Parse(series[1], CultureInfo.InvariantCulture) : 1,
                parts[3], parts[4][0], L.T(parts[5]), L.T(parts[6])));
        }

        return records;

        static int ParseSize(string text) => text.StartsWith("0x")
            ? int.Parse(text[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture)
            : int.Parse(text, CultureInfo.InvariantCulture);
    }
}

/// <summary>Namen aus dem laufenden Spiel, mit denen Nummern lesbar werden; null = Nummer ungültig.</summary>
public sealed class RawDataNames
{
    public Func<int, string?> Town { get; init; } = _ => null;
    public Func<int, string?> Merchant { get; init; } = _ => null;
    public Func<int, string?> Ship { get; init; } = _ => null;
    public Func<int, string?> Person { get; init; } = _ => null;
    public Func<int, string?> Office { get; init; } = _ => null;
    public Func<int, string?> OfficeTown { get; init; } = _ => null;
    public Func<int, string?> FirstName { get; init; } = _ => null;
    public Func<int, string?> FamilyName { get; init; } = _ => null;
    public Func<int, string?> ShipName { get; init; } = _ => null;
}

public sealed record RawFieldValue(int Offset, string Name, string Value, string Raw, char State, string Note);

/// <summary>Zerlegt einen Datensatz nach dem Feldkatalog in lesbare Einzelwerte.</summary>
public static class GameFieldFormatter
{
    private const int RawBytesPerRow = 16;

    private static readonly string[] Months =
    {
        L.T("Januar"), L.T("Februar"), L.T("März"), L.T("April"), L.T("Mai"), L.T("Juni"), L.T("Juli"), L.T("August"), L.T("September"), L.T("Oktober"), L.T("November"), L.T("Dezember")
    };
    private static readonly string[] CitizenNames = { L.T("Reiche"), L.T("Wohlhabende"), L.T("Arme"), L.T("Bettler") };
    private static readonly string[] ShipWeaponNames = { L.T("Kleine Blide"), L.T("Kleines Werk"), L.T("Große Blide"), L.T("Großes Werk"), L.T("Bombarde"), L.T("Kanone") };
    private static readonly string[] WeaponSlotNames = ShipWeaponNames.Append(L.T("zweiter Platz einer großen Waffe")).Append(L.T("gesperrt")).ToArray();
    private static readonly string[] ShipTypeNames = { L.T("Schnigge"), L.T("Kraier"), L.T("Kogge"), L.T("Holk") };
    private static readonly string[] AttackerNames = { L.T("Fußsoldaten"), L.T("Bogenschützen"), L.T("Armbrustschützen"), L.T("Musketenschützen"), L.T("Geschütze") };
    private static readonly string[] LevelNames = { L.T("niedrig"), L.T("normal"), L.T("hoch") };
    private static readonly string[] BusinessNames =
    {
        L.T("Miliz"), L.T("Werft"), L.T("Bauhof"), L.T("Waffenschmiede"), L.T("Jagdhütte"), L.T("Fischer"), L.T("Brauhaus"), L.T("Werkstatt"), L.T("Imker"), L.T("Getreidehof"),
        L.T("Viehzucht"), L.T("Sägewerk"), L.T("Weberei"), L.T("Salzsiede"), L.T("Eisenschmelze"), L.T("Schafzucht"), L.T("Weingut"), L.T("Töpferei"), L.T("Ziegelei"), L.T("Pechkocher"), L.T("Hanfanbau")
    };
    private static readonly Dictionary<int, string> BuildingNames = new()
    {
        [0x1E] = L.T("Lagerhaus"), [0x1F] = L.T("Kirche"), [0x20] = L.T("Rathaus"), [0x22] = L.T("Gildenhaus"), [0x26] = L.T("Badhaus"), [0x27] = L.T("Überlandhandel"),
        [0x28] = L.T("Brunnen"), [0x29] = L.T("Spital"), [0x2A] = L.T("Münze"), [0x2B] = L.T("Schule"), [0x2C] = L.T("Kapelle"), [0x2D] = L.T("Denkmal"),
        [0x30] = L.T("Hafenturm mit Bombarde"), [0x31] = L.T("Hafenturm mit Kanone"), [0x32] = L.T("Torgeschütz (Bombarde)"), [0x33] = L.T("Torgeschütz (Kanone)"),
        [0x34] = L.T("Pechnase"), [0x35] = L.T("Pechnase"), [0x36] = L.T("Stadtmauer"), [0x37] = L.T("Stadtmauer"), [0x38] = L.T("Stadtmauer")
    };

    public static List<RawFieldValue> Expand(GameRecordType record, ReadOnlySpan<byte> data, RawDataNames names)
    {
        var values = new List<RawFieldValue>();
        Append(values, record, data, names, 0, string.Empty);
        return values;
    }

    /// <summary>Artname eines Termins oder Briefs, z. B. „Kredit“.</summary>
    public static string GetVariantTitle(string prefix, int variant) =>
        GameFieldCatalog.Records.TryGetValue($"{prefix}{variant:X2}", out GameRecordType? record) ? record.Title : L.F($"Art 0x{variant:X2}");

    public static string GetBuildingName(int type) => (type & 0x7F) switch
    {
        int business when business < BusinessNames.Length => BusinessNames[business],
        >= 0x15 and <= 0x17 => L.T("Haus für Reiche"),
        >= 0x18 and <= 0x1A => L.T("Haus für Wohlhabende"),
        >= 0x1B and <= 0x1D => L.T("Haus für Arme"),
        int other => BuildingNames.GetValueOrDefault(other, L.F($"Art 0x{other:X2}"))
    };

    public static string GetBusinessName(int type) => type < BusinessNames.Length ? BusinessNames[type] : L.F($"Art 0x{type:X2}");

    private static void Append(
        List<RawFieldValue> values, GameRecordType record, ReadOnlySpan<byte> data, RawDataNames names, int baseOffset, string prefix)
    {
        foreach (GameField field in record.Fields)
        {
            if (field.Offset + field.Size > data.Length)
                return;

            ReadOnlySpan<byte> fieldData = data.Slice(field.Offset, field.Size);
            if (field.Type == "block")
            {
                // Umfangreiche Bereiche ohne Aussagewert stehen in einer einzigen Zeile.
                int used = 0;
                foreach (byte value in fieldData)
                    used += value == 0 ? 0 : 1;
                values.Add(new RawFieldValue(baseOffset + field.Offset, prefix + field.Name,
                    used == 0 ? L.T("leer") : L.F($"{field.Size.ToString("N0", CultureInfo.CurrentCulture)} Byte"), used == 0 ? "0" : string.Empty, field.State, field.Note));
                continue;
            }

            if (field.Type is "roh" or "text")
            {
                AppendBytes(values, field, fieldData, baseOffset, prefix);
                continue;
            }

            for (int element = 0; element < field.Count; element++)
            {
                ReadOnlySpan<byte> bytes = fieldData.Slice(element * field.ElementSize, field.ElementSize);
                string? series = field.Series.Length == 0 ? null : GetSeriesName(field, element, names);
                int offset = baseOffset + field.Offset + element * field.ElementSize;
                if (field.IsNested)
                {
                    // Termine und Briefe: Die Art davor bestimmt den Aufbau des Inhalts.
                    if (field.Type.EndsWith('.'))
                        Append(values, GameFieldCatalog.GetVariant(field.Type[1..], field.Type == "@termin." ? data[6] : data[4]), bytes, names, offset, prefix);
                    else
                        Append(values, GameFieldCatalog.Records[field.Type[1..]], bytes, names, offset, $"{prefix}{Join(field.Name, series)}: ");
                    continue;
                }

                double number = ReadNumber(field.Type, bytes);
                values.Add(new RawFieldValue(
                    offset,
                    prefix + Join(field.Name, series),
                    FormatValue(field, element, number, names),
                    field.Type == "f32" ? BitConverter.ToUInt32(bytes).ToString("X8") : ((uint)(long)number).ToString("X8")[^(field.ElementSize * 2)..],
                    field.State,
                    field.Note));
            }
        }
    }

    private static string Join(string name, string? series) => series is null ? name : $"{name} ({series})";

    private static void AppendBytes(List<RawFieldValue> values, GameField field, ReadOnlySpan<byte> data, int baseOffset, string prefix)
    {
        if (field.Type == "text")
        {
            int end = data.IndexOf((byte)0);
            values.Add(new RawFieldValue(
                baseOffset + field.Offset, prefix + field.Name, Encoding.Latin1.GetString(end < 0 ? data : data[..end]),
                Convert.ToHexString(data), field.State, field.Note));
            return;
        }

        for (int start = 0; start < data.Length; start += RawBytesPerRow)
        {
            ReadOnlySpan<byte> row = data.Slice(start, Math.Min(RawBytesPerRow, data.Length - start));
            string name = data.Length <= RawBytesPerRow ? field.Name : L.F($"{field.Name} (Byte {start} bis {start + row.Length - 1})");
            values.Add(new RawFieldValue(
                baseOffset + field.Offset + start, prefix + name,
                row.IndexOfAnyExcept((byte)0) < 0 ? "0" : string.Join(' ', row.ToArray().Select(value => value.ToString("X2"))),
                Convert.ToHexString(row), field.State, field.Note));
        }
    }

    // Ohne die Umwandlung in der ersten Zeile rechnet der Ausdruck in float und rundet große Zahlen.
    private static double ReadNumber(string type, ReadOnlySpan<byte> bytes) => type switch
    {
        "u8" => (double)bytes[0],
        "i8" => (sbyte)bytes[0],
        "u16" => BitConverter.ToUInt16(bytes),
        "i16" => BitConverter.ToInt16(bytes),
        "u32" => BitConverter.ToUInt32(bytes),
        "i32" => BitConverter.ToInt32(bytes),
        _ => BitConverter.ToSingle(bytes)
    };

    private static string GetSeriesName(GameField field, int element, RawDataNames names)
    {
        int index = element / field.SeriesStep;
        string name = field.Series switch
        {
            "ware" => Pick(GameDefinitions.Goods.Select(good => good.NameDe).ToArray(), index),
            "stadt" => names.Town(index) ?? L.F($"Platz {index}"),
            "gruppe" or "einwohner" => Pick(CitizenNames, index),
            "schiffswaffe" => Pick(ShipWeaponNames, index),
            "schiffstyp" => Pick(ShipTypeNames, index),
            "truppe" => Pick(GarrisonInfo.Names, index),
            "angreifer" => Pick(AttackerNames, index),
            "betriebsart" => GetBusinessName(index),
            "tag" => L.F($"Tag {index + 1}"),
            "punktnr" => $"{index / 2 + 1}, {(index % 2 == 0 ? "x" : "y")}",
            _ => $"{index + 1}"
        };
        return field.SeriesStep == 1 ? name : $"{name}, {element % field.SeriesStep + 1}";
    }

    private static string Pick(string[] names, int index) => index < names.Length ? names[index] : $"{index}";

    private static string FormatValue(GameField field, int element, double number, RawDataNames names)
    {
        if (field.Type == "f32")
            return double.IsFinite(number) ? number.ToString("#,0.###", CultureInfo.CurrentCulture) : "—";

        long value = (long)number;
        int id = (int)Math.Clamp(value, 0, int.MaxValue);
        bool isNone = field.ElementSize switch { 1 => value is 0xFF or -1, 2 => value is 0xFFFF or -1, _ => value is 0xFFFFFFFF };
        if (field.Kind.Contains('='))
            return field.Kind.Split(',').Select(part => part.Split('=')).Where(part => part[0] == value.ToString(CultureInfo.InvariantCulture))
                .Select(part => L.T(part[1])).FirstOrDefault(value.ToString("N0", CultureInfo.CurrentCulture));

        if (field.Kind.StartsWith("von:"))
            return FormatRange(value, field.Kind.Split(':'));

        return field.Kind switch
        {
            "hex" => $"0x{((uint)value).ToString("X8")[^(field.ElementSize * 2)..]}",
            "jahr" => value.ToString(CultureInfo.InvariantCulture),
            "monatjahr" => $"{Months[id % 12]} {id / 12}",
            "zeiger" => value == 0 ? "—" : $"0x{value:X8}",
            "bits" => value == 0 ? L.T("keine") : L.T("Bit ") + string.Join(", ", Enumerable.Range(0, 32).Where(bit => (value >> bit & 1) != 0)),
            "menge" => FormatAmount(value, element / field.SeriesStep),
            "fass" => L.F($"{(value / 200.0).ToString("#,0.##", CultureInfo.CurrentCulture)} Fass"),
            "effizienz" => $"{(value / 10.24).ToString("#,0.#", CultureInfo.CurrentCulture)} %",
            "fest8" => (value / 256.0).ToString("#,0.##", CultureInfo.CurrentCulture),
            "fest16" => (value / 65536.0).ToString("#,0.##", CultureInfo.CurrentCulture),
            "fest16p" => $"{(value / 655.36).ToString("#,0.#", CultureInfo.CurrentCulture)} %",
            "punkte" => L.F($"{(value / 50.0).ToString("0.##", CultureInfo.CurrentCulture)} (Punkte: {value})"),
            "zeit" => value == 0 || isNone ? "—" : GameTime.FormatDate((uint)value),
            "tagzahl" => value <= 0 || isNone ? "—" : GameTime.FormatDate((uint)value * GameTime.UnitsPerDay),
            "monat" => Pick(Months, id),
            "monat1" => value == 0 ? "—" : Pick(Months, id - 1),
            "briefmonat" => Pick(Months, id & 0x7F) + ((value & 0x80) != 0 ? L.T(" (ungelesen)") : string.Empty),
            "stadt" => names.Town(id) ?? (isNone ? "—" : $"{value}"),
            "stadtid" => GameDefinitions.TownNamesDe.GetValueOrDefault((TownId)(byte)id, isNone ? "—" : $"{value}"),
            "ware" => isNone ? "—" : Pick(GameDefinitions.Goods.Select(good => good.NameDe).ToArray(), id),
            "haendler" => names.Merchant(id) ?? (isNone ? "—" : $"{value}"),
            // Menschliche Bewerber tragen die Händlernummer mit gesetztem Bit 7.
            "bewerber" => names.Merchant(id & 0x7F) ?? (isNone ? "—" : $"{value}"),
            "schiff" => names.Ship(id) ?? (isNone ? "—" : $"{value}"),
            "person" => names.Person(id) ?? (isNone ? "—" : $"{value}"),
            "kontor" => names.Office(id) ?? (isNone ? "—" : $"{value}"),
            "kontorstadt" => names.OfficeTown(id) ?? (isNone ? "—" : $"{value}"),
            "stadtbits" => value == 0 ? L.T("keine") : string.Join(", ", Enumerable.Range(0, 32).Where(bit => (value >> bit & 1) != 0).Select(bit => names.Town(bit) ?? L.F($"Platz {bit}"))),
            "auftrag" => MissionNames.GetTitle(id),
            "konvoi" or "betrieb" or "termin" or "brief" or "gebliste" or "geb" => isNone ? "—" : L.F($"Nr. {value}"),
            "schiffsname" => (names.ShipName(id & 0x7FFF) ?? $"{value}") + ((id & 0x8000) != 0 ? L.T(" (Konvoi)") : string.Empty),
            "vorname" => isNone ? "—" : names.FirstName(id & 0xFF) ?? $"{value}",
            "nachname" => isNone ? "—" : names.FamilyName(id) ?? $"{value}",
            "betriebsware" => ImportInfo.GetGood(id) is GoodId good ? GameDefinitions.Goods[(int)good].NameDe : $"{value}",
            "schiffstyp" => Pick(ShipTypeNames, id),
            "schiffsstatus" => GameDefinitions.FormatShipStatus((ushort)id),
            "waffenplatz" => isNone ? L.T("leer") : Pick(WeaponSlotNames, id),
            "betriebsart" => GetBusinessName(id),
            "gebaeudeart" => GetBuildingName(id),
            "terminart" => GetVariantTitle("termin.", id),
            "briefart" => GetVariantTitle("brief.", id),
            "geschlecht" => value == 1 ? L.T("männlich") : L.T("weiblich"),
            "rang" => isNone ? "—" : MerchantRank.GetName((byte)Math.Min(id, 0xFF)),
            "stufe" => Pick(LevelNames, id),
            "jein" => value == 0 ? L.T("nein") : L.T("ja"),
            _ => value.ToString("N0", CultureInfo.CurrentCulture)
        };
    }

    /// <summary>„12 (von 20)“, bei Werten beiderseits der Null „98 (−30.000 bis 30.000)“.</summary>
    private static string FormatRange(long value, string[] kind)
    {
        int lowest = int.Parse(kind[1], CultureInfo.InvariantCulture), highest = int.Parse(kind[2], CultureInfo.InvariantCulture);
        string Format(long number) => number.ToString("N0", CultureInfo.CurrentCulture);
        return lowest == 0 ? L.F($"{Format(value)} (von {Format(highest)})") : L.F($"{Format(value)} ({Format(lowest)} bis {Format(highest)})");
    }

    private static string FormatAmount(long value, int good)
    {
        if (good >= GameDefinitions.Goods.Length)
            return value.ToString("N0", CultureInfo.CurrentCulture);
        GoodInfo info = GameDefinitions.Goods[good];
        return $"{(value / (double)info.ScalingFactor).ToString("#,0.##", CultureInfo.CurrentCulture)} {info.Unit}";
    }
}
