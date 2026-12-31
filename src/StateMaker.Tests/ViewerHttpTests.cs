using System.Net.Http.Json;
using System.Text.Json;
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

    private Task<HttpResponseMessage> PostModel(string? fileName, string? content) =>
        Client.PostAsJsonAsync(new Uri("/api/model", UriKind.Relative), new { fileName, content });

    private async Task<string?> CurrentModelFileName()
    {
        var graph = await Client.GetFromJsonAsync<JsonElement>(new Uri("/api/graph", UriKind.Relative));
        return graph.GetProperty("modelFileName").GetString();
    }

    private async Task<(System.Net.HttpStatusCode Status, JsonElement Body)> Post(string path, object body)
    {
        using var response = await Client.PostAsJsonAsync(new Uri(path, UriKind.Relative), body);
        return (response.StatusCode, await response.Content.ReadFromJsonAsync<JsonElement>());
    }

    [Fact]
    public async Task FilterEndpoints_LoadChangeModeAndClear()
    {
        var filter = new { fileName = "f.json", content = """{ "filters": [ { "condition": "_stateId == 'S1'" } ] }""" };

        var (status, graph) = await Post("/api/filter", filter);
        Assert.Equal(System.Net.HttpStatusCode.OK, status);
        Assert.Equal("f.json", graph.GetProperty("filterFileName").GetString());
        Assert.Equal("Emphasize", graph.GetProperty("mode").GetString());
        Assert.Equal(1, graph.GetProperty("matchedCount").GetInt32());

        (status, graph) = await Post("/api/mode", new { mode = "ShowAll" });
        Assert.Equal(System.Net.HttpStatusCode.OK, status);
        Assert.Equal("ShowAll", graph.GetProperty("mode").GetString());
        Assert.Equal("f.json", graph.GetProperty("filterFileName").GetString());

        (status, graph) = await Post("/api/filter/clear", new { });
        Assert.Equal(System.Net.HttpStatusCode.OK, status);
        Assert.Equal(JsonValueKind.Null, graph.GetProperty("filterFileName").ValueKind);
    }

    [Fact]
    public async Task BuildFileEndpoint_ValidFile_ReturnsRules()
    {
        var (status, graph) = await Post("/api/build-file", new
        {
            fileName = "build.json",
            content = """
                { "initialState": { "x": 0 }, "config": { "maxStates": 7 },
                  "rules": [ { "name": "Go", "condition": "x < 3", "transformations": { "x": "x + 1" } } ] }
                """,
        });

        Assert.Equal(System.Net.HttpStatusCode.OK, status);
        Assert.Equal("Rules", graph.GetProperty("view").GetString());
        var buildFile = graph.GetProperty("buildFile");
        Assert.Equal("build.json", buildFile.GetProperty("fileName").GetString());
        Assert.Equal(7, buildFile.GetProperty("maxStates").GetProperty("value").GetInt32());
        Assert.True(buildFile.GetProperty("maxDepth").GetProperty("isDefault").GetBoolean());
        Assert.Equal(0, buildFile.GetProperty("initialState").GetProperty("x").GetInt32());
        Assert.Equal("BreadthFirstSearch", buildFile.GetProperty("explorationStrategy").GetProperty("value").GetString());
        var rule = buildFile.GetProperty("rules")[0];
        Assert.Equal("x < 3", rule.GetProperty("condition").GetString());
        Assert.Equal("x + 1", rule.GetProperty("transformations")[0].GetProperty("expression").GetString());
    }

    [Fact]
    public async Task BuildFileEndpoint_BadFile_Returns400AndKeepsModel()
    {
        var (status, result) = await Post("/api/build-file", new { fileName = "build.json", content = "{}" });

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, status);
        Assert.Contains("Could not load 'build.json'", result.GetProperty("error").GetString(), StringComparison.Ordinal);
        Assert.Equal("machine_cart_3options_select_buy.json", await CurrentModelFileName());
    }

    [Fact]
    public async Task BuildFileEndpoint_UndefinedVariable_Returns400WithMessageAndKeepsModel()
    {
        var (status, result) = await Post("/api/build-file", new
        {
            fileName = "my-build.json",
            content = """{ "initialState": {}, "rules": [ { "name": "Go", "condition": "true", "transformations": { "x": "done" } } ] }""",
        });

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, status);
        Assert.Equal("Could not load 'my-build.json': Rule 'Go' uses the undefined variable 'done' in 'done'."
            + " If you meant text, write it in single quotes: 'done'.", result.GetProperty("error").GetString());
        Assert.Equal("machine_cart_3options_select_buy.json", await CurrentModelFileName());
    }

    [Fact]
    public async Task BuildEndpoint_BuildsLoadedFile()
    {
        await Post("/api/build-file", new
        {
            fileName = "build.json",
            content = """{ "initialState": { "x": 0 }, "rules": [ { "name": "Go", "condition": "true", "transformations": { "x": "x + 1" } } ], "config": { "maxStates": 3 } }""",
        });

        var (status, graph) = await Post("/api/build", new { });

        Assert.Equal(System.Net.HttpStatusCode.OK, status);
        Assert.Equal("Machine", graph.GetProperty("view").GetString());
        Assert.Equal("build-machine.json", graph.GetProperty("modelFileName").GetString());
        Assert.Equal(3, graph.GetProperty("states").GetArrayLength());
        Assert.Contains("limit of 3 states", graph.GetProperty("buildNotice").GetString(), StringComparison.Ordinal);
        Assert.Equal("build.json", graph.GetProperty("buildFile").GetProperty("fileName").GetString());
    }

    [Fact]
    public async Task BuildEndpoint_NoBuildFile_Returns400AndKeepsModel()
    {
        var (status, result) = await Post("/api/build", new { });

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, status);
        Assert.Contains("Load a build file", result.GetProperty("error").GetString(), StringComparison.Ordinal);
        Assert.Equal("machine_cart_3options_select_buy.json", await CurrentModelFileName());
    }

    [Fact]
    public async Task BuildEndpoint_FailedBuild_Returns400WithReason()
    {
        await Post("/api/build-file", new
        {
            fileName = "build.json",
            content = """{ "initialState": {}, "rules": [ { "name": "Go", "condition": "1 +" } ] }""",
        });

        var (status, result) = await Post("/api/build", new { });

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, status);
        Assert.Contains("Could not build 'build.json': Error in expression '1 +'",
            result.GetProperty("error").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ViewEndpoint_SwitchesView()
    {
        await Post("/api/build-file", new { fileName = "build.json", content = """{ "initialState": {}, "rules": [] }""" });
        await Post("/api/build", new { });

        var (status, graph) = await Post("/api/view", new { view = "Rules" });
        Assert.Equal(System.Net.HttpStatusCode.OK, status);
        Assert.Equal("Rules", graph.GetProperty("view").GetString());

        (status, graph) = await Post("/api/view", new { view = "Machine" });
        Assert.Equal(System.Net.HttpStatusCode.OK, status);
        Assert.Equal("Machine", graph.GetProperty("view").GetString());
        Assert.Equal("build-machine.json", graph.GetProperty("modelFileName").GetString());
    }

    [Fact]
    public async Task ViewEndpoint_BadRequests_Return400WithError()
    {
        var cases = new (object Body, string Expected)[]
        {
            (new { view = "Sideways" }, "Unknown view 'Sideways'"),
            (new { }, "Unknown view"),
            (new { view = "Rules" }, "Load a build file"),
        };

        foreach (var (body, expected) in cases)
        {
            var (status, result) = await Post("/api/view", body);
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, status);
            Assert.Contains(expected, result.GetProperty("error").GetString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task ExportMermaid_IsAFileDownloadNamedAfterTheModel()
    {
        using var response = await Client.GetAsync(new Uri("/api/export/mermaid", UriKind.Relative));

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var disposition = response.Content.Headers.ContentDisposition;
        Assert.Equal("attachment", disposition?.DispositionType);
        Assert.Equal("machine_cart_3options_select_buy.mmd", disposition?.FileName);
        Assert.StartsWith("flowchart TD", await response.Content.ReadAsStringAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task ExportMermaid_NothingVisible_Returns400WithError()
    {
        await Post("/api/filter", new { fileName = "f.json", content = """{ "filters": [ { "condition": "step >= 0" } ] }""" });
        await Post("/api/mode", new { mode = "Hide" });

        using var response = await Client.GetAsync(new Uri("/api/export/mermaid", UriKind.Relative));

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains("nothing to save", body.GetProperty("error").GetString(), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("full", "machine_cart_3options_select_buy.json", 9)]
    [InlineData("visible", "machine_cart_3options_select_buy-filtered.json", 8)]
    public async Task ExportJson_IsAFileDownloadNamedAfterTheModel(string scope, string fileName, int states)
    {
        await Post("/api/filter", new { fileName = "f.json", content = """{ "filters": [ { "condition": "_stateId == 'S1'" } ] }""" });
        await Post("/api/mode", new { mode = "Hide" });

        using var response = await Client.GetAsync(new Uri($"/api/export/json?scope={scope}", UriKind.Relative));

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var disposition = response.Content.Headers.ContentDisposition;
        Assert.Equal("attachment", disposition?.DispositionType);
        // The page reads the suggested name from this form of it.
        Assert.Equal(fileName, disposition?.FileNameStar);
        var machine = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(states, machine.GetProperty("states").EnumerateObject().Count());
    }

    [Fact]
    public async Task ExportJson_BadRequests_Return400WithError()
    {
        // With only a build file loaded there is no machine to save.
        await Post("/api/build-file", new { fileName = "build.json", content = """{ "initialState": {}, "rules": [] }""" });

        foreach (var (query, expected) in new[]
        {
            ("?scope=full", "nothing to save"),
            ("?scope=visible", "nothing to save"),
            ("?scope=some", "Unknown scope 'some'"),
            ("", "Unknown scope"),
        })
        {
            using var response = await Client.GetAsync(new Uri("/api/export/json" + query, UriKind.Relative));
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Contains(expected, body.GetProperty("error").GetString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task FilterEndpoints_BadRequests_Return400WithError()
    {
        var cases = new (string Path, object Body, string Expected)[]
        {
            ("/api/filter", new { fileName = "f.json", content = "{}" }, "Could not load 'f.json'"),
            ("/api/filter", new { fileName = "f.json" }, "must include a file name"),
            ("/api/mode", new { mode = "Emphasize" }, "Load a filter"),
            ("/api/mode", new { mode = "Sideways" }, "Unknown display mode 'Sideways'"),
            ("/api/mode", new { }, "Unknown display mode"),
        };

        foreach (var (path, body, expected) in cases)
        {
            var (status, result) = await Post(path, body);
            Assert.Equal(System.Net.HttpStatusCode.BadRequest, status);
            Assert.Contains(expected, result.GetProperty("error").GetString(), StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task PostModel_ValidModel_ReturnsNewGraph()
    {
        using var response = await PostModel("new.json", """{ "startingStateId": "A", "states": { "A": { "x": 1 } } }""");

        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        var graph = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("new.json", graph.GetProperty("modelFileName").GetString());
        Assert.Equal("A", graph.GetProperty("states")[0].GetProperty("id").GetString());
        Assert.Equal("new.json", await CurrentModelFileName());
    }

    [Theory]
    [InlineData("bad.json", "{ \"filters\": [] }", "Could not load 'bad.json'")]
    [InlineData("bad.json", "", "The file is empty.")]
    [InlineData("bad.json", null, "must include a file name")]
    [InlineData(null, "{}", "must include a file name")]
    public async Task PostModel_BadRequest_Returns400WithErrorAndKeepsModel(string? fileName, string? content, string expected)
    {
        using var response = await PostModel(fileName, content);

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(expected, body.GetProperty("error").GetString(), StringComparison.Ordinal);
        Assert.Equal("machine_cart_3options_select_buy.json", await CurrentModelFileName());
    }
}
