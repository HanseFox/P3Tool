using System.ComponentModel;
using Diagnostic;
using P3Tool.Services;

namespace P3Tool.ViewModels;

/// <summary>Seekarte des Spiels und die Auswahl der Schiffe darauf.</summary>
public sealed partial class MainViewModel
{
    private static readonly string AllMerchants = L.T("Alle Händler");

    private GameImages? _gameImages;
    private string? _gameImagesSource;
    private IReadOnlyList<MapShipRow> _allMapShips = Array.Empty<MapShipRow>();
    private IReadOnlyList<MapShipRow> _mapShips = Array.Empty<MapShipRow>();
    private IReadOnlyList<MapShip> _mapMarkers = Array.Empty<MapShip>();
    private IReadOnlyList<MapTown> _mapTowns = Array.Empty<MapTown>();
    private readonly HashSet<ushort> _selectedMapShips = new();
    private IReadOnlyList<string> _mapMerchantChoices = new[] { AllMerchants };
    private string _selectedMapMerchant = AllMerchants;
    private string _mapSearchText = string.Empty;
    private bool _isUpdatingMapSelection;
    private bool _showAllPirates;

    public GameImages? GameImages { get => _gameImages; private set => SetField(ref _gameImages, value); }
    public IReadOnlyList<MapShipRow> MapShips { get => _mapShips; private set => SetField(ref _mapShips, value); }
    public IReadOnlyList<MapShip> MapMarkers { get => _mapMarkers; private set => SetField(ref _mapMarkers, value); }
    public IReadOnlyList<MapTown> MapTowns { get => _mapTowns; private set => SetField(ref _mapTowns, value); }
    public IReadOnlyList<string> MapMerchantChoices { get => _mapMerchantChoices; private set => SetField(ref _mapMerchantChoices, value); }
    public string MapSummaryText => _allMapShips.Count == 0
        ? L.T("Noch keine Spieldaten geladen.")
        : L.F($"{_allMapShips.Count(row => row.IsSelected)} von {_allMapShips.Count} Schiffen ausgewählt.")
            + (ShowAllPirates ? L.F($" Alle Piraten eingeblendet: {_allMapShips.Count(row => row.Ship.IsPirate)}.") : string.Empty)
            + (GameImages?.Map is null ? L.T(" Die Karte wurde im Spielordner nicht gefunden; die Städte dienen als Orientierung.") : string.Empty);

    /// <summary>Zeigt zusätzlich zur Auswahl jedes Piratenschiff mit bekannter Position, ohne die Häkchen zu ändern.</summary>
    public bool ShowAllPirates
    {
        get => _showAllPirates;
        set
        {
            if (SetField(ref _showAllPirates, value))
                UpdateMapMarkers();
        }
    }

    public string SelectedMapMerchant
    {
        get => _selectedMapMerchant;
        set
        {
            if (value is not null && SetField(ref _selectedMapMerchant, value))
                ApplyMapFilter();
        }
    }

    public string MapSearchText
    {
        get => _mapSearchText;
        set
        {
            if (SetField(ref _mapSearchText, value ?? string.Empty))
                ApplyMapFilter();
        }
    }

    private void LoadGameImages()
    {
        if (_gameImagesSource == _gameProcessFilePath)
            return;
        _gameImagesSource = _gameProcessFilePath;
        GameImages = GameImages.Load(_gameProcessFilePath);
    }

