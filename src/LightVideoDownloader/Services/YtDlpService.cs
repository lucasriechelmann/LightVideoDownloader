using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LightVideoDownloader.Models;

namespace LightVideoDownloader.Services;

public interface IYtDlpService
{
    Task<MediaInfo> AnalyzeAsync(string url, CancellationToken ct);

    Task DownloadAsync(string url, DownloadOptions options, IProgress<DownloadProgress> progress,
        IProgress<string> status, CancellationToken ct);
}

/// <summary>Runs yt-dlp as a child process.</summary>
public sealed class YtDlpService(IToolManager tools, ISettingsService settings) : IYtDlpService
{
    public async Task<MediaInfo> AnalyzeAsync(string url, CancellationToken ct)
    {
        var args = YtDlpArguments.ForAnalyze(url, settings.Current.CookiesBrowser, tools.DenoPath);
        var stdout = new StringBuilder();
        var stderr = new List<string>();
        var exit = await RunAsync(args, line => stdout.AppendLine(line), stderr.Add, ct);
        if (exit != 0 || stdout.Length == 0)
            throw new InvalidOperationException(ErrorFrom(stderr, "Could not read this link."));
        return MetadataParser.Parse(stdout.ToString(), url);
    }

    public async Task DownloadAsync(string url, DownloadOptions options, IProgress<DownloadProgress> progress,
        IProgress<string> status, CancellationToken ct)
    {
        SettingsService.EnsureFolder(options.OutputFolder);
        var args = YtDlpArguments.ForDownload(url, options, tools.FfmpegDir, tools.DenoPath);
        var stderr = new List<string>();

        void OnOut(string line)
        {
            if (ProgressParser.Parse(line) is { } p) progress.Report(p);
            else if (line.StartsWith("[Merger]", StringComparison.Ordinal)) status.Report("Merging…");
            else if (line.StartsWith("[ExtractAudio]", StringComparison.Ordinal)) status.Report("Converting audio…");
        }

        var exit = await RunAsync(args, OnOut, stderr.Add, ct);
        if (exit != 0)
            throw new InvalidOperationException(ErrorFrom(stderr, $"yt-dlp exited with code {exit}."));
    }

    private async Task<int> RunAsync(IReadOnlyList<string> args, Action<string> onOut, Action<string> onErr,
        CancellationToken ct)
    {
        var exe = tools.YtDlpPath ?? throw new InvalidOperationException("yt-dlp is not installed yet.");
        var psi = new ProcessStartInfo(exe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
        };
        psi.Environment["PYTHONUTF8"] = "1";
        psi.Environment["PYTHONIOENCODING"] = "utf-8";
        foreach (var a in args) psi.ArgumentList.Add(a);

        using var p = new Process { StartInfo = psi, EnableRaisingEvents = true };
        var outDone = new TaskCompletionSource();
        var errDone = new TaskCompletionSource();
        p.OutputDataReceived += (_, e) => { if (e.Data is null) outDone.TrySetResult(); else onOut(e.Data); };
        p.ErrorDataReceived += (_, e) => { if (e.Data is null) errDone.TrySetResult(); else onErr(e.Data); };

        p.Start();
        p.BeginOutputReadLine();
        p.BeginErrorReadLine();

        await using var reg = ct.Register(() =>
        {
            try { if (!p.HasExited) p.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { /* already exited */ }
        });

        await p.WaitForExitAsync(CancellationToken.None);
        await Task.WhenAll(outDone.Task, errDone.Task);
        ct.ThrowIfCancellationRequested();
        return p.ExitCode;
    }

    private static string ErrorFrom(List<string> stderr, string fallback)
    {
        for (var i = stderr.Count - 1; i >= 0; i--)
            if (stderr[i].StartsWith("ERROR:", StringComparison.Ordinal))
                return stderr[i]["ERROR:".Length..].Trim();
        return fallback;
    }
}
