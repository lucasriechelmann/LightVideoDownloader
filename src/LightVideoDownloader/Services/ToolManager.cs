using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace LightVideoDownloader.Services;

public interface IToolManager
{
    string? YtDlpPath { get; }
    string? FfmpegDir { get; }
    string? DenoPath { get; }
    bool IsReady { get; }

    /// <summary>False in the Store build: its tools ship inside the package and update with it.</summary>
    bool CanUpdateYtDlp { get; }

    /// <summary>True when the tools ship with the app (Store build) instead of being downloaded.</summary>
    bool IsBundled { get; }

    /// <summary>Downloads whichever of yt-dlp / ffmpeg / deno are missing. Reports human-readable status.</summary>
    Task EnsureToolsAsync(IProgress<string> status, CancellationToken ct);

    /// <summary>Runs <c>yt-dlp -U</c> and returns its output.</summary>
    Task<string> UpdateYtDlpAsync(CancellationToken ct);
}

/// <summary>
/// Locates yt-dlp, ffmpeg and deno in the app's tools folder (or on PATH) and downloads them on first run.
/// In bundled mode (the Microsoft Store build) the tools ship inside the package: nothing is downloaded or
/// self-updated, because Store policy forbids fetching executable code after install.
/// </summary>
public sealed class ToolManager : IToolManager
{
    private const string YtDlpBase = "https://github.com/yt-dlp/yt-dlp/releases/latest/download/";
    private const string FfmpegBase = "https://github.com/BtbN/FFmpeg-Builds/releases/latest/download/";
    private const string DenoBase = "https://github.com/denoland/deno/releases/latest/download/";

    private static readonly bool IsWindows = OperatingSystem.IsWindows();
    private static readonly string Exe = IsWindows ? ".exe" : "";

    private readonly string _toolsDir;
    private readonly HttpClient _http;
    private readonly bool _bundled;

    public ToolManager(string toolsDir, HttpClient http, bool bundled = false)
    {
        _toolsDir = toolsDir;
        _http = http;
        _bundled = bundled;
        Resolve();
    }

    public bool IsBundled => _bundled;
    public bool CanUpdateYtDlp => !_bundled;

    public string? YtDlpPath { get; private set; }
    public string? FfmpegDir { get; private set; }
    public string? DenoPath { get; private set; }
    public bool IsReady => YtDlpPath is not null && FfmpegDir is not null;

    public static string YtDlpAssetName(bool windows, Architecture arch) =>
        windows ? "yt-dlp.exe" : arch == Architecture.Arm64 ? "yt-dlp_linux_aarch64" : "yt-dlp_linux";

    public static string? FfmpegAssetName(bool windows, Architecture arch) => (windows, arch) switch
    {
        (true, Architecture.X64) => "ffmpeg-master-latest-win64-gpl.zip",
        (true, Architecture.Arm64) => "ffmpeg-master-latest-winarm64-gpl.zip",
        (false, Architecture.X64) => "ffmpeg-master-latest-linux64-gpl.tar.xz",
        (false, Architecture.Arm64) => "ffmpeg-master-latest-linuxarm64-gpl.tar.xz",
        _ => null,
    };

    public static string? DenoAssetName(bool windows, Architecture arch) => (windows, arch) switch
    {
        (true, Architecture.X64) => "deno-x86_64-pc-windows-msvc.zip",
        (true, Architecture.Arm64) => "deno-x86_64-pc-windows-msvc.zip", // runs under x64 emulation
        (false, Architecture.X64) => "deno-x86_64-unknown-linux-gnu.zip",
        (false, Architecture.Arm64) => "deno-aarch64-unknown-linux-gnu.zip",
        _ => null,
    };

    private void Resolve()
    {
        // Always use our own yt-dlp: distro/pip copies are often outdated (sites break) and refuse "yt-dlp -U".
        var local = Path.Combine(_toolsDir, "yt-dlp" + Exe);
        YtDlpPath = File.Exists(local) ? local : null;

        // On Linux a distro ffmpeg is usually better integrated; prefer it when present.
        // A bundled build uses only its own copies, so it behaves the same on every PC.
        var localFfmpeg = Path.Combine(_toolsDir, "ffmpeg" + Exe);
        var pathFfmpeg = _bundled ? null : FindOnPath("ffmpeg");
        var ffmpeg = IsWindows
            ? (File.Exists(localFfmpeg) ? localFfmpeg : pathFfmpeg)
            : (pathFfmpeg ?? (File.Exists(localFfmpeg) ? localFfmpeg : null));
        FfmpegDir = ffmpeg is null ? null : Path.GetDirectoryName(ffmpeg);

        var localDeno = Path.Combine(_toolsDir, "deno" + Exe);
        DenoPath = File.Exists(localDeno) ? localDeno : _bundled ? null : FindOnPath("deno");
    }

