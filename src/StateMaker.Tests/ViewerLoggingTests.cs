using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Logging;
using StateMaker.Viewer;
using Level = Microsoft.Extensions.Logging.LogLevel;

namespace StateMaker.Tests;

/// <summary>
/// Tests for what the viewer logs, at which level, and what it must not log. The entries are
/// those that pass the viewer's own level settings, so they are also the ones in its console.
/// </summary>
public sealed class ViewerLoggingTests : IAsyncLifetime
{
    // A value that appears in the loaded files and must never appear in the log.
    private const string Secret = "tops3cret";

    private const string ModelJson = $$"""
        {
          "startingStateId": "S0",
          "states": { "S0": { "x": 1, "text": "{{Secret}}" }, "S1": { "x": 2, "text": "{{Secret}}" } },
          "transitions": [ { "sourceStateId": "S0", "targetStateId": "S1", "ruleName": "Go" } ]
        }
        """;

    private const string FilterJson = $$"""
        { "filters": [ { "condition": "x == 2", "attributes": { "mark": "{{Secret}}" } }, { "condition": "text == 'no'" } ] }
        """;

    private static string BuildJson(string condition = "x < 3", string config = "{}") => $$"""
        {
          "initialState": { "x": 0, "text": "{{Secret}}" },
          "rules": [ { "name": "Count", "condition": "{{condition}}", "transformations": { "x": "x + 1" } } ],
          "config": {{config}}
        }
        """;

    private readonly ConcurrentQueue<Entry> _entries = new();
    private WebApplication? _app;
    private HttpClient? _client;

