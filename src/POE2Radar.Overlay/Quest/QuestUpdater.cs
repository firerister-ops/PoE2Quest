using System.Diagnostics;
using System.IO.Compression;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace POE2Radar.Overlay;

internal sealed record ReleaseInfo(string Channel, string Version, string ZipHash, string ExeHash, string Signature)
{
    internal string Payload => string.Join("\n", "PoE2Quest-win-x64", Channel, Version, ZipHash, ExeHash);
    internal string Url => $"https://github.com/firerister-ops/PoE2Quest/releases/download/v{Version}/PoE2Quest-v{Version}-win-x64.zip";
    internal void Verify(string channel)
    {
        using var key = CngKey.Import(Convert.FromBase64String("RUNTMSAAAACjOp9PASBYnyzkBAl/BBCZqHqpTSEeMNXA0eG+N18rwCL6nJbhF6jPCZ3JYuWkTlriKmS5tRc2XOnt3nFPYJN9"), CngKeyBlobFormat.EccPublicBlob);
        using var signer = new ECDsaCng(key);
        if (Channel != channel || !Regex.IsMatch(Version, channel == "Beta"
                ? @"^\d+\.\d+\.\d+-beta\.\d+\z" : @"^\d+\.\d+\.\d+\z") ||
            !signer.VerifyData(Encoding.UTF8.GetBytes(Payload), Convert.FromBase64String(Signature), HashAlgorithmName.SHA256))
            throw new InvalidDataException("Неверная подпись выпуска");
    }

    internal static void VerifyFile(string path, string expected)
    {
        using var file = File.OpenRead(path);
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(file)), expected, StringComparison.Ordinal))
            throw new InvalidDataException("Не совпадает SHA-256 обновления");
    }
}

