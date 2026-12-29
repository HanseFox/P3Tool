using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace P3Tool;

/// <summary>Karte mit doppeltem Rahmen und weichem Schatten.</summary>
public sealed class Card : Border
{
    private const double InnerFrameInset = 3.5;
    private static readonly Brush ShadowBrush = CreateShadowBrush();

    public Card() => SnapsToDevicePixels = true;

    protected override void OnRender(DrawingContext drawing)
    {
        // Selbst gezeichnet, denn ein Effekt würde den Text der Karte unscharf und das Blättern langsam machen.
        for (int size = 1; size <= 3; size++)
            drawing.DrawRoundedRectangle(ShadowBrush, null, new Rect(size, size, ActualWidth, ActualHeight), 2, 2);
        base.OnRender(drawing);
        if (ActualWidth > InnerFrameInset * 4 && ActualHeight > InnerFrameInset * 4)
            drawing.DrawRectangle(null, new Pen(BorderBrush, 1), new Rect(InnerFrameInset, InnerFrameInset, ActualWidth - 2 * InnerFrameInset, ActualHeight - 2 * InnerFrameInset));
    }

    private static Brush CreateShadowBrush()
    {
        var brush = new SolidColorBrush(Color.FromArgb(0x1C, 0, 0, 0));
        brush.Freeze();
        return brush;
    }
}
