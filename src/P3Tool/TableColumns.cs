using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using P3Tool.Calculation;

namespace P3Tool;

/// <summary>
/// Wertespalten, deren Zahl sich nach den Daten richtet, etwa eine je Stadt. Zeilen liefern <c>Values[i]</c> und wahlweise
/// <c>Marks[i]</c>. In Vorlagen genügt <c>local:TableColumns.Headers</c>; die festen Spalten davor bleiben stehen.
/// </summary>
public static class TableColumns
{
    public static readonly DependencyProperty HeadersProperty = DependencyProperty.RegisterAttached(
        "Headers", typeof(IReadOnlyList<string>), typeof(TableColumns), new PropertyMetadata(null, OnHeadersChanged));

    private static readonly DependencyProperty FixedColumnsProperty = DependencyProperty.RegisterAttached(
        "FixedColumns", typeof(int), typeof(TableColumns), new PropertyMetadata(-1));

    public static IReadOnlyList<string>? GetHeaders(DependencyObject element) => (IReadOnlyList<string>?)element.GetValue(HeadersProperty);
    public static void SetHeaders(DependencyObject element, IReadOnlyList<string>? value) => element.SetValue(HeadersProperty, value);

    /// <summary>Färbt die Zellen einer festen Spalte nach dem <see cref="CellMark"/>, den dieser Pfad liefert.</summary>
    public static readonly DependencyProperty MarkPathProperty = DependencyProperty.RegisterAttached(
        "MarkPath", typeof(string), typeof(TableColumns),
        new PropertyMetadata(null, (element, e) => ((DataGridColumn)element).CellStyle = CreateMarkStyle((string)e.NewValue)));

    public static string? GetMarkPath(DependencyObject element) => (string?)element.GetValue(MarkPathProperty);
    public static void SetMarkPath(DependencyObject element, string? value) => element.SetValue(MarkPathProperty, value);

    private static void OnHeadersChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not DataGrid grid)
            return;
        // Die Vorlage setzt die Eigenschaft womöglich vor den festen Spalten.
        if (!grid.IsInitialized)
            grid.Initialized += (_, _) => Update(grid);
        else
            Update(grid);
    }

    private static void Update(DataGrid grid)
    {
        IReadOnlyList<string> headers = GetHeaders(grid) ?? Array.Empty<string>();
        if ((int)grid.GetValue(FixedColumnsProperty) < 0)
            grid.SetValue(FixedColumnsProperty, grid.Columns.Count);
        Set(grid, (int)grid.GetValue(FixedColumnsProperty), headers, isMarked: true, new DataGridLength(1, DataGridLengthUnitType.Star), minWidth: 86);
    }

    /// <summary>Ersetzt die Wertespalten hinter den festen Spalten.</summary>
    public static void Set(
        DataGrid grid, int fixedColumns, IReadOnlyList<string> headers, bool isMarked, DataGridLength width, double minWidth = 20)
    {
        while (grid.Columns.Count > fixedColumns)
            grid.Columns.RemoveAt(grid.Columns.Count - 1);

        var narrowHeader = new Style(typeof(DataGridColumnHeader), (Style)Application.Current.FindResource("TableHeaderStyle"));
        narrowHeader.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(2, 8, 2, 8)));
        for (int i = 0; i < headers.Count; i++)
        {
            var column = new DataGridTextColumn
            {
                Header = headers[i],
                Binding = new Binding($"Values[{i}]"),
                ElementStyle = (Style)Application.Current.FindResource("WrappedCellTextStyle"),
                Width = width,
                MinWidth = minWidth
            };
            if (isMarked)
                column.CellStyle = CreateMarkStyle($"Marks[{i}]");
            // Schmale Stadtspalten: Der Name darf bis nah an den Rand reichen.
            if (width.IsStar)
                column.HeaderStyle = narrowHeader;
            grid.Columns.Add(column);
        }
    }

    /// <summary>Macht Spalten so breit, dass in keiner Sprache ein Wort der Überschrift mitten im Wort umbricht.</summary>
    public static void FitHeaders(DataGrid grid)
    {
        if (Application.Current.TryFindResource("HeadingFont") is not FontFamily font)
            return;
        var typeface = new Typeface(font, FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        double pixelsPerDip = VisualTreeHelper.GetDpi(grid).PixelsPerDip;
        foreach (DataGridColumn column in grid.Columns)
        {
            if (column.Header is not string header || column.ReadLocalValue(DataGridColumn.HeaderStyleProperty) != DependencyProperty.UnsetValue)
                continue;
            double widest = header.Split(' ', '-', '–', '/').Max(word => new FormattedText(
                word, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, 13, Brushes.Black, null, TextOptions.GetTextFormattingMode(grid), pixelsPerDip).Width);
            double needed = Math.Min(column.MaxWidth, Math.Ceiling(widest) + 16);
            if (column.MinWidth < needed)
                column.MinWidth = needed;
        }
    }

    private static Style CreateMarkStyle(string path)
    {
        ResourceDictionary resources = Application.Current.Resources;
        var style = new Style(typeof(DataGridCell), (Style)resources["TableCellStyle"]);
        foreach ((CellMark mark, string background, object foreground) in new[]
        {
            (CellMark.Good, "GoodBackgroundBrush", resources["GoodTextBrush"]),
            (CellMark.Warning, "WarningBackgroundBrush", resources["WarningTextBrush"]),
            (CellMark.Bad, "BadBackgroundBrush", resources["BadTextBrush"])
        })
        {
            var trigger = new DataTrigger { Binding = new Binding(path) { FallbackValue = CellMark.None }, Value = mark };
            trigger.Setters.Add(new Setter(Control.BackgroundProperty, resources[background]));
            trigger.Setters.Add(new Setter(Control.ForegroundProperty, foreground));
            style.Triggers.Add(trigger);
        }

        return style;
    }
}
