using System.IO;
using System.Text;
using Diagnostic;

namespace P3Tool.Calculation;

/// <summary>Werte einer Stadt an einem Tag, für die das Spiel keinen Verlauf führt.</summary>
public sealed record TownRecord(byte TownId)
{
    public const int GoodCount = 20;

    public int? Treasury { get; init; }
    public float? Reputation { get; init; }
    public int Garrison { get; init; }

    /// <summary>Belegte Wohnplätze in Prozent für Reiche, Wohlhabende und Arme; 0 = kein Wohnhaus.</summary>
    public int[] Occupancy { get; init; } = new int[3];
    public int PrinceFavor { get; init; }
    public uint Conditions { get; init; }

    /// <summary>Preise je Ware; 0 = kein Preis.</summary>
    public int[] BuyPrices { get; init; } = new int[GoodCount];
    public int[] SellPrices { get; init; } = new int[GoodCount];

    /// <summary>Bestand im eigenen Kontor als Rohwert je Ware; null ohne eigenes Kontor oder bei Tagen aus der Zeit vor dieser Angabe.</summary>
    public int[]? OfficeStock { get; init; }
}

/// <summary>Von P3Tool aufgezeichneter Tag.</summary>
public sealed record DailyRecord(uint TimeRaw, IReadOnlyList<TownRecord> Towns)
{
    public uint Day => TimeRaw / GameTime.UnitsPerDay;
    public TownRecord? GetTown(int townId) => Towns.FirstOrDefault(town => town.TownId == townId);

    public static DailyRecord Create(uint time, IReadOnlyList<TownSnapshot> towns, WorldInfo world) => new(time, towns.Select(town =>
    {
        TownDetails? details = world.GetTown(town.ArrayIndex);
        float[]? reputation = world.PlayerStanding?.Reputation;
        bool hasOffice = world.PlayerOffices?.Any(office => office.Town == town.NameDe) == true;
        return new TownRecord((byte)town.Id)
        {
            Treasury = town.Treasury,
            Reputation = reputation is not null && town.ArrayIndex < reputation.Length ? reputation[town.ArrayIndex] : null,
            Garrison = details?.Garrison?.Total ?? 0,
            Occupancy = Enumerable.Range(0, 3).Select(group => details?.GetOccupancy(town, group) ?? 0).ToArray(),
            PrinceFavor = details?.Prince?.Favor ?? 0,
            Conditions = details?.ConditionBits ?? 0,
            BuyPrices = Enumerable.Range(0, TownRecord.GoodCount).Select(good => MarketPrice.GetBuyPrice(town, (GoodId)good) ?? 0).ToArray(),
            SellPrices = Enumerable.Range(0, TownRecord.GoodCount).Select(good => MarketPrice.GetSellPrice(town, (GoodId)good) ?? 0).ToArray(),
            OfficeStock = hasOffice ? details?.Flows?.OwnStock.Take(TownRecord.GoodCount).ToArray() : null
        };
    }).ToList());

    public byte[] ToBytes()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(TimeRaw);
            writer.Write((byte)Towns.Count);
            foreach (TownRecord town in Towns)
            {
                writer.Write(town.TownId);
                writer.Write(town.Treasury ?? int.MinValue);
                writer.Write(town.Reputation ?? float.NaN);
                writer.Write(ToUInt16(town.Garrison));
                foreach (int percent in town.Occupancy)
                    writer.Write(ToUInt16(percent));
                writer.Write(ToUInt16(town.PrinceFavor));
                writer.Write(town.Conditions);
                foreach (int price in town.BuyPrices.Concat(town.SellPrices))
                    writer.Write(ToUInt16(price));
                writer.Write(town.OfficeStock is not null);
                foreach (int amount in town.OfficeStock ?? Array.Empty<int>())
                    writer.Write(amount);
            }
        }

        return stream.ToArray();

        static ushort ToUInt16(int value) => (ushort)Math.Clamp(value, 0, ushort.MaxValue);
    }

    /// <summary>Liest den nächsten Tag; null am Ende oder wenn der Eintrag unvollständig ist.</summary>
    /// <param name="hasOfficeStock">Ältere Dateien enthalten den Kontorbestand noch nicht.</param>
    public static DailyRecord? Read(BinaryReader reader, bool hasOfficeStock)
    {
        try
        {
            uint time = reader.ReadUInt32();
            int count = reader.ReadByte();
            var towns = new List<TownRecord>(count);
            for (int i = 0; i < count; i++)
            {
                byte id = reader.ReadByte();
                int treasury = reader.ReadInt32();
                float reputation = reader.ReadSingle();
                towns.Add(new TownRecord(id)
                {
                    Treasury = treasury == int.MinValue ? null : treasury,
                    Reputation = float.IsNaN(reputation) ? null : reputation,
                    Garrison = reader.ReadUInt16(),
                    Occupancy = ReadValues(3),
                    PrinceFavor = reader.ReadUInt16(),
                    Conditions = reader.ReadUInt32(),
                    BuyPrices = ReadValues(TownRecord.GoodCount),
                    SellPrices = ReadValues(TownRecord.GoodCount),
                    OfficeStock = hasOfficeStock && reader.ReadBoolean()
                        ? Enumerable.Range(0, TownRecord.GoodCount).Select(_ => reader.ReadInt32()).ToArray() : null
                });
            }

            return new DailyRecord(time, towns);
        }
        catch (EndOfStreamException)
        {
            return null;
        }

        int[] ReadValues(int count) => Enumerable.Range(0, count).Select(_ => (int)reader.ReadUInt16()).ToArray();
    }
}
