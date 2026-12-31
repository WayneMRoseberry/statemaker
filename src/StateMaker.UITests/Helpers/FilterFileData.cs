using System.Text.Json;

namespace StateMaker.UITests.Helpers;

/// <summary>A rule of a filter. <see cref="Matches"/> does by hand what the condition says.</summary>
public sealed record FilterRuleData(string Condition, IReadOnlyDictionary<string, object?> Attributes,
    Func<StateContent, bool> Matches);

/// <summary>
/// A filter file used as test data, with the facts that tests compare the page to.
/// <see cref="Rules"/> is null when the viewer must refuse the file, whatever the machine.
/// </summary>
public sealed record FilterFileData(string FullPath, IReadOnlyList<FilterRuleData>? Rules)
{
    // What each condition in the sample files means, written by hand and not worked out with the
    // library. A condition that is missing here makes reading its file fail.
    private static readonly Dictionary<string, Func<StateContent, bool>> Conditions = new()
    {
        ["step >= 0"] = s => s.Number("step") >= 0,
        ["step >= 3"] = s => s.Number("step") >= 3,
        ["step >= 5"] = s => s.Number("step") >= 5,
        ["step >= 9"] = s => s.Number("step") >= 9,
        ["step == 0"] = s => s.Number("step") == 0,
        ["step == 1"] = s => s.Number("step") == 1,
        ["step == 2"] = s => s.Number("step") == 2,
        ["step == 5"] = s => s.Number("step") == 5,
        ["step > 1000"] = s => s.Number("step") > 1000,
        ["step % 2 == 0"] = s => s.Number("step") % 2 == 0,
        ["step == 4 && buy == 'done'"] = s => s.Number("step") == 4 && s.Text("buy") == "done",
        ["step > 0 && name == 'Action3'"] = s => s.Number("step") > 0 && s.Text("name") == "Action3",
        ["cart == 'fish'"] = s => s.Text("cart") == "fish",
        ["loops == 2"] = s => s.Number("loops") == 2,
        ["branch == 'branch1'"] = s => s.Text("branch") == "branch1",
        ["_stateId == 'S0'"] = s => s.Id == "S0",
        ["_stateId == 'S4'"] = s => s.Id == "S4",
    };

    public string FileName => Path.GetFileName(FullPath);

    public bool IsValid => Rules is not null;

    /// <summary>
    /// The states that at least one rule matches. Returns null when the viewer must refuse the
    /// filter for this machine: the file is not valid, or a rule uses a variable that a state
    /// does not have.
    /// </summary>
    public IReadOnlyList<string>? FindMatches(MachineContent machine)
    {
        ArgumentNullException.ThrowIfNull(machine);
        if (Rules is null)
            return null;

        try
        {
            // Every rule is tried on every state, as in the viewer, so that no missing variable is overlooked.
            return machine.States.Where(state => Rules.Select(rule => rule.Matches(state)).ToList().Contains(true))
                .Select(state => state.Id).ToList();
        }
        catch (MissingVariableException)
        {
            return null;
        }
    }

    /// <summary>Reads a valid file from the <c>sampledata</c> folder.</summary>
    public static FilterFileData FromSampleData(string fileName)
    {
        var path = MachineFile.SamplePath(fileName);
        using var json = JsonDocument.Parse(File.ReadAllText(path));
        return new FilterFileData(path, json.RootElement.GetProperty("filters").EnumerateArray().Select(ReadRule).ToList());
    }

    /// <summary>All filter files for random tests, always in the same order.</summary>
    public static IReadOnlyList<FilterFileData> CreatePool() =>
    [
        // One, some and all states.
        FromSampleData("filter_start_state.json"),
        FromSampleData("filter_state_id_s4.json"),
        FromSampleData("filter_cart_fish.json"),
        FromSampleData("filter_cart_bought.json"),
        FromSampleData("filter_even_steps.json"),
        FromSampleData("filter_mid_step5.json"),
        FromSampleData("filter_loopchain_loop2.json"),
        FromSampleData("filter_merge_branch1.json"),
        FromSampleData("filter_tree_action3.json"),
        FromSampleData("filter_multiple_rules.json"),
        FromSampleData("filter_all_states.json"),
        // None.
        FromSampleData("filter_no_match.json"),
        FromSampleData("filter_empty_rules.json"),
        // With and without attributes.
        FromSampleData("filter_attribute_types.json"),
        FromSampleData("filter_no_attributes.json"),

        Invalid("filter_invalid_empty_file.json"),
        Invalid("filter_invalid_json.json"),
        Invalid("filter_invalid_no_filters_property.json"),
        Invalid("filter_invalid_missing_condition.json"),
        Invalid("filter_invalid_condition_syntax.json"),
        Invalid("filter_invalid_condition_not_boolean.json"),
        Invalid("filter_invalid_undefined_variable.json"),
    ];

    private static FilterFileData Invalid(string fileName) => new(MachineFile.SamplePath(fileName), null);

    private static FilterRuleData ReadRule(JsonElement rule)
    {
        var condition = rule.GetProperty("condition").GetString()!;
        var attributes = rule.TryGetProperty("attributes", out var values)
            ? values.EnumerateObject().ToDictionary(p => p.Name, p => MachineContent.ReadValue(p.Value))
            : new Dictionary<string, object?>();
        return new FilterRuleData(condition, attributes, Conditions[condition]);
    }
}
