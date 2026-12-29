using System.Globalization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Diagnostic;
using P3Tool.Services;
using P3Tool.ViewModels;

namespace P3Tool;

/// <summary>
/// Seekarte des Spiels mit Städten, Schiffen und Lieferungen. Sie füllt den verfügbaren Platz; das Mausrad vergrößert,
/// Ziehen verschiebt, ein Klick wählt eine Stadt.
/// </summary>
public sealed class GameMap : FrameworkElement
{
    // Die Karte ohne ihren gemalten Rahmen, in Kartenpunkten des Spiels.
    private static readonly Rect View = new(68, 68, 2264, 1664);
    private const double MapWidth = 2400, MapHeight = 1800, MatrixWidth = 640 * SeaMap.CellSize, MatrixHeight = 472 * SeaMap.CellSize;
    private const double LargestZoom = 8, SmallestSymbol = 0.62, HitDistance = 9, DragDistance = 4;
    private const int LabeledShips = 40, CurvePoints = 28, IconColumns = 4, NameColumns = 3;

    private static readonly Typeface TextTypeface = new("Segoe UI"), BoldTypeface = new(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
    private static readonly Brush WaterBrush = CreateBrush(0x1B, 0x3F, 0x75), PlateBrush = CreateBrush(0x14, 0x22, 0x2E, 0xD8), TownPlateBrush = CreateBrush(0x14, 0x22, 0x2E, 0x99);

    /// <summary>Strich der Autoroute im Wappen, Farbe aus dem Spielcode (0x44CF28).</summary>
    private static readonly Brush AutoTradeBrush = CreateBrush(0xC8, 0xC8, 0x00);
    private static readonly Pen StripePen = CreatePen(Brushes.White, 1);

    /// <summary>Farben der Lieferungen nach <see cref="DeliveryKind"/>.</summary>
    public static readonly IReadOnlyList<Brush> DeliveryBrushes = new[] { CreateBrush(0xD9, 0x8A, 0x00), CreateBrush(0x1F, 0xA3, 0xC4), CreateBrush(0xE0, 0x55, 0x9A) };

    /// <summary>Rahmen der Importe.</summary>
    public static readonly Brush ImportBrush = CreateBrush(0x6C, 0xC2, 0x4A);

    public static readonly DependencyProperty ImagesProperty = Register<GameImages>(nameof(Images));
    public static readonly DependencyProperty TownsProperty = Register<IReadOnlyList<MapTown>>(nameof(Towns));
    public static readonly DependencyProperty ShipsProperty = Register<IReadOnlyList<MapShip>>(nameof(Ships));
    public static readonly DependencyProperty DeliveriesProperty = Register<IReadOnlyList<MapDelivery>>(nameof(Deliveries));
    public static readonly DependencyProperty ImportsProperty = Register<IReadOnlyList<MapImport>>(nameof(Imports));
    public static readonly DependencyProperty SelectedTownProperty = DependencyProperty.Register(
        nameof(SelectedTown), typeof(string), typeof(GameMap),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));

    private readonly List<(Rect Area, MapImport Import)> _importAreas = new();
    private double _zoom = 1;
    private Point _center = new(View.X + View.Width / 2, View.Y + View.Height / 2);
    private Point? _dragStart;
    private Point _mouseDown;
    private MapDelivery? _hovered;
    private Point _mouse;

    public GameMap()
    {
        ClipToBounds = true;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
    }

    public GameImages? Images { get => (GameImages?)GetValue(ImagesProperty); set => SetValue(ImagesProperty, value); }
    public IReadOnlyList<MapTown>? Towns { get => (IReadOnlyList<MapTown>?)GetValue(TownsProperty); set => SetValue(TownsProperty, value); }
    public IReadOnlyList<MapShip>? Ships { get => (IReadOnlyList<MapShip>?)GetValue(ShipsProperty); set => SetValue(ShipsProperty, value); }
    public IReadOnlyList<MapDelivery>? Deliveries { get => (IReadOnlyList<MapDelivery>?)GetValue(DeliveriesProperty); set => SetValue(DeliveriesProperty, value); }

