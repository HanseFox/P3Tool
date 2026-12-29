using System.ComponentModel;
using System.Globalization;
using Diagnostic;

namespace P3Tool.ViewModels;

/// <summary>Seite „Datenbrowser“: sämtliche Datensätze des Spiels nach dem Feldkatalog.</summary>
public sealed partial class MainViewModel
{
    private RawGameData? _rawData;
    private IReadOnlyList<RawTableChoice> _rawTables = Array.Empty<RawTableChoice>();
    private IReadOnlyList<RawRecordChoice> _rawRecords = Array.Empty<RawRecordChoice>();
    private IReadOnlyList<RawFieldRow> _rawFieldRows = Array.Empty<RawFieldRow>();
    private RawTableChoice? _selectedRawTable;
    private RawRecordChoice? _selectedRawRecord;
    private string _rawRecordFilter = string.Empty, _rawFieldFilter = string.Empty, _rawRecordCountText = string.Empty;
    private bool _hidesEmptyRawFields, _isUpdatingRawData;
    private readonly HashSet<string> _hiddenLetterCategories = new();
    private IReadOnlyList<FilterOption>? _letterCategoryFilters;

    public string RawDataSummary { get; } = BuildRawDataSummary();
    public IReadOnlyList<RawTableChoice> RawTables { get => _rawTables; private set => SetField(ref _rawTables, value); }
    public IReadOnlyList<RawRecordChoice> RawRecords { get => _rawRecords; private set => SetField(ref _rawRecords, value); }
    public IReadOnlyList<RawFieldRow> RawFieldRows { get => _rawFieldRows; private set => SetField(ref _rawFieldRows, value); }
    public string RawRecordCountText { get => _rawRecordCountText; private set => SetField(ref _rawRecordCountText, value); }

    public RawTableChoice? SelectedRawTable
    {
        get => _selectedRawTable;
        set
        {
            if (_isUpdatingRawData || value is null || !SetField(ref _selectedRawTable, value))
                return;
            _rawRecordFilter = string.Empty;
            OnPropertyChanged(nameof(RawRecordFilter));
            RebuildRawRecords(keepAddress: null);
        }
    }

    public RawRecordChoice? SelectedRawRecord
    {
        get => _selectedRawRecord;
        set
        {
            if (!_isUpdatingRawData && value is not null && SetField(ref _selectedRawRecord, value))
                RebuildRawFields();
        }
    }

    /// <summary>Kategorien wie im Briefkasten des Spiels.</summary>
    public IReadOnlyList<FilterOption> LetterCategoryFilters => _letterCategoryFilters ??= CreateFilters(
        LetterCategories.All, _hiddenLetterCategories, () => RebuildRawRecords(_selectedRawRecord?.Record.Address), isSaved: false);
    public bool HasLetterCategories => _selectedRawTable?.Table.RecordKey == "brief";

    public string RawRecordFilter
    {
        get => _rawRecordFilter;
        set
        {
            if (SetField(ref _rawRecordFilter, value))
                RebuildRawRecords(_selectedRawRecord?.Record.Address);
        }
    }

    public string RawFieldFilter
    {
        get => _rawFieldFilter;
        set
        {
            if (SetField(ref _rawFieldFilter, value))
                RebuildRawFields();
        }
    }

    public bool HidesEmptyRawFields
    {
        get => _hidesEmptyRawFields;
        set
        {
            if (SetField(ref _hidesEmptyRawFields, value))
                RebuildRawFields();
        }
    }

    /// <summary>Es gibt einen Spielstand, aber noch ohne die Datensätze für den Datenbrowser.</summary>
    public bool NeedsRawData => _latestSnapshot is { RawData: null };

    private void UpdateRawData(RawGameData? data)
    {
        // Ohne neue Daten bleiben Anzeige und Auswahl stehen, bis die nächste Aktualisierung sie liefert.
        if (data is null)
            return;
        _rawData = data;
        string? key = _selectedRawTable?.Table.RecordKey;
        uint? address = _selectedRawRecord?.Record.Address;
        // Solange die Listen ersetzt werden, meldet die Oberfläche eine leere Auswahl.
        _isUpdatingRawData = true;
        RawTables = data.Tables.Select(table => new RawTableChoice(table)).ToList();
        _isUpdatingRawData = false;
        _selectedRawTable = RawTables.FirstOrDefault(choice => choice.Table.RecordKey == key) ?? RawTables.FirstOrDefault();
        OnPropertyChanged(nameof(SelectedRawTable));
        RebuildRawRecords(address);
    }

