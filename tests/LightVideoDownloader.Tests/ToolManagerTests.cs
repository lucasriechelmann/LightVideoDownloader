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

    [Fact]
    public void FfmpegAsset_UnsupportedArch_IsNull() =>
        Assert.Null(ToolManager.FfmpegAssetName(false, Architecture.Wasm));
}
