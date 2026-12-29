using System.Globalization;
using System.IO;
using System.Text;
using Diagnostic;

namespace DataExport;

public static class CsvExporter
{
    private const int TownHeaderRow = 0;
    private const int FirstTownColumn = 3;
    private const int TownColumnCount = 40;
    private const int SeasonColumn = FirstTownColumn + TownColumnCount;
    private const int FirstHubAssignmentRow = 53;

    private static readonly (GoodId Id, string RowKey, string RowLabel)[] ProductionRows =
    {
        (GoodId.Beer, "Beer", "Bier"),
        (GoodId.Bricks, "Bricks", "Ziegel"),
        (GoodId.Cloth, "Cloth", "Tuch"),
        (GoodId.Fish, "Fish", "Fisch"),
        (GoodId.Grain, "Grain", "Getreide"),
        (GoodId.Hemp, "Hemp", "Hanf"),
        (GoodId.Honey, "Honey", "Honig"),
        (GoodId.IronGoods, "IronGoods", "Eisenwaren"),
        (GoodId.Leather, "Leather", "Leder"),
        (GoodId.Meat, "Meat", "Fleisch"),
        (GoodId.PigIron, "PigIron", "Eisenerz"),
        (GoodId.Pitch, "Pitch", "Pech"),
        (GoodId.Pottery, "Pottery", "Keramik"),
        (GoodId.Salt, "Salt", "Salz"),
        (GoodId.Skins, "Skins", "Felle"),
        (GoodId.Spices, "Spices", "Gewuerze"),
        (GoodId.Timber, "Timber", "Holz"),
        (GoodId.WhaleOil, "WhaleOil", "Tran"),
        (GoodId.Wine, "Wine", "Wein"),
        (GoodId.Wool, "Wool", "Wolle")
    };

    private static readonly (BusinessId Id, string RowKey, string RowLabel, int EmployeesPerBusiness)[] BusinessRows =
    {
        (BusinessId.Apiary, "Apiary", "Imkerei", 30),
        (BusinessId.Brewery, "Brewery", "Brauerei", 30),
        (BusinessId.Brickworks, "Brickworks", "Ziegelei", 15),
        (BusinessId.CattleFarm, "FarCattle", "Viehzucht", 30),
        (BusinessId.GrainFarm, "FarmGrain", "Getreidehof", 30),
        (BusinessId.HempFarm, "FarmHemp", "Hanfhof", 30),
        (BusinessId.SheepFarm, "FarmSheep", "Schafzucht", 30),
        (BusinessId.FishermansHouse, "FishermansHouse", "Fischer", 30),
        (BusinessId.HuntingLodge, "HuntingLodge", "Jadghuette", 30),
        (BusinessId.Ironsmelter, "IronSmelter", "Eisenschmelze", 30),
        (BusinessId.Pitchmaker, "Pitchmaker", "Pechkocher", 15),
        (BusinessId.Pottery, "Pottery", "Toepferei", 30),
        (BusinessId.Saltery, "Saltworks", "Salzsiede", 30),
        (BusinessId.Sawmill, "SawMill", "Saegewerk", 30),
        (BusinessId.Vineyard, "Vineyard", "Weingut", 30),
        (BusinessId.WeavingMill, "WeavingMill", "Weberei", 30),
        (BusinessId.Workshop, "Workshop", "Werkstatt", 30)
    };

