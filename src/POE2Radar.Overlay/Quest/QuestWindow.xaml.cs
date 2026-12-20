using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Input;

namespace POE2Radar.Overlay;

public sealed record QuestSettings(
    [property: JsonPropertyName("quests")] bool Quests = true,
    [property: JsonPropertyName("route")] bool Route = true,
    [property: JsonPropertyName("tiles")] bool Tiles = true,
    [property: JsonPropertyName("reveal")] bool Reveal = true);

public sealed record Choice(string? Id, string Label)
{
    public static readonly Choice Automatic = new(null, "По квесту");
}

public sealed record QuestView(string Character, string Zone, string Objective, Choice[] Choices)
{
    public static readonly QuestView Empty = new("—", "—", "—", [Choice.Automatic]);
}

public sealed record QuestClient(int Pid, string Name, DateTime Started)
{
    public static readonly QuestClient Automatic = new(0, "", default);
    public string Label => Pid == 0 ? "Авто" : $"PID {Pid} · {Name}";

    internal void VerifyStart(DateTime? started)
    {
        if (started != Started)
            throw new InvalidOperationException($"Клиент PID {Pid} закрыт. Выберите другой клиент.");
    }
}

public interface IQuestSession
{
    QuestClient[] Clients();
    void Run(QuestClient client, CancellationToken stop, Action<QuestView> update, Action toggleRoute);
    QuestSettings Settings { set; }
    string? Manual { set; }
}

public partial class QuestWindow : Window
{
    private readonly string _file;
    private readonly IQuestSession _session;
    private CancellationTokenSource? _running;
    private bool _closing;
    private Choice[]? _choices;

    [STAThread]
    public static void Main()
    {
        var path = Environment.GetEnvironmentVariable("POE2RADAR_CONFIG_DIR");
        var config = !string.IsNullOrEmpty(path) && Path.IsPathFullyQualified(path)
            ? path : Path.Combine(AppContext.BaseDirectory, "config");
        var app = new Application();
        app.Run(new QuestWindow(config, new QuestSession(config)));
    }

    public QuestWindow(string directory, IQuestSession session)
    {
        InitializeComponent();
        _file = Path.Combine(directory, "quest_settings.json");
        _session = session;
        QuestSettings settings = new();
        try
        {
            if (File.Exists(_file))
                settings = JsonSerializer.Deserialize<QuestSettings>(File.ReadAllText(_file))
                    ?? throw new JsonException("Пустой файл настроек.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        { ShowError(ex.Message); }

        _session.Settings = settings;
        Quests.IsChecked = settings.Quests;
        Route.IsChecked = settings.Route;
        Tiles.IsChecked = settings.Tiles;
        Reveal.IsChecked = settings.Reveal;
        foreach (var toggle in new[] { Quests, Route, Tiles, Reveal })
        {
            toggle.Checked += SaveSettings;
            toggle.Unchecked += SaveSettings;
        }
        Client.ItemsSource = new[] { QuestClient.Automatic };
        Client.SelectedIndex = 0;
        Target.SelectionChanged += (_, _) => _session.Manual = (Target.SelectedItem as Choice)?.Id;
        UpdateView(QuestView.Empty);
    }

    private void RefreshClients(object? sender, EventArgs e)
    {
        var selection = Client.SelectedItem as QuestClient;
        try
        {
            Client.ItemsSource = new[] { QuestClient.Automatic }.Concat(_session.Clients()).ToArray();
            Client.SelectedItem = selection;
            if (selection != null && Client.SelectedIndex < 0)
                ShowError($"Клиент PID {selection.Pid} закрыт. Выберите другой клиент.");
        }
        catch (Exception ex) { ShowError(ex.Message); }
    }

    private void SaveSettings(object sender, RoutedEventArgs e)
    {
        var settings = new QuestSettings(Quests.IsChecked == true, Route.IsChecked == true,
            Tiles.IsChecked == true, Reveal.IsChecked == true);
        _session.Settings = settings;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, JsonSerializer.Serialize(settings));
            ShowError("");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        { ShowError(ex.Message); }
    }

    private void UpdateView(QuestView view)
    {
        Character.Text = view.Character;
        Zone.Text = view.Zone;
        Objective.Text = view.Objective;
        if (_choices == view.Choices) return;
        _choices = view.Choices;
        Target.ItemsSource = _choices;
        Target.SelectedIndex = 0;
    }

    private void ShowError(string message)
    {
        Error.Text = message;
        Error.Visibility = message.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void ToggleSession(object sender, RoutedEventArgs e)
    {
        if (_running is not null) { _running.Cancel(); return; }
        if (Client.SelectedItem is not QuestClient client)
        {
            ShowError("Выберите клиент игры.");
            return;
        }
        Client.IsEnabled = false;
        using var owner = new CancellationTokenSource();
        _running = owner;
        Start.Content = "Стоп";
        ShowError("");
        try
        {
            void ToggleRoute() => Dispatcher.InvokeAsync(() =>
            {
                if (_running == owner && !owner.IsCancellationRequested)
                    Route.IsChecked = Route.IsChecked != true;
            });
            await Task.Factory.StartNew(() => _session.Run(client, owner.Token, view =>
                Dispatcher.InvokeAsync(() => { if (_running == owner) UpdateView(view); }), ToggleRoute),
                CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
        }
        catch (Exception ex) { ShowError(ex.Message); }
        finally
        {
            _running = null;
            Client.IsEnabled = true;
            Start.Content = "Старт";
            UpdateView(QuestView.Empty);
            if (_closing) Close();
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (_running is not null)
        {
            e.Cancel = true;
            _closing = true;
            _running.Cancel();
        }
        base.OnClosing(e);
    }

    private void DragHeader(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed) DragMove();
    }

    private void MinimizeWindow(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void CloseWindow(object sender, RoutedEventArgs e) => Close();
}
