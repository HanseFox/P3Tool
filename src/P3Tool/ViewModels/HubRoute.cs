using System.ComponentModel;
using System.Runtime.CompilerServices;
using Diagnostic;
using P3Tool.Calculation;

namespace P3Tool.ViewModels;

public sealed record SavedHubRoute(TownId Start, TownId End, int LoadPercentage, ConvoyShipType SlowestShipType, bool IsExported = true);

/// <summary>Route zwischen zwei Lagern. Ein Konvoi fährt sie hin und zurück, deshalb gelten die Einstellungen für beide Richtungen.</summary>
public sealed class HubRoute : INotifyPropertyChanged, IDataErrorInfo
{
    private readonly Action _changed;
    private bool _isExported;
    private int _loadPercentage;
    private ConvoyShipType _slowestShipType;

    public HubRoute(SavedHubRoute saved, Action changed)
    {
        (Start, End, _loadPercentage, _changed) = (saved.Start, saved.End, saved.LoadPercentage, changed);
        _isExported = saved.IsExported;
        _slowestShipType = Enum.IsDefined(saved.SlowestShipType) ? saved.SlowestShipType : ConvoyShipType.Schnigge;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public TownId Start { get; }
    public TownId End { get; }

    /// <summary>Ob für dieses Lagerpaar eine Routen-Datei geschrieben wird.</summary>
    public bool IsExported { get => _isExported; set => SetField(ref _isExported, value); }
    public int LoadPercentage { get => _loadPercentage; set => SetField(ref _loadPercentage, value); }
    public ConvoyShipType SlowestShipType { get => _slowestShipType; set => SetField(ref _slowestShipType, value); }

    public string Name { get; private set; } = string.Empty;
    public string TravelText { get; private set; } = "—";
    public string CycleText { get; private set; } = "—";
    /// <summary>Laderaum in Fass für die Hin- und die Rückfahrt.</summary>
    public string OutwardText { get; private set; } = "—";
    public string ReturnText { get; private set; } = "—";
    public string FileText { get; private set; } = string.Empty;

    public string Error => string.Empty;
    public bool IsValid => LoadPercentage is >= 0 and <= 100;

    public string this[string columnName] => columnName switch
    {
        nameof(LoadPercentage) when LoadPercentage is < 0 or > 100 => L.T("Die Auslastung muss zwischen 0 und 100% liegen."),
        _ => string.Empty
    };

    public SavedHubRoute ToSaved() => new(Start, End, LoadPercentage, SlowestShipType, IsExported);

    internal void SetInfo(string name, string travel, string cycle, string outward, string back, string file)
    {
        (Name, TravelText, CycleText, OutwardText, ReturnText, FileText) = (name, travel, cycle, outward, back, file);
        foreach (string property in new[] { nameof(Name), nameof(TravelText), nameof(CycleText), nameof(OutwardText), nameof(ReturnText), nameof(FileText) })
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
    }

    private void SetField<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
            return;
        field = value;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        _changed();
    }
}
