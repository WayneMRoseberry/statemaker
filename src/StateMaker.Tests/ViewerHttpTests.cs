using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using StateMaker.Viewer;

namespace StateMaker.Tests;

/// <summary>
/// Runs the viewer's web app on an in-memory test server and checks what it sends to the
/// browser. These tests catch problems that unit tests of ViewerSession cannot, such as a
/// browser reusing an old copy of the page after the viewer is updated.
/// </summary>
public sealed class ViewerHttpTests : IAsyncLifetime
{
    private static readonly string WebRoot = Path.Combine(AppContext.BaseDirectory, "wwwroot");

    private WebApplication? _app;
    private HttpClient? _client;

    private HttpClient Client => _client ?? throw new InvalidOperationException("Not started.");

    public async Task InitializeAsync()
    {
        var session = new ViewerSession();
        session.LoadModelFromFile(Path.Combine(AppContext.BaseDirectory, "sampledata",
            "machine_cart_3options_select_buy.json"));

        _app = Program.CreateApp(session, "http://localhost", b => b.WebHost.UseTestServer());
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null)
            await _app.DisposeAsync();
    }

    /// <summary>Every file under wwwroot, as the URL path the browser requests.</summary>
    public static IEnumerable<object[]> WebRootFiles() =>
        Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, "wwwroot"), "*", SearchOption.AllDirectories)
            .Where(f => !f.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
            .Select(f => "/" + Path.GetRelativePath(Path.Combine(AppContext.BaseDirectory, "wwwroot"), f).Replace('\\', '/'))
            .OrderBy(p => p, StringComparer.Ordinal)
            .Select(p => new object[] { p });

    [Fact]
    public void WebRoot_IsCopiedToOutput()
    {
        // If the page files are missing, the theory below would have no cases and pass silently.
        Assert.True(File.Exists(Path.Combine(WebRoot, "index.html")), $"index.html not found under {WebRoot}");
        Assert.True(File.Exists(Path.Combine(WebRoot, "js", "viewer.js")));
    }

    [Theory]
    [MemberData(nameof(WebRootFiles))]
    public async Task StaticFile_IsServedWithNoCache(string path)
    {
        using var response = await Client.GetAsync(new Uri(path, UriKind.Relative));

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoCache == true,
            $"{path} must be sent with 'Cache-Control: no-cache' so browsers never run an old copy. Got: '{response.Headers.CacheControl}'.");
    }

    [Fact]
    public async Task RootPage_IsServedWithNoCache_AndIsTheViewerPage()
    {
        using var response = await Client.GetAsync(new Uri("/", UriKind.Relative));

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoCache == true,
            $"'/' must be sent with 'Cache-Control: no-cache'. Got: '{response.Headers.CacheControl}'.");
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("js/viewer.js", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task UnchangedStaticFile_RevalidatesWith304()
    {
        // no-cache must not mean "download everything every time": an unchanged file comes back as 304.
        using var first = await Client.GetAsync(new Uri("/js/viewer.js", UriKind.Relative));
        var etag = first.Headers.ETag;
        Assert.NotNull(etag);

        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/js/viewer.js", UriKind.Relative));
        request.Headers.IfNoneMatch.Add(etag);
        using var second = await Client.SendAsync(request);

        Assert.Equal(System.Net.HttpStatusCode.NotModified, second.StatusCode);
    }

    [Fact]
    public async Task ApiGraph_IsServedWithNoStore()
    {
        using var response = await Client.GetAsync(new Uri("/api/graph", UriKind.Relative));

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore == true,
            $"/api/graph must be sent with 'Cache-Control: no-store'. Got: '{response.Headers.CacheControl}'.");
        var json = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"modelFileName\":\"machine_cart_3options_select_buy.json\"", json, StringComparison.Ordinal);
    }
}