internal static class QuestUpdater
{
    internal static string Version => typeof(QuestUpdater).Assembly
        .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
    internal static string Channel => Version.Contains("-beta.") ? "Beta" : "Stable";
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(8) };
    static QuestUpdater() => Http.DefaultRequestHeaders.UserAgent.ParseAdd("PoE2Quest/" + Version);
    internal static async Task CleanupWorker()
    {
        await Task.Delay(2000).ConfigureAwait(false);
        try { File.Delete(Path.Combine(Root, "apply.exe")); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
    static string Root => Path.Combine(AppContext.BaseDirectory, ".quest-update");
    static string Pending => Path.Combine(Root, "pending.json");
    static string Next => Path.Combine(Root, "next.exe");
    static string Failed => Path.Combine(Root, "failed.txt");
    internal static bool IsUpgrade(string current, string next)
    {
        var a = current.Split('-');
        var b = next.Split('-');
        if (a.Length != b.Length) return true; // explicit channel change
        int diff = System.Version.Parse(b[0]).CompareTo(System.Version.Parse(a[0]));
        if (diff != 0) return diff > 0;
        if (b.Length == 1) return false;
        int n = int.Parse(b[1].Split('.')[1]), old = int.Parse(a[1].Split('.')[1]);
        return n > old || (n == old && a[1].Contains(".dev."));
    }

    internal static async Task<ReleaseInfo?> Check(string channel, Action<string> status, CancellationToken token)
    {
        var branch = channel == "Beta" ? "beta" : "main";
        var url = $"https://raw.githubusercontent.com/firerister-ops/PoE2Quest/{branch}/update.json";
        var json = await Http.GetStringAsync(url, token).ConfigureAwait(false);
        var release = JsonSerializer.Deserialize<ReleaseInfo>(json) ?? throw new InvalidDataException();
        release.Verify(channel);
        if (!IsUpgrade(Version, release.Version)) return null;
        if (File.Exists(Failed) && File.ReadAllText(Failed) == release.ExeHash)
            throw new InvalidOperationException("Восстановлена предыдущая версия после ошибки запуска " + release.Version);
        if (File.Exists(Pending) && File.ReadAllText(Pending) == json && File.Exists(Next)) return release;
        Directory.CreateDirectory(Root);
        var archive = Path.Combine(Root, "download.zip");
        var temp = Next + ".part";
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromMinutes(15));
            using var response = await Http.GetAsync(release.Url, HttpCompletionOption.ResponseHeadersRead, timeout.Token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            var length = response.Content.Headers.ContentLength;
            using (var output = File.Create(archive))
            using (var input = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false))
            {
                var buffer = new byte[131072];
                int n, last = -1;
                while ((n = await input.ReadAsync(buffer, timeout.Token).ConfigureAwait(false)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0,n), timeout.Token).ConfigureAwait(false);
                    var pct = length > 0 ? (int)(100 * output.Position / length.Value) : 0;
                    if (pct != last) status($"Загрузка {release.Version} · {pct}%");
                    last = pct;
                }
            }
            ReleaseInfo.VerifyFile(archive, release.ZipHash);
            using (var zip = ZipFile.OpenRead(archive))
                (zip.GetEntry("PoE2Quest.exe") ?? throw new InvalidDataException()).ExtractToFile(temp, true);
            ReleaseInfo.VerifyFile(temp, release.ExeHash);
            token.ThrowIfCancellationRequested();
            File.Move(temp, Next, true);
            File.WriteAllText(Pending+".tmp",json);
            File.Move(Pending+".tmp", Pending, true);
            return release;
        }
        finally { File.Delete(temp); File.Delete(archive); }
    }

    // The replacement runs from a separate copy of the signed installation.
    internal static bool Begin(string channel, QuestClient? client, bool minimized)
    {
        if (!File.Exists(Pending) || !File.Exists(Next)) return false;
        var info = JsonSerializer.Deserialize<ReleaseInfo>(File.ReadAllText(Pending))!;
        if (info.Channel != channel || !IsUpgrade(Version, info.Version)) return false;
        info.Verify(channel);
        if (File.Exists(Failed) && File.ReadAllText(Failed) == info.ExeHash) return false;
        string worker = Path.Combine(Root, "apply.exe");
        File.Copy(Environment.ProcessPath!, worker, true);
        var start = new ProcessStartInfo(worker) { UseShellExecute=false, CreateNoWindow=true, WorkingDirectory=Root };
        start.ArgumentList.Add("--apply");
        start.ArgumentList.Add(Environment.ProcessId.ToString());
        start.ArgumentList.Add(channel);
        start.Environment["POE2QUEST_RESTART_PID"] = client?.Pid.ToString();
        start.Environment["POE2QUEST_RESTART_TICKS"] = client?.Started.Ticks.ToString();
        start.Environment["POE2QUEST_MINIMIZED"] = minimized ? "1" : "0";
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Не удалось запустить обновление");
        return true;
    }

    internal static void Apply(int parent, string channel)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        if (dir.Name != ".quest-update" || dir.Parent == null) return;
        var exe = Path.Combine(dir.Parent.FullName, "PoE2Quest.exe");
        var backup = Path.Combine(dir.FullName, "previous.exe");
        var pending = Path.Combine(dir.FullName, "pending.json");
        var next = Path.Combine(dir.FullName, "next.exe");
        var failed = Path.Combine(dir.FullName, "failed.txt");
        var result = Path.Combine(dir.FullName, "result.txt");
        Process Start(string? ready)
        {
            var psi = new ProcessStartInfo(exe) { UseShellExecute=false, WorkingDirectory=dir.Parent.FullName };
            psi.Environment["POE2QUEST_READY"] = ready;
            return Process.Start(psi) ?? throw new IOException("Ошибка запуска");
        }
        try
        {
            using var old = Process.GetProcessById(parent);
            if (!old.WaitForExit(60000)) return;
        }
        catch (ArgumentException) { } // Already closed
        bool replaced = false;
        ReleaseInfo? info = null;
        try
        {
            info = JsonSerializer.Deserialize<ReleaseInfo>(File.ReadAllText(pending))!;
            info.Verify(channel);
            ReleaseInfo.VerifyFile(next, info.ExeHash);
            string readyName = "PoE2Quest-" + Guid.NewGuid().ToString("N");
            using var signal = new EventWaitHandle(false, EventResetMode.ManualReset, readyName);
            File.Replace(next, exe, backup);
            replaced = true;
            File.Delete(pending);
            using var child = Start(readyName);
            for (int i=0; i<180 && !child.HasExited; i++)
                if (signal.WaitOne(250)) return;
            if (!child.HasExited) { child.Kill(); child.WaitForExit(); }
            throw new IOException("Нет подтверждения запуска");
        }
        catch (Exception ex)
        {
            if (replaced) File.Replace(backup, exe, null);
            try
            {
                File.Delete(pending);
                if (info != null) File.WriteAllText(failed, info.ExeHash);
                File.WriteAllText(result, ex.Message);
            }
            finally { using var restored = Start(null); }
        }
    }

    internal static string? LastError()
    {
        var file = Path.Combine(Root, "result.txt");
        if (!File.Exists(file)) return null;
        var message = File.ReadAllText(file);
        File.Delete(file);
        return message;
    }
}
