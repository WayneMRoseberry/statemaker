using System.Text.Json;

namespace StateMaker.UITests.Helpers;

/// <summary>
/// A state machine file used as test data, with the facts that tests compare the page to. They
/// are read straight from the JSON, not with the library, so that a fault in the library's
/// importer cannot hide itself by being in both the expected and the actual result.
/// </summary>
public sealed record MachineFile(string FullPath, int StateCount, int TransitionCount)
{
    public string FileName => Path.GetFileName(FullPath);

    /// <summary>What the status line says when the whole machine is shown.</summary>
    public string WholeMachineStatus =>
        $"Showing {StateCount} of {StateCount} states \u00b7 {TransitionCount} of {TransitionCount} transitions";

    /// <summary>Reads a file from the <c>sampledata</c> folder.</summary>
    public static MachineFile FromSampleData(string fileName)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "sampledata", fileName);
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        return new MachineFile(path,
            json.RootElement.GetProperty("states").EnumerateObject().Count(),
            json.RootElement.GetProperty("transitions").GetArrayLength());
    }
}