    /// <summary>Kartenbild und Städte; gemeinsam für die Schiffe und die Lieferungen der Konvois.</summary>
    private void UpdateMapBase()
    {
        LoadGameImages();

        string? home = _latestSnapshot?.Merchants?.FirstOrDefault(merchant => merchant.IsPlayer)?.Hometown;
        HashSet<int> offices = (_world?.PlayerOffices ?? Array.Empty<OfficeCosts>()).Select(office => (int)office.Ledger.TownIndex).ToHashSet();
        List<MapTown> towns = _currentTowns.Where(town => (int)town.Id < SeaMap.TownSymbols.Length).Select(town =>
        {
            TownMark mark = town.NameDe == home ? TownMark.Home : offices.Contains(town.ArrayIndex) ? TownMark.Office : TownMark.None;
            (int x, int y) = SeaMap.TownSymbols[(int)town.Id];
            return new MapTown(town.NameDe, x, y, mark, $"{town.NameDe}: " + mark switch
            {
                TownMark.Home => L.T("deine Heimatstadt"), TownMark.Office => L.T("eigenes Kontor"), _ => L.T("kein eigenes Kontor")
            });
        }).ToList();
        if (!towns.SequenceEqual(_mapTowns))
            MapTowns = towns;
    }

    private void UpdateMap(GameSnapshot snapshot)
    {
        UpdateMapBase();
        IEnumerable<ShipInfo> ships = (snapshot.Ships ?? Array.Empty<ShipInfo>()).Where(ship => ship.X > 0 && ship.Y > 0);
        int? player = _world?.PlayerIndex;
        _allMapShips = ships
            .Select(ship => new MapShipRow(ship, ship.MerchantId is ushort merchant && merchant == player, _selectedMapShips.Contains(ship.Index), OnMapShipSelected))
            .OrderByDescending(row => row.IsOwn).ThenBy(row => row.Ship.Name, StringComparer.CurrentCulture)
            .ToList();
        MapMerchantChoices = new[] { AllMerchants }.Concat(_allMapShips
            .Where(row => !string.IsNullOrEmpty(row.Ship.MerchantName))
            .GroupBy(row => row.Ship.MerchantName!)
            .OrderByDescending(group => group.Any(row => row.IsOwn)).ThenBy(group => group.Key, StringComparer.CurrentCulture)
            .Select(group => group.Key)).ToList();
        if (!MapMerchantChoices.Contains(_selectedMapMerchant))
            _selectedMapMerchant = AllMerchants;
        OnPropertyChanged(nameof(SelectedMapMerchant));
        ApplyMapFilter();
        UpdateMapMarkers();
    }

    private void ApplyMapFilter()
    {
        string search = MapSearchText.Trim();
        MapShips = _allMapShips
            .Where(row => _selectedMapMerchant == AllMerchants || row.Ship.MerchantName == _selectedMapMerchant)
            .Where(row => search.Length == 0 || new[] { row.Ship.Name, row.Ship.StatusText, row.Ship.DestinationTown, row.ConvoyText }
                .Any(text => text.Contains(search, StringComparison.CurrentCultureIgnoreCase)))
            .ToList();
    }

    /// <summary>Wählt alle gerade aufgelisteten Schiffe aus oder ab.</summary>
    public void SelectListedMapShips(bool selected)
    {
        SelectMapShips(MapShips.Select(row => row.Ship.Index).ToHashSet(), selected);
    }

    /// <summary>Zeigt genau diese Schiffe auf der Karte.</summary>
    public void ShowOnMap(IEnumerable<ShipInfo> ships)
    {
        SelectMapShips(_allMapShips.Select(row => row.Ship.Index).ToHashSet(), false);
        SelectMapShips(ships.Select(ship => ship.Index).ToHashSet(), true);
    }

    private void SelectMapShips(HashSet<ushort> indices, bool selected)
    {
        _isUpdatingMapSelection = true;
        foreach (MapShipRow row in _allMapShips.Where(row => indices.Contains(row.Ship.Index)))
            row.IsSelected = selected;
        _isUpdatingMapSelection = false;
        UpdateMapMarkers();
    }

    private void OnMapShipSelected()
    {
        if (!_isUpdatingMapSelection)
            UpdateMapMarkers();
    }

