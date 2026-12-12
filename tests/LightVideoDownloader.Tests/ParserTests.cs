using LightVideoDownloader.Services;

namespace LightVideoDownloader.Tests;

public class ProgressParserTests
{
    [Fact]
    public void ParsesTemplateLine()
    {
        var p = ProgressParser.Parse("LVD| 45.3%|2.10MiB/s|00:12");
        Assert.NotNull(p);
        Assert.Equal(45.3, p!.Percent, 3);
        Assert.Equal("2.10MiB/s", p.Speed);
        Assert.Equal("00:12", p.Eta);
    }

    [Fact]
    public void NonProgressLine_ReturnsNull()
    {
        Assert.Null(ProgressParser.Parse("[Merger] Merging formats into \"a.mp4\""));
        Assert.Null(ProgressParser.Parse("WARNING: something"));
    }

    [Fact]
    public void UnknownValues_AreNull()
    {
        var p = ProgressParser.Parse("LVD|N/A|N/A|N/A");
        Assert.NotNull(p);
        Assert.Equal(0, p!.Percent);
        Assert.Null(p.Speed);
        Assert.Null(p.Eta);
    }
}

public class MetadataParserTests
{
    [Fact]
    public void SingleVideo()
    {
        const string json = """
        {"id":"abc","title":"My Video","duration":61.5,"thumbnail":"https://t/1.jpg","uploader":"Me","webpage_url":"https://www.youtube.com/watch?v=abc"}
        """;
        var info = MetadataParser.Parse(json, "https://youtu.be/abc");
        Assert.False(info.IsPlaylist);
        Assert.Equal("My Video", info.Title);
        Assert.Equal("Me", info.Uploader);
        Assert.Equal(61.5, info.DurationSeconds);
        var e = Assert.Single(info.Entries);
        Assert.Equal("https://youtu.be/abc", e.Url);
        Assert.Equal("https://t/1.jpg", e.ThumbnailUrl);
    }

    [Fact]
    public void Playlist_SkipsPrivateAndBuildsYoutubeUrls()
    {
        const string json = """
        {"_type":"playlist","id":"PL1","title":"List","uploader":"Chan","entries":[
          {"id":"a1","title":"One","url":"https://www.youtube.com/watch?v=a1","duration":10,"thumbnails":[{"url":"https://t/a1-small.jpg"},{"url":"https://t/a1.jpg"}]},
          {"id":"a2","title":"[Private video]","url":null},
          {"id":"a3","title":"Three","ie_key":"Youtube"}
        ]}
        """;
        var info = MetadataParser.Parse(json, "https://www.youtube.com/playlist?list=PL1");
        Assert.True(info.IsPlaylist);
        Assert.Equal("List", info.Title);
        Assert.Equal(2, info.Entries.Count);
        Assert.Equal("https://t/a1.jpg", info.Entries[0].ThumbnailUrl);
        Assert.Equal("https://www.youtube.com/watch?v=a3", info.Entries[1].Url);
    }

    [Fact]
    public void FullyExtractedEntry_UsesWebpageUrlNotMediaUrl()
    {
        const string json = """
        {"_type":"playlist","title":"Post","entries":[
          {"_type":"video","id":"v1","title":"Clip","url":"https://cdn.example/expiring.mp4","webpage_url":"https://x.com/u/status/1"},
          {"_type":"url","id":"v2","title":"Flat","url":"https://www.tiktok.com/@u/video/2"}
        ]}
        """;
        var info = MetadataParser.Parse(json, "https://x.com/u/status/1");
        Assert.Equal("https://x.com/u/status/1", info.Entries[0].Url);
        Assert.Equal("https://www.tiktok.com/@u/video/2", info.Entries[1].Url);
    }

    [Fact]
    public void ChannelTabs_AreReportedAsNestedPlaylists()
    {
        const string json = """
        {"_type":"playlist","title":"Chan","entries":[
          {"_type":"url","ie_key":"YoutubeTab","title":"Chan - Videos","url":"https://www.youtube.com/@chan/videos"},
          {"_type":"url","ie_key":"YoutubeTab","title":"Chan - Shorts","url":"https://www.youtube.com/@chan/shorts"}
        ]}
        """;
        var info = MetadataParser.Parse(json, "https://www.youtube.com/@chan");
        Assert.Empty(info.Entries);
        Assert.Equal(["https://www.youtube.com/@chan/videos", "https://www.youtube.com/@chan/shorts"], info.NestedPlaylists);
    }
}