    public async Task EnsureToolsAsync(IProgress<string> status, CancellationToken ct)
    {
        if (_bundled)
        {
            Resolve();
            status.Report(IsReady ? "Tools ready" : "The download tools are missing from this installation. Reinstall the app.");
            return;
        }

        Directory.CreateDirectory(_toolsDir);
        var arch = RuntimeInformation.OSArchitecture;

        if (YtDlpPath is null)
        {
            var target = Path.Combine(_toolsDir, "yt-dlp" + Exe);
            await DownloadAsync(YtDlpBase + YtDlpAssetName(IsWindows, arch), target, "yt-dlp", status, ct);
            MakeExecutable(target);
        }

        if (FfmpegDir is null)
        {
            var asset = FfmpegAssetName(IsWindows, arch)
                        ?? throw new PlatformNotSupportedException("No ffmpeg build for this CPU. Install ffmpeg and add it to PATH.");
            var archive = Path.Combine(_toolsDir, asset);
            await DownloadAsync(FfmpegBase + asset, archive, "ffmpeg", status, ct);
            status.Report("Extracting ffmpeg…");
            await ExtractBinariesAsync(archive, ["ffmpeg", "ffprobe"], ct);
            File.Delete(archive);
        }

        if (DenoPath is null && DenoAssetName(IsWindows, arch) is { } denoAsset)
        {
            try
            {
                var archive = Path.Combine(_toolsDir, denoAsset);
                await DownloadAsync(DenoBase + denoAsset, archive, "Deno (JavaScript runtime for YouTube)", status, ct);
                status.Report("Extracting Deno…");
                await ExtractBinariesAsync(archive, ["deno"], ct);
                File.Delete(archive);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Deno only improves YouTube format availability; the app still works without it.
                status.Report($"Deno could not be installed ({ex.Message}). YouTube formats may be limited.");
            }
        }

        Resolve();
        status.Report(IsReady ? "Tools ready" : "Some tools are missing");
    }

    public async Task<string> UpdateYtDlpAsync(CancellationToken ct)
    {
        if (_bundled) return "Self-update is not part of this edition: yt-dlp ships with the app and updates through the Microsoft Store.";
        if (YtDlpPath is null) return "yt-dlp is not installed.";
        var psi = new ProcessStartInfo(YtDlpPath)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-U");
        using var p = Process.Start(psi)!;
        var stdout = p.StandardOutput.ReadToEndAsync(ct);
        var stderr = p.StandardError.ReadToEndAsync(ct);
        await p.WaitForExitAsync(ct);
        return ((await stdout) + (await stderr)).Trim();
    }

    private async Task DownloadAsync(string url, string target, string label, IProgress<string> status, CancellationToken ct)
    {
        var tmp = target + ".part";
        using (var resp = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct))
        {
            resp.EnsureSuccessStatusCode();
            var total = resp.Content.Headers.ContentLength;
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = File.Create(tmp);
            var buffer = new byte[81920];
            long read = 0;
            int n, lastPct = -1;
            while ((n = await src.ReadAsync(buffer, ct)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, n), ct);
                read += n;
                var pct = total is > 0 ? (int)(read * 100 / total.Value) : -1;
                if (pct != lastPct)
                {
                    lastPct = pct;
                    status.Report(pct >= 0
                        ? $"Downloading {label}… {pct}%"
                        : $"Downloading {label}… {read / 1_048_576} MB");
                }
            }
        }
        File.Move(tmp, target, overwrite: true);
    }

    /// <summary>Extracts the named executables (wherever they sit inside the archive) flat into the tools folder.</summary>
    private async Task ExtractBinariesAsync(string archive, string[] names, CancellationToken ct)
    {
        var wanted = names.Select(n => n + Exe).ToHashSet(StringComparer.OrdinalIgnoreCase);

        if (archive.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
        {
            using var zip = ZipFile.OpenRead(archive);
            foreach (var entry in zip.Entries.Where(e => wanted.Contains(e.Name)))
            {
                var dest = Path.Combine(_toolsDir, entry.Name);
                entry.ExtractToFile(dest, overwrite: true);
                MakeExecutable(dest);
            }
            return;
        }

        // .tar.xz (Linux): System.Formats.Tar has no xz support, so use the system tar.
        var tmpDir = Path.Combine(_toolsDir, "extract-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tmpDir);
        try
        {
            var psi = new ProcessStartInfo("tar") { UseShellExecute = false, RedirectStandardError = true };
            foreach (var arg in new[] { "-xJf", archive, "-C", tmpDir }) psi.ArgumentList.Add(arg);
            using var p = Process.Start(psi)!;
            var err = await p.StandardError.ReadToEndAsync(ct);
            await p.WaitForExitAsync(ct);
            if (p.ExitCode != 0) throw new InvalidOperationException("tar failed: " + err);

            foreach (var file in Directory.EnumerateFiles(tmpDir, "*", SearchOption.AllDirectories)
                         .Where(f => wanted.Contains(Path.GetFileName(f))))
            {
                var dest = Path.Combine(_toolsDir, Path.GetFileName(file));
                File.Move(file, dest, overwrite: true);
                MakeExecutable(dest);
            }
        }
        finally
        {
            Directory.Delete(tmpDir, recursive: true);
        }
    }

    private static void MakeExecutable(string path)
    {
        if (OperatingSystem.IsWindows()) return;
        File.SetUnixFileMode(path,
            UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute |
            UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
            UnixFileMode.OtherRead | UnixFileMode.OtherExecute);
    }

    private static string? FindOnPath(string name)
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        if (path is null) return null;
        foreach (var dir in path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            try
            {
                var candidate = Path.Combine(dir.Trim('"'), name + Exe);
                if (File.Exists(candidate)) return candidate;
            }
            catch (ArgumentException)
            {
                // malformed PATH entry
            }
        }
        return null;
    }
}