    public static void Export(
        string templatePath,
        string outputPath,
        IReadOnlyList<TownSnapshot> towns,
        byte month,
        IReadOnlyDictionary<TownId, bool>? hubFlags = null,
        IReadOnlyDictionary<TownId, TownId>? assignedHubs = null)
    {
        if (month is < 1 or > 12)
            throw new ArgumentOutOfRangeException(nameof(month), "Der Spielmonat muss zwischen 1 und 12 liegen.");

        string[] lines = File.ReadAllLines(templatePath, Encoding.UTF8);
        if (lines.Length < 94)
            throw new InvalidDataException("Die CSV-Vorlage enthält nicht alle benötigten Zeilen.");

        string[][] rows = lines.Select(line => line.Split('\t')).ToArray();
        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i].Length <= SeasonColumn)
                Array.Resize(ref rows[i], SeasonColumn + 1);
        }

        var townsById = new Dictionary<int, TownSnapshot>();
        foreach (TownSnapshot town in towns)
        {
            int id = (int)town.Id;
            if (id is >= 0 and < TownColumnCount)
                townsById[id] = town;
        }

        int[] townIdsByColumn = new int[TownColumnCount];
        for (int i = 0; i < TownColumnCount; i++)
        {
            string value = rows[TownHeaderRow][FirstTownColumn + i];
            if (!int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int townId)
                || townId is < 0 or >= TownColumnCount)
            {
                throw new InvalidDataException($"Ungültige Stadt-ID in der Kopfzeile, Spalte {FirstTownColumn + i + 1}.");
            }

            townIdsByColumn[i] = townId;
        }

        int mapRow = FindRow(rows, "isOnMap");
        int hubRow = FindRow(rows, "isHub");
        int richRow = FindRow(rows, "Rich");
        int wealthyRow = FindRow(rows, "Wealthy");
        int poorRow = FindRow(rows, "Poor");
        int beggarsRow = FindRow(rows, "Beggars");
        int[] productionRowIndexes = ProductionRows.Select(row => FindRow(rows, row.RowKey, row.RowLabel)).ToArray();
        int[] businessRowIndexes = BusinessRows.Select(row => FindRow(rows, row.RowKey, row.RowLabel)).ToArray();
        int winterRow = FindRow(rows, "Winter");
        int otherSeasonsRow = FindRow(rows, "Spring/Summer/Autumn");

        Dictionary<TownId, int>? hubAssignmentRows = null;
        if (assignedHubs is not null)
        {
            hubAssignmentRows = new Dictionary<TownId, int>(TownColumnCount);
            foreach (TownId id in Enum.GetValues<TownId>())
            {
                if (id == TownId.Unknown)
                    continue;
                hubAssignmentRows[id] = FindRowFrom(rows, id.ToString(), FirstHubAssignmentRow);
            }
        }

        // Lösche nur die Datenzeilen, nicht die Header-Zeilen (z.B. Town,french)
        var dataRows = new HashSet<int> { mapRow, richRow, wealthyRow, poorRow, beggarsRow }
            .Concat(productionRowIndexes)
            .Concat(businessRowIndexes)
            .Concat(new[] { winterRow, otherSeasonsRow })
            .ToHashSet();

        if (hubFlags is not null)
            dataRows.Add(hubRow);
        if (hubAssignmentRows is not null)
            dataRows.UnionWith(hubAssignmentRows.Values);

        foreach (int rowIndex in dataRows)
        {
            for (int column = FirstTownColumn; column <= SeasonColumn; column++)
                rows[rowIndex][column] = string.Empty;
        }

        for (int i = 0; i < townIdsByColumn.Length; i++)
        {
            int townId = townIdsByColumn[i];
            int column = FirstTownColumn + i;
            if (!townsById.TryGetValue(townId, out TownSnapshot? town))
            {
                continue;
            }

            if (town.BusinessSeasonEmployees is null)
                throw new InvalidDataException($"Die Betriebsmitarbeiter konnten für {town.NameDe} nicht gelesen werden: {town.BusinessDataError ?? "unbekannter Lesefehler"}");

            rows[mapRow][column] = "x";
            if (hubFlags is not null && hubFlags.TryGetValue(town.Id, out bool isHub) && isHub)
                rows[hubRow][column] = "x";
            if (hubAssignmentRows is not null
                && assignedHubs!.TryGetValue(town.Id, out TownId assignedHub)
                && hubAssignmentRows.TryGetValue(assignedHub, out int assignedHubRow))
            {
                rows[assignedHubRow][column] = "x";
            }
            rows[richRow][column] = Format(town.CitizensRich);
            rows[wealthyRow][column] = Format(town.CitizensWealthy);
            rows[poorRow][column] = Format(town.CitizensPoor);
            rows[beggarsRow][column] = Format(town.CitizensBeggar);

            for (int wareIndex = 0; wareIndex < ProductionRows.Length; wareIndex++)
            {
                rows[productionRowIndexes[wareIndex]][column] =
                    town.GetWareProductionMarker(ProductionRows[wareIndex].Id);
            }

            for (int businessIndex = 0; businessIndex < BusinessRows.Length; businessIndex++)
            {
                var business = BusinessRows[businessIndex];
                int type = (int)business.Id;
                if (type >= town.BusinessSeasonEmployees.Length
                    || town.BusinessSeasonEmployees[type].Length < 2)
                    throw new InvalidDataException($"Für {town.NameDe} fehlen Betriebsmitarbeiterdaten für Typ {business.Id}.");

                decimal businesses = (decimal)town.BusinessSeasonEmployees[type][1] / business.EmployeesPerBusiness;
                rows[businessRowIndexes[businessIndex]][column] =
                    Format(businesses);
            }

        }

        int activeSeasonRow = month is 12 or <= 2 ? winterRow : otherSeasonsRow;
        rows[activeSeasonRow][SeasonColumn] = "x";

        File.WriteAllLines(outputPath, rows.Select(row => string.Join('\t', row)), new UTF8Encoding(true));
    }

    private static int FindRow(string[][] rows, string key) => FindRowFrom(rows, key, 0);

    private static int FindRowFrom(string[][] rows, string key, int startRow)
    {
        for (int i = startRow; i < rows.Length; i++)
        {
            if (rows[i].Length > 0 && string.Equals(rows[i][0].Trim(), key, StringComparison.Ordinal))
                return i;
        }

        throw new InvalidDataException($"Die CSV-Vorlage enthält keine Zeile mit dem Schlüssel '{key}'.");
    }

    private static int FindRow(string[][] rows, string key, string label)
    {
        for (int i = 0; i < rows.Length; i++)
        {
            if (rows[i].Length > 1
                && string.Equals(rows[i][0].Trim(), key, StringComparison.Ordinal)
                && string.Equals(rows[i][1].Trim(), label, StringComparison.Ordinal))
            {
                return i;
            }
        }

        throw new InvalidDataException($"Die CSV-Vorlage enthält keine Zeile mit dem Schlüssel '{key}' und der Bezeichnung '{label}'.");
    }

    private static string Format(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string Format(decimal value) => value.ToString("0.######", CultureInfo.InvariantCulture);
}
