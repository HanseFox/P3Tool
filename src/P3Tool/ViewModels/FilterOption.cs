using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Media;

namespace P3Tool.ViewModels;

/// <summary>Ankreuzbarer Eintrag einer Filterleiste, wahlweise mit eigener Farbe und Trefferzahl.</summary>
public sealed class FilterOption : INotifyPropertyChanged
{
    private readonly Action _changed;
    private bool _isSelected;
    private int _count;

    public FilterOption(string name, bool isSelected, Action changed, Brush? brush = null)
    {
        Name = name;
        _isSelected = isSelected;
        _changed = changed;
        Brush = brush;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string Name { get; }
    public Brush? Brush { get; }
    public string Text => Count > 0 ? $"{Name} ({Count})" : Name;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
                return;
            _isSelected = value;
            Notify();
            _changed();
        }
    }

    public int Count
    {
        get => _count;
        set
        {
            if (_count == value)
                return;
            _count = value;
            Notify();
            Notify(nameof(Text));
        }
    }

    private void Notify([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