    private void UpdateMapMarkers()
    {
        foreach (MapShipRow row in _allMapShips)
        {
            if (row.IsSelected)
                _selectedMapShips.Add(row.Ship.Index);
            else
                _selectedMapShips.Remove(row.Ship.Index);
        }

        // Wie im Spiel steht für einen Konvoi nur das Führungsschiff mit der Zahl der Schiffe.
        // Schiffe ohne bekannte Position stehen gar nicht erst in der Liste (siehe UpdateMap).
        bool IsShown(MapShipRow row) => row.IsSelected || (ShowAllPirates && row.Ship.IsPirate);
        MapMarkers = _allMapShips.Where(row => IsShown(row) && row.Ship.ConvoyId is null).Select(row => CreateMapShip(row, 1))
            .Concat(_allMapShips.Where(row => row.Ship.ConvoyId is not null).GroupBy(row => row.Ship.ConvoyId)
                .Where(convoy => convoy.Any(IsShown)).Select(convoy => CreateMapShip(GetLeader(convoy.ToList()), convoy.Count()))).ToList();
        OnPropertyChanged(nameof(MapSummaryText));

        static MapShipRow GetLeader(List<MapShipRow> convoy) =>
            convoy.FirstOrDefault(row => convoy.All(other => other.Ship.NextInConvoy != row.Ship.Index), convoy[0]);
    }

    private static MapShip CreateMapShip(MapShipRow row, int count)
    {
        ShipInfo ship = row.Ship;
        string text = string.Join("\n", new[]
        {
            $"{ship.Name} ({ship.TypeName}{(ship.MerchantName is string owner ? $", {owner}" : string.Empty)})",
            count > 1 ? L.F($"{row.ConvoyText} mit {count} Schiffen") : row.ConvoyText,
            ship.IsAutoTrading ? L.T("Autoroute") : string.Empty,
            ship.StatusText, ship.DestinationTown.Length > 0 ? L.F($"nach {ship.DestinationTown}") : string.Empty, ship.ArrivalText
        }.Where(line => line.Length > 0));
        return new MapShip(
            ship.X, ship.Y, ship.TypeRaw, ship.Direction, row.IsOwn ? ShipFlag.Own : ship.IsPirate ? ShipFlag.Pirate : ShipFlag.Rival,
            count, ship.IsAutoTrading, count > 1 ? row.ConvoyText : ship.Name, text);
    }
}

/// <summary>Stadtsymbol der Seekarte; die Reihenfolge entspricht den Bildern des Spiels.</summary>
public enum TownMark { None, Home, Office }

/// <summary>Wappen eines Schiffs: eigenes blau, andere Händler weiß, Piraten schwarz.</summary>
public enum ShipFlag { Own, Rival, Pirate }

/// <summary>Stadt auf der Seekarte; die Lage ist die linke obere Ecke ihres Symbols.</summary>
public sealed record MapTown(string Name, int SymbolX, int SymbolY, TownMark Mark, string ToolTip);

/// <summary>Schiff oder Konvoi auf der Seekarte.</summary>
/// <param name="Count">Schiffe im Konvoi; 1 für ein einzelnes Schiff.</param>
public sealed record MapShip(int X, int Y, int Type, int Direction, ShipFlag Flag, int Count, bool IsAutoTrading, string Label, string ToolTip);

/// <summary>Schiff in der Auswahlliste der Karte.</summary>
public sealed class MapShipRow : INotifyPropertyChanged
{
    private readonly Action _changed;
    private bool _isSelected;

    public MapShipRow(ShipInfo ship, bool isOwn, bool isSelected, Action changed)
    {
        Ship = ship;
        IsOwn = isOwn;
        _isSelected = isSelected;
        _changed = changed;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public ShipInfo Ship { get; }
    public bool IsOwn { get; }
    public string ConvoyText => Ship.ConvoyId is ushort convoy ? L.F($"Konvoi {convoy}") : string.Empty;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
                return;
            _isSelected = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsSelected)));
            _changed();
        }
    }
}