    public Task InitializeAsync() => Start(new ViewerSession());

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null)
            await _app.DisposeAsync();
    }

    private async Task Start(ViewerSession session, string environment = "Production")
    {
        _client?.Dispose();
        if (_app is not null)
            await _app.DisposeAsync();

        _app = Program.CreateApp(session, "http://localhost", b =>
        {
            b.Environment.EnvironmentName = environment;
            b.WebHost.UseTestServer();
            b.Logging.AddProvider(new CollectingProvider(_entries));
        });
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    private async Task<HttpStatusCode> Post(string path, object body)
    {
        using var response = await _client!.PostAsJsonAsync(new Uri(path, UriKind.Relative), body);
        return response.StatusCode;
    }

    private Task<HttpStatusCode> Load(string path, string fileName, string content) =>
        Post(path, new { fileName, content });

    private async Task<HttpStatusCode> Get(string path)
    {
        using var response = await _client!.GetAsync(new Uri(path, UriKind.Relative));
        return response.StatusCode;
    }

    /// <summary>Returns the entries so far, and forgets them.</summary>
    private List<Entry> TakeAll()
    {
        var entries = new List<Entry>();
        while (_entries.TryDequeue(out var entry))
            entries.Add(entry);
        return entries;
    }

    /// <summary>Checks the only entry since the last call, and forgets it.</summary>
    private Entry ExpectOne(Level level, params string[] parts)
    {
        var entry = Assert.Single(TakeAll());
        Assert.Equal(level, entry.Level);
        Assert.Equal("StateMaker.Viewer", entry.Category);
        Assert.All(parts, part => Assert.Contains(part, entry.Message, StringComparison.Ordinal));
        return entry;
    }

    [Fact]
    public async Task Loads_AreLoggedWithFileNameAndCount()
    {
        await Load("/api/model", "machine.json", ModelJson);
        ExpectOne(Level.Information, "Loaded machine 'machine.json' with 2 states");

        await Load("/api/filter", "filter.json", FilterJson);
        ExpectOne(Level.Information, "Loaded filter 'filter.json' with 2 rules");

        await Load("/api/build-file", "build.json", BuildJson());
        ExpectOne(Level.Information, "Loaded build file 'build.json' with 1 rules");
    }

    [Theory]
    [InlineData("{}", "4 states, 3 transitions. Limits reached: none.")]
    [InlineData("""{ "maxStates": 2 }""", "2 states, 1 transitions. Limits reached: The build stopped at the build file's limit of 2 states.")]
    public async Task Build_IsLoggedWithSizeDurationAndLimits(string config, string expected)
    {
        await Load("/api/build-file", "build.json", BuildJson(config: config));
        TakeAll();

        await Post("/api/build", new { });

        Assert.Matches(@"^Built 'build\.json' in \d+ ms: ", ExpectOne(Level.Information, expected).Message);
    }

    [Fact]
    public async Task ViewModeAndClearedFilter_AreLoggedWithTheNewValue()
    {
        await Load("/api/build-file", "build.json", BuildJson());
        await Post("/api/build", new { });
        await Load("/api/filter", "filter.json", FilterJson);
        TakeAll();

        await Post("/api/view", new { view = "Rules" });
        ExpectOne(Level.Information, "View set to Rules");

        await Post("/api/mode", new { mode = "Hide" });
        ExpectOne(Level.Information, "Display mode set to Hide");

        await Post("/api/filter/clear", new { });
        ExpectOne(Level.Information, "Filter cleared", "ShowAll");
    }

    [Fact]
    public async Task Exports_AreLoggedWithFormatNameAndCount()
    {
        await Load("/api/model", "machine.json", ModelJson);
        await Load("/api/filter", "filter.json", FilterJson);
        await Post("/api/mode", new { mode = "Hide" });
        TakeAll();

        await Get("/api/export/mermaid");
        ExpectOne(Level.Information, "Created Mermaid file 'machine.mmd' with 1 states");

        await Get("/api/export/json?scope=visible");
        ExpectOne(Level.Information, "Created JSON file 'machine-filtered.json' with 1 states");

        await Get("/api/export/json?scope=full");
        ExpectOne(Level.Information, "Created JSON file 'machine.json' with 2 states");
    }

    [Fact]
    public async Task RefusedFiles_AreWarningsWithOperationFileNameAndReason()
    {
        Assert.Equal(HttpStatusCode.BadRequest, await Load("/api/model", "bad.json", ""));
        ExpectOne(Level.Warning, "load machine", "'bad.json'", "The file is empty.");

        Assert.Equal(HttpStatusCode.BadRequest, await Load("/api/build-file", "bad.json", BuildJson(config: """{ "maxDepth": 0 }""")));
        ExpectOne(Level.Warning, "load build file", "'bad.json'", "'maxDepth' must be 1 or more");

        Assert.Equal(HttpStatusCode.BadRequest, await Load("/api/filter", "bad.json", "{}"));
        ExpectOne(Level.Warning, "load filter", "'bad.json'", "Load a model before loading a filter.");
    }

    [Fact]
    public async Task RefusedBuild_IsAWarning()
    {
        await Post("/api/build", new { });
        ExpectOne(Level.Warning, "build", "Load a build file before building.");

        await Load("/api/build-file", "build.json", BuildJson("x +"));
        TakeAll();
        await Post("/api/build", new { });
        ExpectOne(Level.Warning, "build 'build.json'", "Error in expression 'x +'");
    }

    [Fact]
    public async Task RefusedRequests_AreWarningsWithReason()
    {
        await Post("/api/model", new { });
        ExpectOne(Level.Warning, "load machine", "must include a file name");
        await Post("/api/view", new { view = "Sideways" });
        ExpectOne(Level.Warning, "change view", "Unknown view 'Sideways'");
        await Post("/api/view", new { view = "Rules" });
        ExpectOne(Level.Warning, "change view", "Load a build file");
        await Post("/api/mode", new { mode = "Sideways" });
        ExpectOne(Level.Warning, "change display mode", "Unknown display mode 'Sideways'");
        await Post("/api/mode", new { mode = "Hide" });
        ExpectOne(Level.Warning, "change display mode", "Load a filter");
        await Get("/api/export/mermaid");
        ExpectOne(Level.Warning, "create Mermaid file", "nothing to save");
        await Get("/api/export/json?scope=full");
        ExpectOne(Level.Warning, "create JSON file", "nothing to save");
        await Get("/api/export/json?scope=some");
        ExpectOne(Level.Warning, "create JSON file", "Unknown scope 'some'");
    }

    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task RequestThatIsNotJson_IsAWarningWithoutItsContent(string environment)
    {
        await Start(new ViewerSession(), environment);
        using var body = new StringContent(Secret, System.Text.Encoding.UTF8, "application/json");

        using var response = await _client!.PostAsync(new Uri("/api/model", UriKind.Relative), body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.NotNull((await response.Content.ReadFromJsonAsync<ErrorResponse>())!.Error);
        var entry = ExpectOne(Level.Warning, "POST /api/model");
        Assert.DoesNotContain(Secret, entry.Message, StringComparison.Ordinal);
    }

    // In Development, ASP.NET has an error page of its own, which also logs exceptions.
    [Theory]
    [InlineData("Production")]
    [InlineData("Development")]
    public async Task UnexpectedException_IsOneErrorWithTheException(string environment)
    {
        await Start(new ViewerSession((_, _, _) => throw new InvalidOperationException("Failed on purpose.")), environment);
        await Load("/api/build-file", "build.json", BuildJson());
        TakeAll();

        using var response = await _client!.PostAsJsonAsync(new Uri("/api/build", UriKind.Relative), new { });

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var error = (await response.Content.ReadFromJsonAsync<ErrorResponse>())!.Error;
        Assert.Contains("unexpected error", error, StringComparison.Ordinal);
        Assert.DoesNotContain("on purpose", error, StringComparison.Ordinal);
        var entry = ExpectOne(Level.Error, "POST /api/build");
        Assert.Equal("Failed on purpose.", Assert.IsType<InvalidOperationException>(entry.Exception).Message);
    }

    [Fact]
    public async Task CommandLineFile_IsLoggedWhenTheAppIsCreated()
    {
        var session = new ViewerSession();
        Assert.False(session.TryLoadStartupModel("does-not-exist.json", out var error));
        await Start(session);
        ExpectOne(Level.Warning, "command-line file", error!);

        var path = Path.Combine(AppContext.BaseDirectory, "sampledata", "machine_cart_3options_select_buy.json");
        Assert.True(session.TryLoadStartupModel(path, out _));
        await Start(session);
        ExpectOne(Level.Information, "Loaded machine 'machine_cart_3options_select_buy.json' with 9 states");
    }

    [Fact]
    public async Task NoEntry_HasAVariableValue()
    {
        await Load("/api/model", "machine.json", ModelJson);
        await Load("/api/filter", "filter.json", FilterJson);
        await Load("/api/filter", "bad.json", """{ "filters": [ { "condition": "text" } ] }""");
        await Post("/api/mode", new { mode = "Hide" });
        await Get("/api/export/mermaid");
        await Get("/api/export/json?scope=full");
        await Get("/api/export/json?scope=visible");
        await Post("/api/filter/clear", new { });
        await Load("/api/model", "bad.json", ModelJson[..^10]);
        await Load("/api/model", "bad.json", ModelJson.Replace("\"S1\", \"ruleName", "\"S9\", \"ruleName", StringComparison.Ordinal));
        await Load("/api/build-file", "bad.json", BuildJson("y == 1"));
        await Load("/api/build-file", "build.json", BuildJson("text"));
        await Post("/api/build", new { });
        await Load("/api/build-file", "build.json", BuildJson());
        await Post("/api/build", new { });
        await Post("/api/view", new { view = "Rules" });

        var entries = TakeAll();
        Assert.Equal(16, entries.Count);
        Assert.Equal(5, entries.Count(e => e.Level == Level.Warning));
        Assert.All(entries, e => Assert.DoesNotContain(Secret, e.Message + e.Exception, StringComparison.Ordinal));
    }

    private sealed record Entry(Level Level, string Category, string Message, Exception? Exception);

    private sealed class CollectingProvider(ConcurrentQueue<Entry> entries) : ILoggerProvider
    {
        public Microsoft.Extensions.Logging.ILogger CreateLogger(string categoryName) => new Collecting(entries, categoryName);

        public void Dispose()
        {
        }

        private sealed class Collecting(ConcurrentQueue<Entry> entries, string category) : Microsoft.Extensions.Logging.ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(Level logLevel) => true;

            public void Log<TState>(Level logLevel, EventId eventId, TState state, Exception? exception,
                Func<TState, Exception?, string> formatter) =>
                entries.Enqueue(new Entry(logLevel, category, formatter(state, exception), exception));
        }
    }
}