    public IReadOnlyList<MapImport>? Imports { get => (IReadOnlyList<MapImport>?)GetValue(ImportsProperty); set => SetValue(ImportsProperty, value); }

    /// <summary>Angeklickte Stadt; null ohne Auswahl.</summary>
    public string? SelectedTown { get => (string?)GetValue(SelectedTownProperty); set => SetValue(SelectedTownProperty, value); }

    private double Scale => Math.Min(ActualWidth / View.Width, ActualHeight / View.Height) * _zoom;

    /// <summary>Größe der Symbole; sie schrumpfen weniger als die Karte, damit man sie noch erkennt.</summary>
    private double SymbolScale => Math.Clamp(Scale, SmallestSymbol, 1.5);

    // Zeichnen --------------------------------------------------------------------------------

    protected override void OnRender(DrawingContext drawing)
    {
        drawing.DrawRectangle(WaterBrush, null, new Rect(RenderSize));
        double scale = Scale;
        if (scale <= 0)
            return;

        // Der gemalte Rahmen der Spielkarte bleibt verborgen.
        drawing.PushClip(new RectangleGeometry(new Rect(ToScreen(View.TopLeft), ToScreen(View.BottomRight))));
        if (Images?.Map is BitmapSource map)
            drawing.DrawImage(map, new Rect(ToScreen(new Point(0, 0)), new Size(MapWidth * scale, MapHeight * scale)));
        else if (Images?.Matrix is BitmapSource matrix)
            drawing.DrawImage(matrix, new Rect(ToScreen(new Point(SeaMap.Offset, SeaMap.Offset)), new Size(MatrixWidth * scale, MatrixHeight * scale)));
        drawing.Pop();

        IReadOnlyList<MapDelivery> deliveries = Deliveries ?? Array.Empty<MapDelivery>();
        double largest = deliveries.Count == 0 ? 1 : deliveries.Max(entry => entry.Barrels);
        foreach (MapDelivery delivery in deliveries.OrderBy(entry => entry == _hovered))
            DrawDelivery(drawing, delivery, largest);

        // Beschriftungen weichen einander und den Stadtsymbolen aus.
        var occupied = new List<Rect>();
        foreach (MapTown town in Towns ?? Array.Empty<MapTown>())
            occupied.Add(DrawTown(drawing, town));
        foreach (MapTown town in Towns ?? Array.Empty<MapTown>())
            DrawTownName(drawing, town, occupied);
        _importAreas.Clear();
        foreach (MapImport import in Imports ?? Array.Empty<MapImport>())
            DrawImport(drawing, import, occupied);
        foreach (MapDelivery delivery in deliveries.OrderByDescending(entry => entry == _hovered).ThenByDescending(entry => entry.Barrels))
            DrawDeliveryLabel(drawing, delivery, occupied);

        DrawShips(drawing, Ships ?? Array.Empty<MapShip>());
        if (_hovered is MapDelivery hovered)
            DrawPlate(drawing, hovered);
    }

    private Rect GetTownArea(MapTown town)
    {
        double size = 26 * SymbolScale;
        Point center = ToScreen(new Point(town.SymbolX + 13, town.SymbolY + 13));
        return new Rect(center.X - size / 2, center.Y - size / 2, size, size);
    }

    private Rect DrawTown(DrawingContext drawing, MapTown town)
    {
        Rect area = GetTownArea(town);
        if (Images?.Towns.ElementAtOrDefault((int)town.Mark) is BitmapSource symbol)
        {
            drawing.DrawImage(symbol, area);
        }
        else
        {
            Point center = new(area.X + area.Width / 2, area.Y + area.Height / 2);
            drawing.DrawEllipse(town.Mark == TownMark.Home ? Brushes.RoyalBlue : Brushes.Firebrick, StripePen, center, area.Width * 0.35, area.Width * 0.35);
            if (town.Mark == TownMark.Office)
                drawing.DrawEllipse(Brushes.RoyalBlue, StripePen, center, area.Width * 0.18, area.Width * 0.18);
        }

        if (town.Name == SelectedTown)
            drawing.DrawEllipse(null, new Pen(Brushes.White, 2), new Point(area.X + area.Width / 2, area.Y + area.Height / 2), area.Width * 0.6, area.Width * 0.6);
        return area;
    }

