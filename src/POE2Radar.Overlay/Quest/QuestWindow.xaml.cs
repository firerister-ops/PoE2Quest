using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using POE2Radar.Overlay.Native;

namespace POE2Radar.Overlay;

public enum NavigationMode { Compass, Line, Trail }

public sealed record QuestSettings(
    [property: JsonPropertyName("quests")] bool Quests = true,
    [property: JsonPropertyName("route")] bool Route = true,
    [property: JsonPropertyName("tiles")] bool Tiles = true,
    [property: JsonPropertyName("reveal")] bool Reveal = true,
    [property: JsonPropertyName("autoFlask")] bool Flasks = false,
    string Mode = "Health", int LifePct = 65, int ShieldPct = 50, int ManaPct = 30,
    ushort LifeKey = '1', ushort ManaKey = '2', int LifeMs = 2500, int ManaMs = 2000,
    NavigationMode Navigation = NavigationMode.Compass, int NavigationSize = 100,
    string? UpdateTrack = null, bool AutomaticUpdates = true);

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
    void Run(QuestClient client, CancellationToken stop, Action<QuestView> update, Action toggleRoute, Action toggleFlasks);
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
        if (Environment.GetCommandLineArgs() is [_, "--apply", var parent, var track] && int.TryParse(parent, out int owner))
        {
            QuestUpdater.Apply(owner, track);
            return;
        }
        var path = Environment.GetEnvironmentVariable("POE2RADAR_CONFIG_DIR");
        var config = !string.IsNullOrEmpty(path) && Path.IsPathFullyQualified(path)
            ? path : Path.Combine(AppContext.BaseDirectory, "config");
        var app = new Application();
        var window = new QuestWindow(config, new QuestSession(config));
        var ready = Environment.GetEnvironmentVariable("POE2QUEST_READY");
        if (ready == null && window.ApplyPendingStable()) return;
        if (int.TryParse(Environment.GetEnvironmentVariable("POE2QUEST_RESTART_PID"), out var pid) && pid > 0)
            window.RestoreMinimized(pid, long.TryParse(Environment.GetEnvironmentVariable("POE2QUEST_RESTART_TICKS"),out var ticks) ? ticks : null);
        else if (Environment.GetEnvironmentVariable("POE2QUEST_MINIMIZED") == "1")
        {
            window.ShowActivated = false;
            window.WindowState = WindowState.Minimized;
        }
        window.Loaded += (_,_) => window.StartUpdates(ready);
        app.Run(window);
    }

    // A maintenance restart preserves the selected client without taking focus.
    // Resume only the running client passed by the updater. Normal launches wait for Start.
    internal void RestoreMinimized(int pid, long? ticks = null)
    {
        ShowActivated = false;
        WindowState = WindowState.Minimized;
        // A minimized WPF window can still become the foreground fallback when
        // another window closes. Keep it on the taskbar and opt out until restored.
        const uint AppWindow = 0x00040000;
        var handle = new WindowInteropHelper(this).EnsureHandle();
        var original = (uint)OverlayNative.GetWindowLongPtrW(handle, OverlayNative.GWL_EXSTYLE);
        var added = (OverlayNative.WS_EX_NOACTIVATE | AppWindow) & ~original;
        OverlayNative.SetWindowLongPtrW(handle, OverlayNative.GWL_EXSTYLE, (nint)(original | added));
        StateChanged += ResumeActivation;
        void ResumeActivation(object? sender, EventArgs e)
        {
            if (WindowState == WindowState.Minimized) return;
            StateChanged -= ResumeActivation;
            var style = (uint)OverlayNative.GetWindowLongPtrW(handle, OverlayNative.GWL_EXSTYLE);
            OverlayNative.SetWindowLongPtrW(handle, OverlayNative.GWL_EXSTYLE, (nint)(style & ~added));
        }
        RefreshClients(this, EventArgs.Empty);
        Client.SelectedItem = Client.Items.OfType<QuestClient>().FirstOrDefault(c => c.Pid == pid && (ticks == null || c.Started.Ticks == ticks));
        if (Client.SelectedIndex < 0) ShowError($"Клиент PID {pid} закрыт. Выберите другой клиент.");
        else
        {
            // UI Automation's Invoke on the minimized Start button gives the window focus.
            Loaded += ResumeSession;
            void ResumeSession(object sender, RoutedEventArgs args)
            {
                Loaded -= ResumeSession;
                ToggleSession(sender, args);
            }
        }
    }

    private QuestSettings _saved = new();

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

        _session.Settings = _saved = settings;
        BuildLabel.Text = "PoE2Quest " + QuestUpdater.Version;
        UpdateChannel.ItemsSource = new Choice[] { new("Beta","Beta"), new("Stable","Stable") };
        UpdateChannel.SelectedIndex = (settings.UpdateTrack ?? QuestUpdater.Channel) == "Beta" ? 0 : 1;
        AutoUpdate.IsChecked = settings.AutomaticUpdates;
        UpdateChannel.SelectionChanged += UpdatePreferences;
        AutoUpdate.Checked += UpdatePreferences;
        AutoUpdate.Unchecked += UpdatePreferences;
        CheckUpdate.Click += (_,_) => _ = CheckUpdates(true);
        Quests.IsChecked = settings.Quests;
        Route.IsChecked = settings.Route;
        Navigation.ItemsSource = new Choice[] { new(null, "Компас"), new(null, "Линия"), new(null, "След") };
        Navigation.SelectedIndex = Enum.IsDefined(settings.Navigation) ? (int)settings.Navigation : 0;
        NavigationSize.Value = settings.NavigationSize;
        Navigation.SelectionChanged += SaveSettings;
        NavigationSize.ValueChanged += SaveSettings;
        Tiles.IsChecked = settings.Tiles;
        Reveal.IsChecked = settings.Reveal;
        Flasks.IsChecked = settings.Flasks;
        Mode.ItemsSource = new[] { new Choice("Health", "Здоровье"), new Choice("EnergyShield", "Энергощит"), new Choice("Either", "Любое") };
        Mode.SelectedIndex = settings.Mode switch { "EnergyShield" => 1, "Either" => 2, _ => 0 };
        Mode.SelectionChanged += SaveSettings;
        foreach (var field in new[] { LifePct, ShieldPct, ManaPct, LifeKey, ManaKey, LifeMs, ManaMs })
        {
            RestoreField(field);
            field.TextChanged += SaveSettings;
            field.LostKeyboardFocus += (_, _) => RestoreField(field);
        }
        foreach (var toggle in new[] { Quests, Route, Tiles, Reveal, Flasks })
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

    private void RestoreField(System.Windows.Controls.TextBox field)
    {
        field.Text = field.Name switch
        {
            nameof(LifePct) => _saved.LifePct.ToString(),
            nameof(ShieldPct) => _saved.ShieldPct.ToString(),
            nameof(ManaPct) => _saved.ManaPct.ToString(),
            nameof(LifeKey) => ((char)_saved.LifeKey).ToString(),
            nameof(ManaKey) => ((char)_saved.ManaKey).ToString(),
            nameof(LifeMs) => _saved.LifeMs.ToString(),
            _ => _saved.ManaMs.ToString()
        };
    }

    private void SaveSettings(object sender, RoutedEventArgs e)
    {
        static int Number(string text, int old, int max = int.MaxValue) =>
            int.TryParse(text, out int n) && n >= 0 && n <= max ? n : old;
        static ushort KeyCode(string text, ushort old) =>
            text.Length == 1 && char.IsAsciiLetterOrDigit(text[0]) ? char.ToUpperInvariant(text[0]) : old;
        var settings = new QuestSettings(Quests.IsChecked == true, Route.IsChecked == true,
            Tiles.IsChecked == true, Reveal.IsChecked == true, Flasks.IsChecked == true,
            Mode.SelectedIndex switch { 1 => "EnergyShield", 2 => "Either", _ => "Health" },
            Number(LifePct.Text, _saved.LifePct, 100), Number(ShieldPct.Text, _saved.ShieldPct, 100),
            Number(ManaPct.Text, _saved.ManaPct, 100), KeyCode(LifeKey.Text, _saved.LifeKey),
            KeyCode(ManaKey.Text, _saved.ManaKey), Number(LifeMs.Text, _saved.LifeMs), Number(ManaMs.Text, _saved.ManaMs),
            (NavigationMode)Navigation.SelectedIndex, (int)NavigationSize.Value, _saved.UpdateTrack, _saved.AutomaticUpdates);
        if (_saved == settings) return;
        _session.Settings = _saved = settings;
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
            void Toggle(System.Windows.Controls.CheckBox box) => Dispatcher.InvokeAsync(() =>
            {
                if (_running == owner && !owner.IsCancellationRequested)
                    box.IsChecked = box.IsChecked != true;
            });
            await Task.Factory.StartNew(() => _session.Run(client, owner.Token, view =>
                Dispatcher.InvokeAsync(() => { if (_running == owner) UpdateView(view); }), () => Toggle(Route), () => Toggle(Flasks)),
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
        _updates.Cancel();
        _timer.Stop();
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
