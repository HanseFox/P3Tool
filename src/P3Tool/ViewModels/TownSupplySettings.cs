using System.ComponentModel;
using System.Runtime.CompilerServices;
using Diagnostic;
using P3Tool.Calculation;

namespace P3Tool.ViewModels;

public sealed record HubChoice(int? TownId, string Name);
public sealed record ShipTypeChoice(ConvoyShipType Type, string Name);

/// <param name="Key">null = automatisch erkennen, leer = noch keiner, sonst der Name des Schiffs mit der Route.</param>
public sealed record ConvoyChoice(string? Key, string Name);

public sealed class TownSupplySettings : INotifyPropertyChanged, IDataErrorInfo
{
    private readonly Action<TownSupplySettings, string> _changed;
    private bool _isHub;
    private int? _assignedHubId;
    private bool _isRouteExported = true;
    private int _loadPercentage = 75;
    private int _reserveDays;
    private string? _convoyKey;
    private ConvoyShipType _slowestShipType = ConvoyShipType.Schnigge;

    public TownSupplySettings(TownId townId, string townName, Action<TownSupplySettings, string> changed)
    {
        TownId = townId;
        TownName = townName;
        _changed = changed;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public TownId TownId { get; }
    public string TownName { get; }

    public bool IsHub
    {
        get => _isHub;
        set => SetField(ref _isHub, value);
    }

    public int? AssignedHubId
    {
        get => _assignedHubId;
        set => SetField(ref _assignedHubId, value);
    }

    /// <summary>Ob für diese Stadt eine Routen-Datei geschrieben wird.</summary>
    public bool IsRouteExported
    {
        get => _isRouteExported;
        set => SetField(ref _isRouteExported, value);
    }

    public int LoadPercentage
    {
        get => _loadPercentage;
        set => SetField(ref _loadPercentage, value);
    }

    /// <summary>So viele Tage länger als einen Umlauf reicht die Lieferung: für Reparaturen, Eis, Belagerung oder einen Angriff auf den Hafen.</summary>
    public int ReserveDays
    {
        get => _reserveDays;
        set => SetField(ref _reserveDays, value);
    }

    /// <summary>Gewählter Konvoi, siehe <see cref="ConvoyChoice"/>.</summary>
    public string? ConvoyKey => _convoyKey;
    public IReadOnlyList<ConvoyChoice> ConvoyChoices { get; private set; } = Array.Empty<ConvoyChoice>();
    public ConvoyChoice? SelectedConvoy
    {
        get => ConvoyChoices.FirstOrDefault(choice => choice.Key == _convoyKey);
        set
        {
            if (value is null || value.Key == _convoyKey)
                return;
            _convoyKey = value.Key;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(SelectedConvoy)));
            _changed(this, nameof(ConvoyKey));
        }
    }

    /// <summary>Laderaum und Tempo kommen vom Konvoi; sonst gelten die eigenen Angaben zu Auslastung und Schiff.</summary>
    public bool HasConvoy { get; private set; }
    public bool HasNoConvoy => !HasConvoy;
    public string LoadText { get; private set; } = "—";
    public string ShipText { get; private set; } = "—";
    public string CapacityText { get; private set; } = "—";
    /// <summary>Beladung auf jedem Teil der Route; der größte Wert bestimmt den nötigen Laderaum.</summary>
    public string? CapacityDetails { get; private set; }
    public bool IsTooSmall { get; private set; }

    public ConvoyShipType SlowestShipType
    {
        get => _slowestShipType;
        set => SetField(ref _slowestShipType, value);
    }

    /// <summary>Einfache Fahrzeit und Umlaufdauer ab dem zugeordneten Lager; nur Anzeige.</summary>
    public const int HighestReserve = 120;
    public bool IsValid => LoadPercentage is >= 0 and <= 100 && ReserveDays is >= 0 and <= HighestReserve;

    public string TravelText { get; private set; } = "—";
    public string CycleText { get; private set; } = "—";
    public string RouteWarning { get; private set; } = string.Empty;

    public string Error => string.Empty;

    public string this[string columnName] => columnName switch
    {
        nameof(LoadPercentage) when LoadPercentage is < 0 or > 100 =>
            L.T("Die Auslastung muss zwischen 0 und 100% liegen."),
        nameof(ReserveDays) when ReserveDays is < 0 or > HighestReserve =>
            L.F($"Die Reserve muss zwischen 0 und {HighestReserve} Tagen liegen."),
        _ => string.Empty
    };

    internal void SetRouteInfo(string travel, string cycle, string warning, string capacity = "—", bool isTooSmall = false, string? capacityDetails = null)
    {
        (TravelText, CycleText, RouteWarning, CapacityText, IsTooSmall, CapacityDetails) = (travel, cycle, warning, capacity, isTooSmall, capacityDetails);
        Notify(nameof(TravelText), nameof(CycleText), nameof(RouteWarning), nameof(CapacityText), nameof(IsTooSmall), nameof(CapacityDetails));
    }

    /// <summary>Angaben des zugeordneten Konvois; ohne Konvoi bleiben die eigenen Eingaben sichtbar.</summary>
    internal void SetConvoyInfo(bool hasConvoy, string load, string ship)
    {
        (HasConvoy, LoadText, ShipText) = (hasConvoy, load, ship);
        Notify(nameof(HasConvoy), nameof(HasNoConvoy), nameof(LoadText), nameof(ShipText));
    }

    internal void SetConvoyChoices(IReadOnlyList<ConvoyChoice> choices)
    {
        // Ein gewählter Konvoi, den es nicht mehr gibt, bleibt nicht unbemerkt eingestellt.
        if (_convoyKey is { Length: > 0 } && choices.All(choice => choice.Key != _convoyKey))
            choices = choices.Append(new ConvoyChoice(_convoyKey, L.F($"{_convoyKey} (nicht gefunden)"))).ToList();
        if (choices.SequenceEqual(ConvoyChoices))
            return;
        ConvoyChoices = choices;
        Notify(nameof(ConvoyChoices), nameof(SelectedConvoy));
    }

    internal void SetReserveDays(int days) => SetField(ref _reserveDays, days, false, nameof(ReserveDays));

    private void Notify(params string[] names)
    {
        foreach (string name in names)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
    }

    internal void SetAssignedHubId(int? value, bool notifyOwner)
    {
        SetField(ref _assignedHubId, value, notifyOwner, nameof(AssignedHubId));
    }

    internal void ApplySavedValues(SavedTownSupplySettings saved)
    {
        _isHub = saved.IsHub;
        _assignedHubId = saved.AssignedHubId;
        _loadPercentage = saved.LoadPercentage;
        _isRouteExported = saved.IsRouteExported;
        _reserveDays = Math.Clamp(saved.ReserveDays, 0, HighestReserve);
        _convoyKey = saved.Convoy;
        _slowestShipType = Enum.IsDefined(saved.SlowestShipType)
            ? saved.SlowestShipType
            : ConvoyShipType.Schnigge;
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Error)));
        _changed(this, propertyName ?? string.Empty);
    }

    private bool SetField<T>(ref T field, T value, bool notifyOwner, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return false;

        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Error)));
        if (notifyOwner)
            _changed(this, propertyName ?? string.Empty);
        return true;
    }
}