    private void DrawTownName(DrawingContext drawing, MapTown town, List<Rect> occupied)
    {
        FormattedText text = CreateText(town.Name, 11, Brushes.White, town.Name == SelectedTown);
        Rect area = GetTownArea(town);
        double width = text.Width + 6, height = text.Height;
        double middle = area.Y + (area.Height - height) / 2, left = area.X + (area.Width - width) / 2;
        Rect[] places =
        {
            new(area.Right + 1, middle, width, height), new(area.X - width - 1, middle, width, height),
            new(left, area.Bottom, width, height), new(left, area.Y - height, width, height),
            new(area.Right, area.Y - height, width, height), new(area.X - width, area.Y - height, width, height),
            new(area.Right, area.Bottom, width, height), new(area.X - width, area.Bottom, width, height)
        };
        Rect place = places.FirstOrDefault(entry => IsFree(entry, occupied), places[0]);
        drawing.DrawRoundedRectangle(TownPlateBrush, null, place, 3, 3);
        drawing.DrawText(text, new Point(place.X + 3, place.Y));
        occupied.Add(place);
    }

    /// <summary>Warensymbole der täglichen Importe neben der Stadt; bei einer angeklickten Stadt mit Mengen.</summary>
    private void DrawImport(DrawingContext drawing, MapImport import, List<Rect> occupied)
    {
        if (Towns?.FirstOrDefault(entry => entry.Name == import.Town) is not MapTown town)
            return;
        bool showsAmounts = SelectedTown == import.Town;
        List<FormattedText?> texts = import.Goods.Select(cargo => showsAmounts || cargo.Icon is null
            ? CreateText(showsAmounts ? cargo.AmountText : cargo.Name, 11, Brushes.White) : null).ToList();
        FormattedText? title = showsAmounts ? CreateText(L.T("Tägliche Importe"), 11, Brushes.White, true) : null;
        List<double> widths = import.Goods.Zip(texts, (cargo, text) => (cargo.Icon is null ? 0 : IconSize) + (text is null ? 0 : text.Width + (cargo.Icon is null ? 0 : 4))).ToList();
        double width = 6 + (showsAmounts ? Math.Max(title!.Width, widths.Max()) : widths.Sum() + 3 * (widths.Count - 1));
        double height = 4 + (showsAmounts ? title!.Height + widths.Count * GoodCellHeight : IconSize);

        Rect area = GetTownArea(town);
        double middle = area.Y + (area.Height - height) / 2, left = area.X + (area.Width - width) / 2;
        List<Rect> places = new();
        for (double gap = 2; gap <= (showsAmounts ? 322 : 82); gap += 10)
            places.AddRange(new Rect[]
            {
                new(left, area.Bottom + gap, width, height), new(left, area.Y - height - gap, width, height),
                new(area.X - width - gap, middle, width, height), new(area.Right + gap, middle, width, height),
                new(area.Right + gap, area.Bottom + gap, width, height), new(area.X - width - gap, area.Bottom + gap, width, height),
                new(area.Right + gap, area.Y - height - gap, width, height), new(area.X - width - gap, area.Y - height - gap, width, height)
            });
        Rect place = places.FirstOrDefault(entry => IsFree(entry, occupied), Rect.Empty);
        if (place.IsEmpty)
            return;

        // Steht das Schild nicht direkt an der Stadt, zeigt ein Strich zur Stadt.
        Point center = GetTownCenter(town), near = new(Math.Clamp(center.X, place.Left, place.Right), Math.Clamp(center.Y, place.Top, place.Bottom));
        if ((near - center).Length > area.Width / 2 + 4)
            drawing.DrawLine(new Pen(ImportBrush, 1.5), center, near);
        drawing.DrawRoundedRectangle(PlateBrush, new Pen(ImportBrush, 1.5), place, 4, 4);
        double x = place.X + 3, y = place.Y + 2;
        if (title is not null)
        {
            drawing.DrawText(title, new Point(x, y));
            y += title.Height;
        }

        for (int index = 0; index < import.Goods.Count; index++)
        {
            double textLeft = x;
            if (import.Goods[index].Icon is BitmapSource icon)
            {
                drawing.DrawImage(icon, new Rect(x, y + (showsAmounts ? 1 : 0), IconSize, IconSize));
                textLeft += IconSize + 4;
            }

            if (texts[index] is FormattedText text)
                drawing.DrawText(text, new Point(textLeft, y + ((showsAmounts ? GoodCellHeight : IconSize) - text.Height) / 2));
            (x, y) = showsAmounts ? (x, y + GoodCellHeight) : (x + widths[index] + 3, y);
        }

        occupied.Add(place);
        _importAreas.Add((place, import));
    }