    private void RebuildRawRecords(uint? keepAddress)
    {
        IReadOnlyList<RawRecord> all = _selectedRawTable?.Table.Records ?? Array.Empty<RawRecord>();
        List<RawRecordChoice> records = all
            .Where(record => ContainsAllWords(record.Label, _rawRecordFilter)
                && (record.Category is null || !_hiddenLetterCategories.Contains(record.Category)))
            .Select(record => new RawRecordChoice(record))
            .ToList();

        _isUpdatingRawData = true;
        if (!records.SequenceEqual(RawRecords, RawRecordCaptionComparer.Instance))
            RawRecords = records;
        else
            for (int index = 0; index < records.Count; index++)
                RawRecords[index].Record = records[index].Record;
        _isUpdatingRawData = false;

        if (HasLetterCategories)
        {
            foreach (FilterOption filter in LetterCategoryFilters)
                filter.Count = all.Count(record => record.Category == filter.Name);
        }

        OnPropertyChanged(nameof(HasLetterCategories));
        _selectedRawRecord = RawRecords.FirstOrDefault(choice => choice.Record.Address == keepAddress) ?? RawRecords.FirstOrDefault();
        OnPropertyChanged(nameof(SelectedRawRecord));
        int free = _selectedRawTable?.Table.FreeCount ?? 0;
        RawRecordCountText = L.F($"{Count(RawRecords.Count)} von {Count(all.Count)} Datensätzen")
            + (free > 0 ? L.F($" · {Count(free)} freie Plätze sind nicht aufgeführt") : string.Empty);
        RebuildRawFields();

        static string Count(int value) => value.ToString("N0", CultureInfo.CurrentCulture);
    }

    private void RebuildRawFields()
    {
        if (_rawData is null || _selectedRawTable is null || _selectedRawRecord is null)
        {
            RawFieldRows = Array.Empty<RawFieldRow>();
            return;
        }

        List<RawFieldValue> values = GameFieldFormatter
            .Expand(GameFieldCatalog.Records[_selectedRawTable.Table.RecordKey], _selectedRawRecord.Record.Data, _rawData.Names)
            .Where(value => ContainsAllWords($"{value.Name} {value.Value} {value.Note}", _rawFieldFilter))
            .Where(value => !_hidesEmptyRawFields || (value.State != '-' && value.Raw.Any(digit => digit is not ('0' or 'F'))))
            .ToList();

        // Gleiche Zeilen behalten, damit Blätterstelle und Markierung beim Aktualisieren erhalten bleiben.
        if (values.Count == RawFieldRows.Count && values.Zip(RawFieldRows).All(pair => pair.First.Offset == pair.Second.Offset && pair.First.Name == pair.Second.Name))
        {
            for (int index = 0; index < values.Count; index++)
                RawFieldRows[index].Update(values[index]);
        }
        else
        {
            RawFieldRows = values.Select(value => new RawFieldRow(value)).ToList();
        }
    }

    private static bool ContainsAllWords(string text, string filter) => filter
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .All(word => text.Contains(word, StringComparison.CurrentCultureIgnoreCase));

    private static string BuildRawDataSummary()
    {
        IReadOnlyDictionary<char, int> bytes = GameFieldCatalog.CountBytes();
        double total = bytes.Values.Sum();
        string Share(params char[] states) => (states.Sum(state => bytes.GetValueOrDefault(state)) * 100 / total).ToString("0.#", CultureInfo.CurrentCulture);
        return L.T("Alle Datentabellen des Spiels, jedes Byte einzeln beschrieben. ")
            + L.F($"Bedeutung bekannt: {Share('g', 'c')} %, vermutet: {Share('v')} %, offen: {Share('o')} %, vom Spiel ungenutzt: {Share('-')} %. ")
            + L.T("Die wichtigen Angaben stehen aufbereitet auf den übrigen Seiten.");
    }

    private sealed class RawRecordCaptionComparer : IEqualityComparer<RawRecordChoice>
    {
        public static readonly RawRecordCaptionComparer Instance = new();
        public bool Equals(RawRecordChoice? x, RawRecordChoice? y) => x?.Caption == y?.Caption && x?.Record.Address == y?.Record.Address;
        public int GetHashCode(RawRecordChoice choice) => choice.Caption.GetHashCode();
    }
}

public sealed class RawTableChoice(RawTable table)
{
    public RawTable Table { get; } = table;
    public string Caption { get; } = $"{table.Title} ({table.Records.Count.ToString("N0", CultureInfo.CurrentCulture)})";
}

public sealed class RawRecordChoice(RawRecord record)
{
    public RawRecord Record { get; set; } = record;
    public string Caption { get; } = record.Label;
}

/// <summary>Eine Angabe eines Datensatzes; Wert und Rohwert ändern sich beim Aktualisieren.</summary>
public sealed class RawFieldRow(RawFieldValue field) : INotifyPropertyChanged
{
    private RawFieldValue _field = field;

    public event PropertyChangedEventHandler? PropertyChanged;

    public int Offset => _field.Offset;
    public string OffsetText => $"+0x{_field.Offset:X}";
    public string Name => _field.Name;
    public string Value => _field.Value;
    public string Raw => _field.Raw;
    public string State => GameFieldCatalog.GetStateText(_field.State);
    public string Note => _field.Note;

    public void Update(RawFieldValue field)
    {
        if (_field == field)
            return;
        _field = field;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }
}
