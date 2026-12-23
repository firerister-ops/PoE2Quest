using System.Text.Json;
using System.Windows;
using System.Windows.Threading;

namespace POE2Radar.Overlay;

public partial class QuestWindow
{
    private readonly DispatcherTimer _timer = new();
    private CancellationTokenSource _updates = new();
    private bool _busy, _started;
    private string Track => UpdateChannel.SelectedIndex == 0 ? "Beta" : "Stable";

    private void UpdatePreferences(object sender, RoutedEventArgs e)
    {
        _saved = _saved with { UpdateTrack = Track, AutomaticUpdates = AutoUpdate.IsChecked == true };
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
            File.WriteAllText(_file, JsonSerializer.Serialize(_saved));
        }
        catch (Exception ex) { ShowError(ex.Message); return; }
        _updates.Cancel();
        _updates = new();
        UpdateStatus.Text = "";
        if (_started) Schedule();
    }

    private bool ApplyPendingStable()
    {
        if (Track != "Stable" || !_saved.AutomaticUpdates) return false;
        try { return QuestUpdater.Begin(Track, null, false); }
        catch (Exception e) { UpdateStatus.Text = e.Message; return false; }
    }

    private void StartUpdates(string? ready)
    {
        if (ready != null && EventWaitHandle.TryOpenExisting(ready, out var signal))
        {
            using (signal) signal.Set();
        }
        _started = true;
        _ = QuestUpdater.CleanupWorker();
        _timer.Tick += (_,_) => _ = CheckUpdates(false);
        try { if (QuestUpdater.LastError() is { } error) UpdateStatus.Text = error; }
        catch (IOException ex) { UpdateStatus.Text = ex.Message; }
        Schedule();
    }

    private void Schedule()
    {
        _timer.Stop();
        if (!_saved.AutomaticUpdates) return;
        _timer.Interval = TimeSpan.FromMinutes(Track == "Beta" ? 1 : 15);
        _timer.Start();
        _ = CheckUpdates(false);
    }

    private async Task CheckUpdates(bool manual)
    {
        if (_busy || _closing || _updates.IsCancellationRequested) return;
        var token = _updates.Token;
        var channel = Track;
        _busy = true;
        CheckUpdate.IsEnabled = false;
        if (manual) UpdateStatus.Text = "Проверка…";
        try
        {
            var next = await Task.Run(() => QuestUpdater.Check(channel,
                text => Dispatcher.InvokeAsync(() => { if (!token.IsCancellationRequested) UpdateStatus.Text = text; }), token), token);
            if (token.IsCancellationRequested) return;
            if (next == null) { UpdateStatus.Text = "Актуальная"; return; }
            UpdateStatus.Text = "Доступна " + next.Version;
            if (!_saved.AutomaticUpdates) return;
            if (channel == "Stable")
            {
                UpdateStatus.Text = next.Version + " · при следующем запуске";
                return;
            }
            var client = (_session as QuestSession)?.Attached;
            if (_running != null && (client == null || _running.IsCancellationRequested)) return;
            if (QuestUpdater.Begin(channel, client, WindowState == WindowState.Minimized)) Close();
        }
        catch (Exception e) { if (!token.IsCancellationRequested) UpdateStatus.Text = e.Message; }
        finally
        {
            CheckUpdate.IsEnabled = true;
            _busy = false;
            if (token.IsCancellationRequested && !_updates.IsCancellationRequested && _saved.AutomaticUpdates)
                _ = CheckUpdates(false);
        }
    }
}