    private bool IsFree(Rect place, List<Rect> occupied) =>
        new Rect(RenderSize).Contains(place) && !occupied.Any(other => other.IntersectsWith(place));

    /// <summary>Punkte des Bogens zwischen zwei Städten. Hin- und Rückweg krümmen sich in verschiedene Richtungen.</summary>
    private Point[] GetCurve(MapDelivery delivery)
    {
        Point start = GetTownCenter(delivery.From), end = GetTownCenter(delivery.To);
        Vector direction = end - start;
        if (direction.Length < 1)
            return new[] { start, end };
        double radius = Math.Min(13 * SymbolScale + 2, direction.Length / 4);
        Vector side = new(direction.Y * 0.14, -direction.X * 0.14);
        Point control = start + direction / 2 + side;
        Vector leave = control - start, arrive = end - control;
        leave.Normalize();
        arrive.Normalize();
        (start, end) = (start + leave * radius, end - arrive * radius);
        return Enumerable.Range(0, CurvePoints + 1).Select(index =>
        {
            double t = (double)index / CurvePoints, rest = 1 - t;
            return new Point(rest * rest * start.X + 2 * rest * t * control.X + t * t * end.X, rest * rest * start.Y + 2 * rest * t * control.Y + t * t * end.Y);
        }).ToArray();
    }

    private Point GetTownCenter(MapTown town) => ToScreen(new Point(town.SymbolX + 13, town.SymbolY + 13));

    private void DrawDelivery(DrawingContext drawing, MapDelivery delivery, double largest)
    {
        Point[] points = GetCurve(delivery);
        double width = 1.8 + 5 * Math.Sqrt(delivery.Barrels / Math.Max(1, largest)), head = 6 + width * 1.3;
        Point tip = points[^1];
        Vector arrive = tip - points[^3];
        if (arrive.Length < 0.1)
            return;
        arrive.Normalize();
        Point neck = tip - arrive * head;
        Vector side = new(-arrive.Y * head * 0.55, arrive.X * head * 0.55);

        var line = new StreamGeometry();
        using (StreamGeometryContext context = line.Open())
        {
            context.BeginFigure(points[0], isFilled: false, isClosed: false);
            context.PolyLineTo(points.Where(point => (tip - point).Length > head).Skip(1).Append(neck).ToList(), isStroked: true, isSmoothJoin: true);
        }

        var arrow = new StreamGeometry();
        using (StreamGeometryContext context = arrow.Open())
        {
            context.BeginFigure(tip, isFilled: true, isClosed: true);
            context.PolyLineTo(new[] { neck + side, neck - side }, isStroked: true, isSmoothJoin: false);
        }

        bool isDimmed = _hovered is not null && _hovered != delivery;
        drawing.PushOpacity(isDimmed ? 0.35 : 1);
        Brush brush = DeliveryBrushes[(int)delivery.Kind];
        drawing.DrawGeometry(null, new Pen(PlateBrush, width + 2.5), line);
        // Der Ausgleich zwischen Regionen ist zusätzlich gestrichelt, damit ihn nicht nur die Farbe unterscheidet.
        drawing.DrawGeometry(null, new Pen(brush, width) { DashStyle = delivery.Kind == DeliveryKind.BetweenRegions ? new DashStyle(new double[] { 3, 1.2 }, 0) : DashStyles.Solid, DashCap = PenLineCap.Flat }, line);
        drawing.DrawGeometry(brush, new Pen(PlateBrush, 1.2), arrow);
        drawing.Pop();
    }

