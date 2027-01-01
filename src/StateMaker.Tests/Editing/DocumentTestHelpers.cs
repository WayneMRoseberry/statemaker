using System.Text.Json;
using StateMaker.Viewer.Editing;

namespace StateMaker.Tests.Editing;

internal static class DocumentTestHelpers
{
    /// <summary>
    /// The content of JSON without its layout: the order of properties, the exact text of
    /// numbers, and the last value of a repeated property, as the loaders read it.
    /// </summary>
    public static string Content(string json)
    {
        using var document = JsonDocument.Parse(json);
        return Render(document.RootElement);
    }

    private static string Render(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var names = element.EnumerateObject().Select(p => p.Name).Distinct();
                return "{" + string.Join(",", names.Select(n =>
                    JsonSerializer.Serialize(n) + ":" + Render(element.GetProperty(n)))) + "}";
            case JsonValueKind.Array:
                return "[" + string.Join(",", element.EnumerateArray().Select(Render)) + "]";
            case JsonValueKind.String:
                return JsonSerializer.Serialize(element.GetString());
            default:
                return element.GetRawText();
        }
    }

    public static void AssertContent(string expectedJson, string actualJson) =>
        Assert.Equal(Content(expectedJson), Content(actualJson));

    public static EditException AssertRefused(Action edit, string? input, params string[] words)
    {
        var ex = Assert.Throws<EditException>(edit);
        Assert.Equal(input, ex.Input);
        Assert.All(words, word => Assert.Contains(word, ex.Message, StringComparison.Ordinal));
        return ex;
    }

    public static EditorValue TextValue(string content) => new(EditorValueKind.Text, content);
    public static EditorValue NumberValue(string content) => new(EditorValueKind.Number, content);
    public static EditorValue TrueFalseValue(string content) => new(EditorValueKind.TrueFalse, content);

    public static IEnumerable<string> SampleFiles(string pattern) =>
        new[] { "sampledata", "samples" }
            .SelectMany(folder => Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, folder), pattern))
            .Where(path => !Path.GetFileName(path).Contains("invalid", StringComparison.Ordinal));
}
