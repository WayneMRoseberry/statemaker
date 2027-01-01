using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace StateMaker.Viewer.Editing;

/// <summary>What build files and filters have in common: reading and writing their JSON, and
/// editing its values, conditions and lists of rules.</summary>
internal static class EditableJson
{
    public const string ConditionProperty = "condition";

    /// <summary>How deep models can be nested in JSON. Groups inside groups can exceed the
    /// default of 64.</summary>
    public const int MaxDepth = 1000;

    // The default encoder would save ' as \u0027.
    private static readonly JsonSerializerOptions WriteOptions = new()
    {
        WriteIndented = true,
        NewLine = "\n",
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private static readonly JsonSerializerOptions CompactOptions = new()
    {
        MaxDepth = MaxDepth,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    /// <summary>Reads a file that its loader accepts, so that its root is an object.</summary>
    public static JsonObject Read(string json) => (JsonObject)ReadAny(json)!;

    public static string Write(JsonNode node) => node.ToJsonString(WriteOptions);

    /// <summary>Reads a value for the editors. Anything they cannot edit becomes read-only JSON.</summary>
    public static NamedValue ReadValue(string name, JsonNode? node)
    {
        var value = node?.GetValueKind() switch
        {
            JsonValueKind.String => new EditorValue(EditorValueKind.Text, node.GetValue<string>()),
            JsonValueKind.True => new EditorValue(EditorValueKind.TrueFalse, "true"),
            JsonValueKind.False => new EditorValue(EditorValueKind.TrueFalse, "false"),
            JsonValueKind.Number when IsEditable(node.ToJsonString()) =>
                new EditorValue(EditorValueKind.Number, node.ToJsonString()),
            _ => null,
        };
        return value is null
            ? new NamedValue(name, null, node?.ToJsonString(CompactOptions) ?? "null")
            : new NamedValue(name, value);
    }

    /// <summary>Turns a value from an editor into JSON.</summary>
    public static JsonNode? CreateValue(EditorValue? value, string input)
    {
        if (value is null)
            throw new EditException("Enter a value.", input);

        // Checks the value. Except for text, an expression and JSON write values the same way.
        var written = ExpressionWriter.WriteValue(value, input);
        return value.Kind == EditorValueKind.Text ? JsonValue.Create(value.Content) : JsonNode.Parse(written);
    }

    /// <summary>Turns an attribute from an editor into JSON, including a read-only value.</summary>
    public static JsonNode? CreateValue(NamedValue value, string input)
    {
        if (value.Value is not null || value.OtherJson is null)
            return CreateValue(value.Value, input);

        try
        {
            return ReadAny(value.OtherJson);
        }
        catch (JsonException)
        {
            throw new EditException("This value cannot be read. Replace it or delete it.", input);
        }
    }

    /// <summary>Writes a condition into a rule. Keeps the original text if the condition is
    /// still what that text reads as.</summary>
    public static void SetCondition(JsonObject rule, ConditionModel? condition, string input)
    {
        if (condition is null)
            throw new EditException("The condition is missing.", input);

        if (rule[ConditionProperty] is { } original
            && AreEqual(ExpressionReader.ReadCondition(original.GetValue<string>()).Condition, condition))
        {
            return;
        }
        rule[ConditionProperty] = WithInput(input, () => ExpressionWriter.WriteCondition(condition));
    }

    /// <summary>Runs a step whose refusals name an input inside <paramref name="input"/>.</summary>
    public static T WithInput<T>(string input, Func<T> step)
    {
        try
        {
            return step();
        }
        catch (EditException ex)
        {
            throw new EditException(ex.Errors
                .Select(error => error with { Input = error.Input is null ? input : $"{input}.{error.Input}" })
                .ToList());
        }
    }

    // Models have lists, which records do not compare by content.
    private static bool AreEqual(ConditionModel first, ConditionModel second) =>
        JsonSerializer.Serialize(first, CompactOptions) == JsonSerializer.Serialize(second, CompactOptions);

    // A number that is too large for an expression cannot be edited, but must be kept.
    private static bool IsEditable(string number)
    {
        try
        {
            ExpressionWriter.CheckNumber(number);
            return true;
        }
        catch (EditException)
        {
            return false;
        }
    }

    // Not JsonNode.Parse, because its objects fail on a property that occurs twice. The loaders
    // use the last value, so that one is kept.
    private static JsonNode? ReadAny(string json)
    {
        using var document = JsonDocument.Parse(json);
        return ToNode(document.RootElement.Clone());
    }

    private static JsonNode? ToNode(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                var result = new JsonObject();
                foreach (var property in element.EnumerateObject())
                    result[property.Name] = ToNode(property.Value);
                return result;
            case JsonValueKind.Array:
                return new JsonArray([.. element.EnumerateArray().Select(ToNode)]);
            default:
                // Keeps the exact text of a number, such as 5.0. Gives null for null.
                return JsonValue.Create(element);
        }
    }
}