    private void DrawDeliveryLabel(DrawingContext drawing, MapDelivery delivery, List<Rect> occupied)
    {
        if (_hovered is not null && _hovered != delivery)
            return;
        Point[] points = GetCurve(delivery);
        // Bei einer ausgewählten Stadt oder wenigen Waren stehen die Mengen direkt am Pfeil, sonst nur die Summe.
        bool showsGoods = delivery.Goods.Count == 1 || SelectedTown is not null || (Deliveries?.Count ?? 0) <= 4;
        FormattedText total = CreateText(L.F($"{delivery.Barrels.ToString("N0", CultureInfo.CurrentCulture)} Fass"), 11, Brushes.White, true);
        Size size = !showsGoods ? new Size(total.Width, total.Height)
            : delivery.Goods is [MapCargo { Icon: not null } single] ? new Size(IconSize + 5 + CreateText(single.AmountText, 11, Brushes.White).Width, GoodCellHeight)
            : GetGoodsSize(delivery.Goods);
        var plate = new Size(size.Width + 8, size.Height + 4);
        // Auf dem Bogen; zur Not daneben, wenn die Waren selbst zu sehen sind. Weit weg nur, wenn die Zuordnung klar bleibt.
        IEnumerable<Point> spots = new[] { 0.5, 0.4, 0.6, 0.3, 0.7, 0.22, 0.78, 0.15, 0.85 }.Select(position => points[(int)Math.Round(position * (points.Length - 1))]);
        if (showsGoods)
        {
            int rings = SelectedTown is not null || Deliveries?.Count <= 4 ? 6 : 2;
            Point middle = points[points.Length / 2];
            spots = spots.Concat(Enumerable.Range(1, rings).SelectMany(ring => new Vector[] { new(0, -1), new(0, 1), new(-1, 0), new(1, 0), new(-1, -1), new(1, 1), new(1, -1), new(-1, 1) }
                .Select(step => middle + new Vector(step.X * ring * plate.Width / 3, step.Y * ring * 14))));
        }

        foreach (Point point in spots)
        {
            var place = new Rect(new Point(point.X - plate.Width / 2, point.Y - plate.Height / 2), plate);
            if (!IsFree(place, occupied))
                continue;
            drawing.DrawRoundedRectangle(PlateBrush, new Pen(DeliveryBrushes[(int)delivery.Kind], 1.5), place, 4, 4);
            if (showsGoods)
                DrawGoods(drawing, delivery.Goods, new Point(place.X + 4, place.Y + 2));
            else
                drawing.DrawText(total, new Point(place.X + 4, place.Y + 2));
            occupied.Add(place);
            return;
        }
    }

    // Warenfeld: Symbol und Menge.
    private const double IconSize = 18, GoodCellWidth = 74, NamedCellWidth = 142, GoodCellHeight = 21;

    // Lange Einheiten, etwa die französischen, brauchen breitere Felder.
    private double GetCellWidth(IReadOnlyList<MapCargo> goods, bool showsNames) => Math.Max(showsNames ? NamedCellWidth : GoodCellWidth,
        goods.Max(cargo => (cargo.Icon is null ? 0 : IconSize + 4) + CreateGoodText(cargo, showsNames).Width + 8));

