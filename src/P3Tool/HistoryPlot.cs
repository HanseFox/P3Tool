using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using P3Tool.Calculation;

namespace P3Tool;

/// <summary>Zeichnet eine Verlaufsgrafik mit Legende; unter der Maus zeigt sie die Werte des Zeitpunkts.</summary>
public sealed class HistoryPlot : FrameworkElement
{
    private const double TitleSize = 13, TextSize = 11, TopSpace = 8, RightSpace = 14, LineThickness = 2;
    private static readonly Typeface NormalFace = new("Segoe UI");
    private static readonly Typeface BoldFace = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);

    // Feste Reihenfolge: Eine Reihe behält ihre Farbe unabhängig davon, was sonst gezeigt wird.
    private static readonly Brush[] SeriesBrushes =
        new[] { "#1F62B0", "#C2521A", "#00856F", "#9A6400", "#B8447F", "#3F7A1C", "#6A4CC0", "#B3261E" }.Select(CreateBrush).ToArray();
    private static readonly Brush TextBrush = CreateBrush("#2E1C0D"), HintBrush = CreateBrush("#5E4527"), EventBrush = CreateBrush("#EBCDB0"), TipBrush = CreateBrush("#FBF4E2"),
        SurfaceBrush = CreateBrush("#F4EAD4");
    private static readonly Pen GridPen = CreatePen("#E2D2B0", 1), AxisPen = CreatePen("#A27A45", 1), CursorPen = CreatePen("#5E4527", 1), TipPen = CreatePen("#8A5A22", 1);

    public static readonly DependencyProperty ChartProperty = DependencyProperty.Register(
        nameof(Chart), typeof(HistoryChart), typeof(HistoryPlot), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private int? _hovered;
    private Rect _plot;

    public HistoryPlot() => ClipToBounds = true;

    public HistoryChart? Chart { get => (HistoryChart?)GetValue(ChartProperty); set => SetValue(ChartProperty, value); }

    protected override Size MeasureOverride(Size available) => new(
        double.IsInfinity(available.Width) ? 400 : available.Width, double.IsInfinity(available.Height) ? 220 : available.Height);

    protected override void OnRender(DrawingContext drawing)
    {
        drawing.DrawRectangle(SurfaceBrush, null, new Rect(RenderSize));
        if (Chart is not HistoryChart chart || ActualWidth < 80 || ActualHeight < 80)
            return;

        FormattedText title = Format(chart.Title, TitleSize, TextBrush, BoldFace);
        drawing.DrawText(title, new Point(0, 0));
        drawing.DrawText(Format(chart.Unit, TextSize, HintBrush), new Point(title.Width + 8, 2));
        double top = DrawLegend(drawing, chart, title.Height + 4) + TopSpace;
        if ((chart.Range ?? chart.GetOwnRange()) is not (double lowest, double highest) || chart.Points.Count == 0)
        {
            drawing.DrawText(Format(L.T("Für diesen Zeitraum liegen noch keine Werte vor."), TextSize, HintBrush), new Point(0, top + 10));
            return;
        }

        (double bottomValue, double topValue, double step) = GetScale(lowest, highest, Math.Clamp((int)(ActualHeight / 55), 2, 7));
        List<(double Value, FormattedText Text)> ticks = Enumerable.Range(0, (int)Math.Round((topValue - bottomValue) / step) + 1)
            .Select(index => bottomValue + index * step).Select(value => (value, Format(FormatValue(value, step), TextSize, HintBrush))).ToList();
        double left = ticks.Max(tick => tick.Text.Width) + 8;
        double axisHeight = ticks[0].Text.Height + 6;
        _plot = new Rect(left, top, Math.Max(1, ActualWidth - left - RightSpace), Math.Max(1, ActualHeight - top - axisHeight));

        double slot = chart.Points.Count > 1 ? _plot.Width / (chart.Points.Count - 1) : _plot.Width;
        for (int i = 0; i < chart.Points.Count; i++)
        {
            if (!IsShaded(chart.Points[i]))
                continue;
            int first = i;
            while (i + 1 < chart.Points.Count && IsShaded(chart.Points[i + 1]))
                i++;
            var band = new Rect(GetX(first) - slot / 2, _plot.Top, slot * (i - first + 1), _plot.Height);
            band.Intersect(_plot);
            drawing.DrawRectangle(EventBrush, null, band);
        }

        foreach ((double value, FormattedText text) in ticks)
        {
            double y = Math.Round(GetY(value)) + 0.5;
            drawing.DrawLine(Math.Abs(value) < step / 1000 ? AxisPen : GridPen, new Point(_plot.Left, y), new Point(_plot.Right, y));
            drawing.DrawText(text, new Point(_plot.Left - 8 - text.Width, y - text.Height / 2));
        }

        DrawTimeAxis(drawing, chart);
        for (int i = 0; i < chart.Series.Count; i++)
            DrawSeries(drawing, chart.Series[i], GetBrush(chart, i));
        if (_hovered is int hovered && hovered < chart.Points.Count)
            DrawTip(drawing, chart, hovered);

        double GetX(int index) => HistoryPlot.GetX(_plot, chart.Points.Count, index);
        double GetY(double value) => _plot.Bottom - (value - bottomValue) / (topValue - bottomValue) * _plot.Height;

        void DrawSeries(DrawingContext context, HistorySeries series, Brush brush)
        {
            var geometry = new StreamGeometry();
            var gapPen = new Pen(brush, LineThickness * 0.75) { DashStyle = new DashStyle(new double[] { 2, 3 }, 0) };
            using (StreamGeometryContext figure = geometry.Open())
            {
                bool isOpen = false;
                int? last = null;
                for (int i = 0; i < series.Values.Count; i++)
                {
                    if (series.Values[i] is not double value)
                    {
                        isOpen = false;
                        continue;
                    }

                    var point = new Point(GetX(i), GetY(value));
                    if (isOpen)
                        figure.LineTo(point, true, true);
                    else
                        figure.BeginFigure(point, false, false);
                    isOpen = true;
                    if (last is int before && before < i - 1 && Enumerable.Range(before + 1, i - before - 1).All(index => chart.Points[index].IsMissing))
                        context.DrawLine(gapPen, new Point(GetX(before), GetY(series.Values[before]!.Value)), point);
                    last = i;
                    // Ein einzelner Wert ohne Nachbarn ergibt keine Linie.
                    if ((i == 0 || series.Values[i - 1] is null) && (i == series.Values.Count - 1 || series.Values[i + 1] is null))
                        context.DrawEllipse(brush, null, point, 4, 4);
                }
            }

            geometry.Freeze();
            context.DrawGeometry(null, new Pen(brush, LineThickness) { LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, geometry);
        }

        void DrawTip(DrawingContext context, HistoryChart shown, int index)
        {
            double x = GetX(index);
            context.DrawLine(CursorPen, new Point(x, _plot.Top), new Point(x, _plot.Bottom));
            var lines = new List<(FormattedText Text, Brush? Brush)> { (Format(shown.Points[index].Label, TextSize, TextBrush, BoldFace), null) };
            for (int i = 0; i < shown.Series.Count; i++)
            {
                if (shown.Series[i].Values[index] is not double value)
                    continue;
                Brush brush = GetBrush(shown, i);
                context.DrawEllipse(brush, new Pen(SurfaceBrush, 2), new Point(x, GetY(value)), 5, 5);
                string name = shown.Series.Count > 1 ? $"{shown.Series[i].Name}: " : string.Empty;
                lines.Add((Format(name + shown.Format(value), TextSize, TextBrush), brush));
            }
            if (lines.Count == 1 && shown.Points[index].IsMissing)
                lines.Add((Format(L.T("nicht aufgezeichnet"), TextSize, HintBrush), null));
            if (shown.Points[index].Events.Count > 0)
                lines.Add((Format(shown.Points[index].EventText, TextSize, HintBrush), null));

            double width = lines.Max(line => line.Text.Width + (line.Brush is null ? 0 : 14)) + 16, height = lines.Sum(line => line.Text.Height) + 12;
            double tipLeft = x + 12 + width <= ActualWidth ? x + 12 : Math.Max(0, x - 12 - width);
            double tipTop = Math.Max(0, Math.Min(_plot.Top + 4, ActualHeight - height));
            context.DrawRoundedRectangle(TipBrush, TipPen, new Rect(tipLeft, tipTop, width, height), 4, 4);
            double y = tipTop + 6;
            foreach ((FormattedText text, Brush? brush) in lines)
            {
                if (brush is not null)
                    context.DrawRectangle(brush, null, new Rect(tipLeft + 8, y + text.Height / 2 - 1.5, 9, 3));
                context.DrawText(text, new Point(tipLeft + 8 + (brush is null ? 0 : 14), y));
                y += text.Height;
            }
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        int? hovered = null;
        if (Chart is HistoryChart { Points.Count: > 0 } chart && _plot.Width > 1 && e.GetPosition(this).Y >= _plot.Top)
        {
            double position = (e.GetPosition(this).X - _plot.Left) / _plot.Width * Math.Max(1, chart.Points.Count - 1);
            hovered = Math.Clamp((int)Math.Round(position), 0, chart.Points.Count - 1);
        }

        SetHovered(hovered);
    }

    protected override void OnMouseLeave(MouseEventArgs e) => SetHovered(null);

    private void SetHovered(int? hovered)
    {
        if (_hovered == hovered)
            return;
        _hovered = hovered;
        InvalidateVisual();
    }

    private double DrawLegend(DrawingContext drawing, HistoryChart chart, double top)
    {
        if (chart.Series.Count < 2)
            return top;
        double x = 0;
        for (int i = 0; i < chart.Series.Count; i++)
        {
            FormattedText text = Format(chart.Series[i].Name, TextSize, TextBrush);
            if (x > 0 && x + 16 + text.Width > ActualWidth)
            {
                x = 0;
                top += text.Height + 2;
            }
            drawing.DrawRectangle(GetBrush(chart, i), null, new Rect(x, top + text.Height / 2 - 1.5, 12, 3));
            drawing.DrawText(text, new Point(x + 16, top));
            x += text.Width + 30;
        }

        return top + Format("X", TextSize, TextBrush).Height;
    }

    private void DrawTimeAxis(DrawingContext drawing, HistoryChart chart)
    {
        List<FormattedText> labels = chart.Points.Select(point => Format(point.AxisLabel, TextSize, HintBrush)).ToList();
        double needed = labels.Max(label => label.Width) + 14;
        int step = Math.Max(1, (int)Math.Ceiling(needed * Math.Max(1, chart.Points.Count - 1) / _plot.Width));
        // Vom neuesten Zeitpunkt aus beschriften, damit er immer dabei ist.
        for (int i = chart.Points.Count - 1; i >= 0; i -= step)
        {
            double x = Math.Clamp(GetX(_plot, chart.Points.Count, i) - labels[i].Width / 2, 0, Math.Max(0, ActualWidth - labels[i].Width));
            drawing.DrawText(labels[i], new Point(x, _plot.Bottom + 4));
        }
    }

    private static double GetX(Rect plot, int count, int index) =>
        count > 1 ? plot.Left + plot.Width * index / (count - 1) : plot.Left + plot.Width / 2;

    private static bool IsShaded(HistoryPoint point) => !point.IsLongPeriod && point.Events.Any(name => name != Diagnostic.TownEvents.FrozenPort);

    /// <summary>
    /// Runde Achsenwerte. Die Achse beginnt bei null, außer wenn die Werte dicht beieinander liegen
    /// und ihre Veränderung sonst nicht zu sehen wäre.
    /// </summary>
    private static (double Bottom, double Top, double Step) GetScale(double lowest, double highest, int count)
    {
        if (lowest > 0 && highest - lowest > highest * 0.3)
            lowest = 0;
        if (highest < 0)
            highest = 0;
        if (highest - lowest < 1e-9)
            (lowest, highest) = highest == 0 ? (0, 1) : (Math.Min(0, highest), Math.Max(0, highest));
        double rough = (highest - lowest) / count, power = Math.Pow(10, Math.Floor(Math.Log10(rough)));
        double step = new[] { 1, 2, 2.5, 5, 10 }.Select(factor => factor * power).First(value => value >= rough * 0.999);
        double bottom = Math.Floor(lowest / step + 1e-9) * step, top = Math.Ceiling(highest / step - 1e-9) * step;
        return (bottom, top > bottom ? top : bottom + step, step);
    }

    private static string FormatValue(double value, double step)
    {
        if (Math.Abs(value) < step / 1000)
            return "0";
        if (step >= 100_000)
            return (value / 1e6).ToString("0.##", CultureInfo.CurrentCulture) + L.T(" Mio.");
        return value.ToString(step >= 1 && step % 1 == 0 ? "N0" : step >= 0.1 ? "0.0" : "0.00", CultureInfo.CurrentCulture);
    }

    private static Brush GetBrush(HistoryChart chart, int index) => SeriesBrushes[(chart.Series[index].Color ?? index) % SeriesBrushes.Length];

    private FormattedText Format(string text, double size, Brush brush, Typeface? face = null) => new(
        text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face ?? NormalFace, size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static Brush CreateBrush(string color)
    {
        var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(color));
        brush.Freeze();
        return brush;
    }

    private static Pen CreatePen(string color, double thickness)
    {
        var pen = new Pen(CreateBrush(color), thickness);
        pen.Freeze();
        return pen;
    }
}

/// <summary>Ordnet Grafiken im Raster an: eine füllt die ganze Fläche, mehrere stehen in gleich großen Feldern nebeneinander.</summary>
public sealed class HistoryPanel : Panel
{
    private const double SmallestWidth = 330, SmallestHeight = 210, Gap = 12;

    public static readonly DependencyProperty ViewHeightProperty = DependencyProperty.Register(
        nameof(ViewHeight), typeof(double), typeof(HistoryPanel), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    /// <summary>Sichtbare Höhe; das Raster füllt sie mindestens aus.</summary>
    public double ViewHeight { get => (double)GetValue(ViewHeightProperty); set => SetValue(ViewHeightProperty, value); }

    protected override Size MeasureOverride(Size available)
    {
        double width = double.IsInfinity(available.Width) ? 900 : available.Width;
        (int columns, int rows, Size cell) = GetGrid(width);
        foreach (UIElement child in InternalChildren)
            child.Measure(cell);
        return new Size(width, rows == 0 ? 0 : rows * (cell.Height + Gap) - Gap);
    }

    protected override Size ArrangeOverride(Size final)
    {
        (int columns, _, Size cell) = GetGrid(final.Width);
        for (int i = 0; i < InternalChildren.Count; i++)
            InternalChildren[i].Arrange(new Rect(new Point(i % columns * (cell.Width + Gap), i / columns * (cell.Height + Gap)), cell));
        return final;
    }

    private (int Columns, int Rows, Size Cell) GetGrid(double width)
    {
        int count = InternalChildren.Count;
        int columns = Math.Clamp((int)((width + Gap) / (SmallestWidth + Gap)), 1, Math.Max(1, count));
        int rows = (count + columns - 1) / columns;
        double height = rows == 0 ? 0 : Math.Max(SmallestHeight, (ViewHeight - (rows - 1) * Gap) / rows);
        return (columns, rows, new Size(Math.Max(1, (width - (columns - 1) * Gap) / columns), height));
    }
}
