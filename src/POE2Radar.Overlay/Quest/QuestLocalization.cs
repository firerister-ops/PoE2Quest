using System.Collections.Concurrent;
using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Data;
using System.Windows.Markup;

namespace POE2Radar.Overlay;

internal sealed record QuestLocale(string Code, string Name);

internal sealed class QuestLanguage : INotifyPropertyChanged
{
    internal static QuestLanguage Current { get; } = new();

    public string Code { get; private set; } = QuestText.DefaultLanguage;
    public event PropertyChangedEventHandler? PropertyChanged;

    internal void Select(string code)
    {
        if (Code == code) return;
        Code = code;
        PropertyChanged?.Invoke(this, new(nameof(Code)));
    }
}

public sealed class LocExtension(string source) : MarkupExtension
{
    public override object ProvideValue(IServiceProvider serviceProvider) => new Binding(nameof(QuestLanguage.Code))
    {
        Source = QuestLanguage.Current,
        Mode = BindingMode.OneWay,
        Converter = QuestText.Converter,
        ConverterParameter = source
    }.ProvideValue(serviceProvider);
}

internal static partial class QuestText
{
    internal const string DefaultLanguage = "en";

    internal static IReadOnlyList<QuestLocale> Languages { get; } =
    [
        new("ru", "Русский"), new("en", "English"), new("fr", "Français"),
        new("de", "Deutsch"), new("es", "Español"), new("ja", "日本語"),
        new("ko", "한국어"), new("pt-BR", "Português (Brasil)"), new("th", "ไทย"), new("tr", "Türkçe"),
    ];

    private static readonly Lazy<Dictionary<string, Dictionary<string, string>>> Catalog = new(LoadCatalog);
    private static readonly Lazy<(string Text, Regex Pattern)[]> Templates = new(() =>
        Catalog.Value.Keys.Where(t => Insert().IsMatch(t)).Select(t =>
            (t, new Regex(@"\A" + Insert().Replace(Regex.Escape(t).Replace(@"\{", "{"), @"(?<arg$1>.+?)")
                + @"\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(20)))).ToArray());
    private static readonly ConcurrentDictionary<(string Language, string Source), string> Cache = new();
    internal static IValueConverter Converter { get; } = new LocalizedBinding();

    [GeneratedRegex(@"\{(\d+)}", RegexOptions.CultureInvariant)]
    private static partial Regex Insert();

    [GeneratedRegex(@"(\s*(?:→|·|\|)\s*)", RegexOptions.CultureInvariant)]
    private static partial Regex Separators();

    internal static string Normalize(string? code) =>
        Languages.Any(l => l.Code == code) ? code! : DefaultLanguage;

    internal static string Text(string? source, string locale)
    {
        if (string.IsNullOrEmpty(source)) return "";
        return Cache.GetOrAdd((locale, source), static key => Localize(key.Source, key.Language));
    }

    private static Dictionary<string, Dictionary<string, string>> LoadCatalog()
    {
        using var stream = typeof(QuestText).Assembly.GetManifestResourceStream("QuestLocales.json")
            ?? throw new InvalidOperationException("The quest translation catalog is missing.");
        return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(stream)!;
    }

    private static string Localize(string source, string locale)
    {
        var trimmed = source.Trim();
        if (Catalog.Value.TryGetValue(trimmed, out var exact) && exact.TryGetValue(locale, out var translated))
            return translated;
        if (locale == "ru" || string.IsNullOrWhiteSpace(trimmed)) return source;
        foreach (var (format, pattern) in Templates.Value)
        {
            if (!Catalog.Value[format].TryGetValue(locale, out var template)) continue;
            var match = pattern.Match(trimmed);
            if (!match.Success) continue;
            return Insert().Replace(template, m => Text(match.Groups["arg" + m.Groups[1].Value].Value, locale));
        }
        var pieces = Separators().Split(trimmed);
        for (int i = 0; i + 1 < pieces.Length; i += 2)
            pieces[i] = Text(pieces[i], locale);
        if (pieces.Length > 1)
        {
            pieces[^1] = Text(pieces[^1], locale);
            return string.Concat(pieces);
        }
        return source;
    }

    private sealed class LocalizedBinding : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            Text((string)parameter, value as string ?? DefaultLanguage);

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            Binding.DoNothing;
    }
}