    private FormattedText CreateGoodText(MapCargo cargo, bool showsNames) => CreateText(
        showsNames ? $"{cargo.AmountText} {cargo.Name}" : cargo.Icon is not null ? cargo.AmountText : $"{cargo.Name} {cargo.AmountText}", cargo.Icon is not null || showsNames ? 11 : 9, Brushes.White);

    private Size GetGoodsSize(IReadOnlyList<MapCargo> goods, bool showsNames = false) => new(
        Math.Min(showsNames ? NameColumns : IconColumns, goods.Count) * GetCellWidth(goods, showsNames),
        Math.Ceiling(goods.Count / (double)(showsNames ? NameColumns : IconColumns)) * GoodCellHeight);

    private void DrawGoods(DrawingContext drawing, IReadOnlyList<MapCargo> goods, Point position, bool showsNames = false)
    {
        (int columns, double cellWidth) = (showsNames ? NameColumns : IconColumns, GetCellWidth(goods, showsNames));
        for (int index = 0; index < goods.Count; index++)
        {
            var cell = new Point(position.X + index % columns * cellWidth, position.Y + index / columns * GoodCellHeight);
            MapCargo cargo = goods[index];
            bool hasIcon = cargo.Icon is not null;
            if (hasIcon)
                drawing.DrawImage(cargo.Icon, new Rect(cell.X, cell.Y + 1, IconSize, IconSize));
            FormattedText text = CreateGoodText(cargo, showsNames);
            drawing.DrawText(text, new Point(cell.X + (hasIcon ? IconSize + 4 : 0), cell.Y + (GoodCellHeight - text.Height) / 2));
        }
    }

    /// <summary>Alle Waren der Lieferung unter dem Mauszeiger.</summary>
    private void DrawPlate(DrawingContext drawing, MapDelivery delivery)
    {
        FormattedText title = CreateText(delivery.Title, 12, Brushes.White, true);
        FormattedText total = CreateText(L.F($"{delivery.KindText} · {delivery.Barrels.ToString("N0", CultureInfo.CurrentCulture)} Fass Laderaum je Umlauf"), 11, Brushes.White);
        Size goods = GetGoodsSize(delivery.Goods, showsNames: true);
        var size = new Size(Math.Max(Math.Max(title.Width, total.Width), goods.Width) + 16, title.Height + total.Height + goods.Height + 20);
        double x = Math.Clamp(_mouse.X + 16, 4, Math.Max(4, ActualWidth - size.Width - 4)), y = Math.Clamp(_mouse.Y + 16, 4, Math.Max(4, ActualHeight - size.Height - 4));
        drawing.DrawRoundedRectangle(CreateBrush(0x14, 0x22, 0x2E, 0xF4), new Pen(DeliveryBrushes[(int)delivery.Kind], 2), new Rect(new Point(x, y), size), 5, 5);
        drawing.DrawText(title, new Point(x + 8, y + 6));
        drawing.DrawText(total, new Point(x + 8, y + 8 + title.Height));
        DrawGoods(drawing, delivery.Goods, new Point(x + 8, y + 14 + title.Height + total.Height), showsNames: true);
    }

    private void DrawShips(DrawingContext drawing, IReadOnlyList<MapShip> ships)
    {
        // Schiffe am selben Ort, etwa im Hafen, teilen sich Bild und Beschriftung.
        List<IGrouping<(int, int), MapShip>> places = ships.GroupBy(ship => (ship.X / 8, ship.Y / 8)).ToList();
        foreach (IGrouping<(int, int), MapShip> place in places.OrderBy(place => place.First().Y))
            DrawShip(drawing, place.First());
        if (ships.Count > LabeledShips)
            return;
        foreach (IGrouping<(int, int), MapShip> place in places)
        {
            Point position = ToScreen(new Point(place.First().X, place.First().Y));
            FormattedText text = CreateText(
                string.Join(", ", place.Take(3).Select(ship => ship.Label)) + (place.Count() > 3 ? $" + {place.Count() - 3}" : string.Empty), 11, Brushes.White);
            var area = new Rect(position.X - text.Width / 2 - 3, position.Y + 26 * SymbolScale, text.Width + 6, text.Height);
            drawing.DrawRoundedRectangle(PlateBrush, null, area, 3, 3);
            drawing.DrawText(text, new Point(area.X + 3, area.Y));
        }
    }

