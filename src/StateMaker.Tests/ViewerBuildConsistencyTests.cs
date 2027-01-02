using System.Text.Json.Nodes;
using StateMaker.Viewer;

namespace StateMaker.Tests;

/// <summary>
/// Checks that the viewer builds the same machine as <c>statemaker.console build</c>, for every
/// sample build file, when both use the same limits.
/// </summary>
[Collection(nameof(ViewerConsistencyTests))]
public class ViewerBuildConsistencyTests
{
    public static IEnumerable<object[]> BuildFiles() =>
        new[] { ("sampledata", "build_*.json"), ("sampledata", "genbuild_*.json"), ("samples", "*.json") }
            .SelectMany(x => Directory.EnumerateFiles(Path.Combine(AppContext.BaseDirectory, x.Item1), x.Item2))
            .Select(f => Path.GetRelativePath(AppContext.BaseDirectory, f).Replace('\\', '/'))
            .Order(StringComparer.Ordinal)
            .Select(f => new object[] { f });

    /// <summary>The build file with the limits that the viewer uses written into it.</summary>
    internal static JsonObject WithViewerLimits(string content)
    {
        var definition = JsonNode.Parse(content)!.AsObject();
        if (definition["config"] is not JsonObject config)
            definition["config"] = config = new JsonObject();
        config["maxStates"] = Math.Min(config["maxStates"]?.GetValue<int>() ?? 100, 1000);
        config["maxDepth"] ??= 50;
        return definition;
    }

    internal static string ConsoleBuild(string content)
    {
        var path = Path.Combine(Path.GetTempPath(), $"viewer_build_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, content);
        try
        {
            using var writer = new StringWriter();
            new BuildCommand().Execute(path, null, "json", writer);
            return writer.ToString();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void BuildFiles_IncludeEverySource()
    {
        var files = BuildFiles().Select(f => (string)f[0]).ToList();

        Assert.Contains("samples/large-build.json", files);
        Assert.Contains(files, f => f.StartsWith("sampledata/build_", StringComparison.Ordinal));
        Assert.Contains(files, f => f.StartsWith("sampledata/genbuild_", StringComparison.Ordinal));
    }

    [Theory]
    [MemberData(nameof(BuildFiles))]
    public void Build_EqualsConsoleBuildWithTheSameLimits(string file)
    {
        var content = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, file));
        var definition = WithViewerLimits(content);
        var session = new ViewerSession();

        session.LoadBuildFile(Path.GetFileName(file), content);
        Assert.Equal(definition["rules"]!.AsArray().Count, session.GetGraph().BuildFile!.Rules.Count);
        session.Build();

        // The same text means the same states, variables and transitions, in the same order.
        Assert.Equal(ConsoleBuild(definition.ToJsonString()), session.OriginalJson);
        Assert.NotEmpty(session.GetGraph().States);
    }
}
