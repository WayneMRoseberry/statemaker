using System.Text.Json;
using System.Text.Json.Nodes;

namespace StateMaker.Viewer.Editing;

/// <summary>
/// The JSON of a filter. It cannot be changed: an edit returns a new document, and a refused
/// edit throws <see cref="EditException"/>. Everything that was not edited is kept.
/// </summary>
public sealed class FilterDocument
{
    private const string FiltersProperty = "filters";
    private const string AttributesProperty = "attributes";

    private readonly JsonObject _root;

    // The text of lists and objects in the file, which the states of the machine get.
    private readonly IReadOnlyDictionary<string, string> _valueTexts;

    private FilterDocument(JsonObject root, IReadOnlyDictionary<string, string> valueTexts)
    {
        _root = root;
        _valueTexts = valueTexts;
    }

    /// <summary>A filter without rules.</summary>
    public static FilterDocument Empty { get; } = new(
        new JsonObject { [FiltersProperty] = new JsonArray() }, new Dictionary<string, string>());

    /// <summary>Call only with JSON that <see cref="FilterDefinitionLoader"/> accepts.</summary>
    public static FilterDocument Parse(string json)
    {
        using var document = JsonDocument.Parse(json);
        var attributes = document.RootElement.GetProperty(FiltersProperty).EnumerateArray()
            .Select(rule => rule.TryGetProperty(AttributesProperty, out var found) ? found : default);
        return new FilterDocument(EditableJson.Read(json), EditableJson.FindValueTexts(attributes));
    }

    public string ToJson() => EditableJson.Write(_root, _valueTexts);

    private JsonArray Rules => (JsonArray)_root[FiltersProperty]!;

    public IReadOnlyList<FilterRuleModel> GetRules() =>
        Rules.Select((rule, i) => new FilterRuleModel(
            i,
            ExpressionReader.ReadCondition(rule![EditableJson.ConditionProperty]!.GetValue<string>()).Condition,
            ReadAttributes((JsonObject)rule))).ToList();

    /// <summary>
    /// Replaces the rules with a list from the editor. A rule with an original position keeps
    /// what the editor does not show and the text of an unedited condition. Two rules can have
    /// the same original position, when one is a duplicate of the other.
    /// </summary>
    public FilterDocument WithRules(IReadOnlyList<FilterRuleModel> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);

        var created = EditException.RunAll(rules, (rule, i) => (JsonNode?)CreateRule(rule, $"rules[{i}]")).ToArray();
        var root = (JsonObject)_root.DeepClone();
        root[FiltersProperty] = new JsonArray(created);
        return new FilterDocument(root, _valueTexts);
    }

    private JsonObject CreateRule(FilterRuleModel rule, string input)
    {
        if (rule is null)
            throw new EditException("The rule is missing.", input);
        if (rule.OriginalPosition is { } position && (position < 0 || position >= Rules.Count))
            throw new EditException("This rule is no longer in the filter.", input);

        var created = rule.OriginalPosition is { } original ? (JsonObject)Rules[original]!.DeepClone() : [];
        var attributes = rule.Attributes ?? [];
        EditException.RunAll(
            () => EditableJson.SetCondition(created, rule.Condition, $"{input}.condition"),
            () =>
            {
                if (!attributes.SequenceEqual(ReadAttributes(created)))
                    created[AttributesProperty] = CreateAttributes(attributes, $"{input}.attributes");
            });
        return created;
    }

    private static JsonObject CreateAttributes(IReadOnlyList<NamedValue> attributes, string input)
    {
        var created = new JsonObject();
        EditException.RunAll(attributes, (attribute, i) =>
        {
            if (attribute is null)
                throw new EditException("The attribute is missing.", $"{input}[{i}]");
            if (string.IsNullOrWhiteSpace(attribute.Name))
                throw new EditException("Enter a name for the attribute.", $"{input}[{i}].name");
            if (created.ContainsKey(attribute.Name))
            {
                throw new EditException(
                    $"This rule already has an attribute named '{attribute.Name}'. Use another name.", $"{input}[{i}].name");
            }
            created[attribute.Name] = EditableJson.CreateValue(attribute, $"{input}[{i}].value");
            return true;
        });
        return created;
    }

    // The loader ignores attributes that are not an object, such as null.
    private static List<NamedValue> ReadAttributes(JsonObject rule) =>
        rule[AttributesProperty] is JsonObject attributes
            ? attributes.Select(a => EditableJson.ReadValue(a.Key, a.Value)).ToList()
            : [];
}
