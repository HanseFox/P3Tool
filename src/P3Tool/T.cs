using System.Windows.Markup;

namespace P3Tool;

/// <summary>Übersetzter Text in XAML: <c>Text="{local:T 'Deutscher Text'}"</c>.</summary>
[MarkupExtensionReturnType(typeof(string))]
public sealed class T(string text) : MarkupExtension
{
    [ConstructorArgument("text")]
    public string Text { get; set; } = text;

    public override object ProvideValue(IServiceProvider serviceProvider) => L.T(Text);
}