    /// <summary>Schiff und Wappen wie auf der Seekarte des Spiels (Spielcode 0x44CC90).</summary>
    private void DrawShip(DrawingContext drawing, MapShip ship)
    {
        double scale = SymbolScale;
        Point center = ToScreen(new Point(ship.X, ship.Y));
        BitmapSource? image = Images?.Ships.ElementAtOrDefault(ship.Type)?.ElementAtOrDefault(ship.Direction);
        BitmapSource? flag = ship.Flag switch { ShipFlag.Own => Images?.OwnFlag, ShipFlag.Pirate => Images?.PirateFlag, _ => Images?.RivalFlag };
        if (image is null || flag is null)
        {
            Brush fill = ship.Flag switch { ShipFlag.Own => Brushes.Blue, ShipFlag.Pirate => Brushes.Black, _ => Brushes.White };
            drawing.DrawEllipse(fill, ship.Flag == ShipFlag.Rival ? new Pen(Brushes.Black, 1) : StripePen, center, 5, 5);
            return;
        }

        var area = new Rect(center.X - image.PixelWidth * scale / 2, center.Y - image.PixelHeight * scale / 2, image.PixelWidth * scale, image.PixelHeight * scale);
        double flagWidth = flag.PixelWidth * scale, flagHeight = flag.PixelHeight * scale;
        // Eigene Wappen stehen links, alle anderen rechts vom Schiff.
        double left = ship.Flag == ShipFlag.Own ? area.X : area.Right - flagWidth;
        drawing.DrawImage(flag, new Rect(left, area.Y, flagWidth, flagHeight));
        if (ship.Count > 1)
        {
            FormattedText count = CreateText(ship.Count.ToString(CultureInfo.CurrentCulture), 10 * Math.Max(scale, 0.8), ship.Flag == ShipFlag.Rival ? Brushes.Black : Brushes.White, true);
            drawing.DrawText(count, new Point(left + (flagWidth - count.Width) / 2, area.Y + flagHeight * 0.52 - count.Height / 2));
        }

        if (ship.Flag == ShipFlag.Own && ship.IsAutoTrading)
        {
            // An ganzen Bildpunkten ausgerichtet; sonst verschwimmt das Gelb mit dem Blau des Wappens zu Grau.
            var stripe = new Rect(left + 3 * scale, area.Y + 3 * scale, flagWidth - 6 * scale, Math.Max(2, 2 * scale));
            drawing.PushGuidelineSet(new GuidelineSet(new[] { stripe.Left, stripe.Right }, new[] { stripe.Top, stripe.Bottom }));
            drawing.DrawRectangle(AutoTradeBrush, null, stripe);
            drawing.Pop();
        }

        drawing.DrawImage(image, area);
    }

