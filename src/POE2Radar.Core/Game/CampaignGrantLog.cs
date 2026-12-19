using System.Globalization;
using System.Text;

namespace POE2Radar.Core.Game;

// Only appended lines for the selected game PID are considered. No log text
// is written to the profile, telemetry or diagnostics.
public sealed class CampaignGrantLog(string path, int pid)
{
    private readonly string _prefix = $"[INFO Client {pid}] ";
    private long _position = -1;
    private DateTime? _first;
    private long _nextPoll;

    public void Reset(CampaignGuide guide)
    {
        guide.ResetRewardEvidence();
        _position = -1;
        _first = null;
        _nextPoll = 0;
    }

    public void Poll(CampaignGuide guide, long now)
    {
        if (!guide.TracksGrants) return;
        if (now < _nextPoll) return;
        _nextPoll = now + 500;
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            if (_position < 0 || _position > file.Length)
            {
                _position = file.Length;
                _first = null;
                return;
            }
            if (_position == file.Length) return;
            file.Position = _position;
            // Keep an incomplete last line for the next poll.
            var line = new StringBuilder();
            int b;
            while ((b = file.ReadByte()) != -1)
            {
                if (b == '\n')
                {
                    _position = file.Position;
                    if (line.Length < 256) Observe(guide, line.ToString());
                    line.Clear();
                }
                else if (b != '\r' && line.Length < 256) line.Append((char)b);
            }
        }
        catch (FileNotFoundException) { Reset(guide); _nextPoll = now + 500; }
        catch (DirectoryNotFoundException) { Reset(guide); _nextPoll = now + 500; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            guide.ProgressError?.Invoke("client-log", ex);
        }
    }

    private void Observe(CampaignGuide guide, string line)
    {
        int start = line.IndexOf('[');
        if (start < 20 || !line.AsSpan(start).StartsWith(_prefix, StringComparison.Ordinal) ||
            !DateTime.TryParseExact(line.AsSpan(0, 19), "yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var at)) return;
        var message = line[(start + _prefix.Length)..];
        if (message == ": You have received 2 Passive Skill Points.")
            _first = at;
        else if (message == ": You have received 2 Weapon Set Passive Skill Points.")
        {
            if (_first == at) guide.ObservePointGrant(at);
            _first = null;
        }
        else guide.ObserveDialogue(message, at);
    }
}
