using System.Text.Json;

namespace StateMaker.UITests.Helpers;

/// <summary>
/// What a state machine file contains, read straight from the JSON and not with the library, so
/// that a fault in the library cannot hide itself by being in both the expected and the actual
/// result.
/// </summary>
public sealed record MachineContent(string? StartingStateId, IReadOnlyList<StateContent> States,
    IReadOnlyList<TransitionContent> Transitions)
{
    /// <summary>Reads a valid file. Throws if it has another shape.</summary>
    public static MachineContent Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        return new MachineContent(
            root.TryGetProperty("startingStateId", out var start) ? start.GetString() : null,
            root.GetProperty("states").EnumerateObject().Select(ReadState).ToList(),
            root.TryGetProperty("transitions", out var transitions)
                ? transitions.EnumerateArray().Select(t => new TransitionContent(
                    t.GetProperty("sourceStateId").GetString()!,
                    t.GetProperty("targetStateId").GetString()!,
                    t.GetProperty("ruleName").GetString()!)).ToList()
                : []);
    }

    private static StateContent ReadState(JsonProperty state)
    {
        // Attributes, which filters add, are stored next to the variables under this name.
        const string Attributes = "attributes";
        var attributes = state.Value.TryGetProperty(Attributes, out var value) && value.ValueKind == JsonValueKind.Object
            ? value.EnumerateObject().ToDictionary(p => p.Name, p => ReadValue(p.Value))
            : new Dictionary<string, object?>();
        var variables = state.Value.EnumerateObject()
            .Where(p => p.Name != Attributes || p.Value.ValueKind != JsonValueKind.Object)
            .ToDictionary(p => p.Name, p => ReadValue(p.Value));
        return new StateContent(state.Name, variables, attributes);
    }

    /// <summary>
    /// Returns text, a number, true or false, or null. The viewer keeps a list or an object as
    /// its JSON text, and so does this.
    /// </summary>
    internal static object? ReadValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => value.GetDouble(),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        JsonValueKind.Null => null,
        _ => value.GetRawText(),
    };
}

/// <summary>A state with its variables and the attributes that filters gave it.</summary>
public sealed record StateContent(string Id, IReadOnlyDictionary<string, object?> Variables,
    IReadOnlyDictionary<string, object?> Attributes)
{
    /// <summary>The value of a number. Throws <see cref="MissingVariableException"/> if there is none.</summary>
    public double Number(string variable) => (double)Get(variable);

    /// <summary>The value of a text. Throws <see cref="MissingVariableException"/> if there is none.</summary>
    public string Text(string variable) => (string)Get(variable);

    // A null counts as missing, as it does in a filter.
    private object Get(string variable) =>
        Variables.GetValueOrDefault(variable) ?? throw new MissingVariableException(variable);
}

public sealed record TransitionContent(string Source, string Target, string RuleName);

/// <summary>A filter uses a variable that a state does not have.</summary>
public sealed class MissingVariableException : Exception
{
    public MissingVariableException(string variable) : base($"A state has no variable '{variable}'.")
    {
    }
}
