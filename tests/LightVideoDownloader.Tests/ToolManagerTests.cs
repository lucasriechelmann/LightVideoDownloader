using System.Runtime.InteropServices;
using LightVideoDownloader.Services;

namespace LightVideoDownloader.Tests;

public class ToolManagerTests
{
    [Theory]
    [InlineData(true, Architecture.X64, "yt-dlp.exe")]
    [InlineData(false, Architecture.X64, "yt-dlp_linux")]
    [InlineData(false, Architecture.Arm64, "yt-dlp_linux_aarch64")]
    public void YtDlpAsset(bool windows, Architecture arch, string expected) =>
        Assert.Equal(expected, ToolManager.YtDlpAssetName(windows, arch));

    [Theory]
    [InlineData(true, Architecture.X64, "ffmpeg-master-latest-win64-gpl.zip")]
    [InlineData(true, Architecture.Arm64, "ffmpeg-master-latest-winarm64-gpl.zip")]
    [InlineData(false, Architecture.X64, "ffmpeg-master-latest-linux64-gpl.tar.xz")]
    [InlineData(false, Architecture.Arm64, "ffmpeg-master-latest-linuxarm64-gpl.tar.xz")]
    public void FfmpegAsset(bool windows, Architecture arch, string expected) =>
        Assert.Equal(expected, ToolManager.FfmpegAssetName(windows, arch));

    [Theory]
    [InlineData(true, Architecture.X64, "deno-x86_64-pc-windows-msvc.zip")]
    [InlineData(false, Architecture.X64, "deno-x86_64-unknown-linux-gnu.zip")]
    [InlineData(false, Architecture.Arm64, "deno-aarch64-unknown-linux-gnu.zip")]
    public void DenoAsset(bool windows, Architecture arch, string expected) =>
        Assert.Equal(expected, ToolManager.DenoAssetName(windows, arch));

    /// <summary>Fails any request: the bundled (Store) mode must never download.</summary>
    private sealed class NoNetworkHandler : HttpMessageHandler
    {
        public int Calls;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Calls++;
            throw new InvalidOperationException("network used: " + request.RequestUri);
        }
    }

    private static string TempDir()
    {
        var d = Path.Combine(Path.GetTempPath(), "lvd-tools-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(d);
        return d;
    }

    [Fact]
    public async Task Bundled_UsesPackageCopies_AndNeverDownloads()
    {
        var dir = TempDir();
        var exe = OperatingSystem.IsWindows() ? ".exe" : "";
        foreach (var n in new[] { "yt-dlp", "ffmpeg", "ffprobe", "deno" })
            File.WriteAllText(Path.Combine(dir, n + exe), "");
        var handler = new NoNetworkHandler();
        var tm = new ToolManager(dir, new HttpClient(handler), bundled: true);

        await tm.EnsureToolsAsync(new Progress<string>(), CancellationToken.None);

        Assert.True(tm.IsReady);
        Assert.Equal(Path.Combine(dir, "yt-dlp" + exe), tm.YtDlpPath);
        Assert.Equal(dir, tm.FfmpegDir);
        Assert.Equal(Path.Combine(dir, "deno" + exe), tm.DenoPath);
        Assert.False(tm.CanUpdateYtDlp);
        Assert.Equal(0, handler.Calls);
        Directory.Delete(dir, true);
    }

    [Fact]
    public async Task Bundled_MissingTools_ReportsNotReady_WithoutDownloading()
    {
        var dir = TempDir();
        var handler = new NoNetworkHandler();
        var tm = new ToolManager(dir, new HttpClient(handler), bundled: true);

        await tm.EnsureToolsAsync(new Progress<string>(), CancellationToken.None);

        Assert.False(tm.IsReady);
        Assert.Equal(0, handler.Calls);
        Assert.Contains("not part of", await tm.UpdateYtDlpAsync(CancellationToken.None));
        Directory.Delete(dir, true);
    }

    [Fact]
    public void Downloaded_CanUpdate()
    {
        var dir = TempDir();
        Assert.True(new ToolManager(dir, new HttpClient()).CanUpdateYtDlp);
        Directory.Delete(dir, true);
    }

    [Fact]
    public void FfmpegAsset_UnsupportedArch_IsNull() =>
        Assert.Null(ToolManager.FfmpegAssetName(false, Architecture.Wasm));
}