    // Bedienung -------------------------------------------------------------------------------

    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        Point mouse = e.GetPosition(this), target = ToMap(mouse);
        _zoom = Math.Clamp(_zoom * (e.Delta > 0 ? 1.25 : 0.8), 1, LargestZoom);
        // Der Punkt unter dem Mauszeiger bleibt beim Vergrößern stehen.
        Point moved = ToMap(mouse);
        MoveCenter(target.X - moved.X, target.Y - moved.Y);
        e.Handled = true;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        _mouseDown = e.GetPosition(this);
        _dragStart = _mouseDown;
        CaptureMouse();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        _dragStart = null;
        ReleaseMouseCapture();
        Point mouse = e.GetPosition(this);
        // Nur die Karte der Lieferungen kennt eine Auswahl.
        if (Deliveries is null || (mouse - _mouseDown).Length > DragDistance)
            return;
        string? town = FindTown(mouse)?.Name;
        SetCurrentValue(SelectedTownProperty, town == SelectedTown ? null : town);
    }

    protected override void OnMouseLeave(MouseEventArgs e) => SetHovered(null);

    protected override void OnMouseMove(MouseEventArgs e)
    {
        Point mouse = e.GetPosition(this);
        if (_dragStart is Point start)
        {
            MoveCenter((start.X - mouse.X) / Scale, (start.Y - mouse.Y) / Scale);
            _dragStart = mouse;
            return;
        }

        MapTown? town = FindTown(mouse);
        Cursor = town is not null && Deliveries is not null ? Cursors.Hand : null;
        MapImport? import = town is not null ? Imports?.FirstOrDefault(entry => entry.Town == town.Name)
            : _importAreas.FirstOrDefault(entry => entry.Area.Contains(mouse)).Import;
        SetHovered(town is null && import is null ? FindDelivery(mouse) : null, mouse);
        List<string> hits = (Ships ?? Array.Empty<MapShip>())
            .Where(ship => (ToScreen(new Point(ship.X, ship.Y)) - mouse).Length <= 20 * SymbolScale).Select(ship => ship.ToolTip).Take(8).ToList();
        if (hits.Count == 0 && town is not null)
            hits.Add(town.ToolTip);
        if (import is not null)
            hits.Add($"{(town is null ? import.Town + "\n" : string.Empty)}{L.T("Tägliche Importe")}:\n{string.Join("\n", import.Goods.Select(cargo => cargo.AmountText))}");
        string? text = hits.Count == 0 ? null : string.Join("\n\n", hits);
        if (!Equals(ToolTip, text))
            ToolTip = text;
    }

    private MapTown? FindTown(Point mouse) => Towns?.FirstOrDefault(town => GetTownArea(town).Contains(mouse));

    private MapDelivery? FindDelivery(Point mouse) => (Deliveries ?? Array.Empty<MapDelivery>())
        .Select(delivery => (Delivery: delivery, Distance: GetCurve(delivery).Min(point => (point - mouse).Length)))
        .Where(entry => entry.Distance <= HitDistance).OrderBy(entry => entry.Distance).Select(entry => entry.Delivery).FirstOrDefault();

    private void SetHovered(MapDelivery? delivery, Point mouse = default)
    {
        if (delivery is null && _hovered is null)
            return;
        (_hovered, _mouse) = (delivery, mouse);
        InvalidateVisual();
    }

    protected override Size MeasureOverride(Size available) => new(
        double.IsInfinity(available.Width) ? View.Width / 2 : available.Width,
        double.IsInfinity(available.Height) ? View.Height / 2 : available.Height);

    private void MoveCenter(double x, double y)
    {
        double halfWidth = View.Width / 2 / _zoom, halfHeight = View.Height / 2 / _zoom;
        _center = new Point(
            Math.Clamp(_center.X + x, View.Left + halfWidth, View.Right - halfWidth), Math.Clamp(_center.Y + y, View.Top + halfHeight, View.Bottom - halfHeight));
        InvalidateVisual();
    }

    private Point ToScreen(Point map) => new(ActualWidth / 2 + (map.X - _center.X) * Scale, ActualHeight / 2 + (map.Y - _center.Y) * Scale);

    private Point ToMap(Point screen) => new(_center.X + (screen.X - ActualWidth / 2) / Scale, _center.Y + (screen.Y - ActualHeight / 2) / Scale);

    private FormattedText CreateText(string text, double size, Brush brush, bool isBold = false) => new(
        text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, isBold ? BoldTypeface : TextTypeface, size, brush, VisualTreeHelper.GetDpi(this).PixelsPerDip);

    private static DependencyProperty Register<T>(string name) => DependencyProperty.Register(
        name, typeof(T), typeof(GameMap), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    private static Brush CreateBrush(byte red, byte green, byte blue, byte alpha = 0xFF)
    {
        var brush = new SolidColorBrush(Color.FromArgb(alpha, red, green, blue));
        brush.Freeze();
        return brush;
    }

    private static Pen CreatePen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }
}
