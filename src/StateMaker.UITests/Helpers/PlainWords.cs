using System.Globalization;

namespace StateMaker.UITests.Helpers;

/// <summary>
/// What the viewer must show for each condition and change in the test files. Written by hand and
/// not worked out with the product, so that a fault in it cannot hide itself. Text that is missing
/// here makes the test fail.
/// </summary>
public static class PlainWords
{
    private static readonly string[] LongConditionValues =
        Enumerable.Range(1001, 40).Select(n => n.ToString(CultureInfo.InvariantCulture)).ToArray();

    /// <summary>A condition of over 500 characters.</summary>
    public static string LongCondition { get; } = string.Join(" && ", LongConditionValues.Select(n => $"count != {n}"));

    private static readonly Dictionary<string, string> Conditions = new()
    {
        ["true"] = "Always",
        ["ui == 'alerts'"] = "ui equals alerts",
        ["packed < 31"] = "packed is less than 31",
        ["shipped < packed"] = "shipped is less than the value of packed",
        ["count < 99"] = "count is less than 99",
        ["count == 0"] = "count equals 0",
        ["count == 1"] = "count equals 1",
        ["step == 0"] = "step equals 0",
        ["step == 3"] = "step equals 3",
        ["step == 6"] = "step equals 6",
        ["step >= 0"] = "step is at least 0",
        ["step >= 3"] = "step is at least 3",
        ["step >= 0 && step < 6"] = "step is at least 0 and step is less than 6",
        ["displayed == 'options'"] = "displayed equals options",
        ["displayed != 'options' && step > 1 && cart == 'empty' && buy != 'done'"] =
            "displayed does not equal options and step is greater than 1 and cart equals empty and buy does not equal done",
        ["displayed == 'cart' && displayed != 'options' && cart != 'empty'"] =
            "displayed equals cart and displayed does not equal options and cart does not equal empty",
        ["step >= 1 && step <= 4 && name == 'Action1'"] = "step is at least 1 and step is at most 4 and name equals Action1",
        ["step >= 1 && step <= 4 && name == 'Action2'"] = "step is at least 1 and step is at most 4 and name equals Action2",
        ["step >= 1 && step <= 4 && name == 'Action3'"] = "step is at least 1 and step is at most 4 and name equals Action3",
        ["step >= 1 && step <= 4 && name == 'Action4'"] = "step is at least 1 and step is at most 4 and name equals Action4",
        ["step >= 1 && step <= 4 && name == 'Action5'"] = "step is at least 1 and step is at most 4 and name equals Action5",
        ["branch == 'trunk' && step <= 9"] = "branch equals trunk and step is at most 9",
        ["branch == 'branch1' && step <= 9"] = "branch equals branch1 and step is at most 9",
        ["branch == 'branch2' && step <= 9"] = "branch equals branch2 and step is at most 9",
        ["step >= 2 && step <= 9 && branch == 'branch1'"] = "step is at least 2 and step is at most 9 and branch equals branch1",
        ["step >= 2 && step <= 9 && branch == 'branch2'"] = "step is at least 2 and step is at most 9 and branch equals branch2",
        [LongCondition] = string.Join(" and ", LongConditionValues.Select(n => $"count does not equal {n}")),
        // Advanced text is shown as typed.
        ["count <"] = "count <",
        ["count + 1"] = "count + 1",
    };

    private static readonly Dictionary<(string Variable, string Expression), string> Changes = new()
    {
        [("ui", "'blueai'")] = "set ui to blueai",
        [("packed", "packed + 1")] = "set packed to packed plus 1",
        [("shipped", "shipped + 1")] = "set shipped to shipped plus 1",
        [("count", "1")] = "set count to 1",
        [("count", "2")] = "set count to 2",
        [("count", "count + 1")] = "set count to count plus 1",
        [("count", "count + 2")] = "set count to count plus 2",
        [("count", "count + 3")] = "set count to count plus 3",
        [("step", "0")] = "set step to 0",
        [("step", "step + 1")] = "set step to step plus 1",
        [("step", "step -3")] = "set step to step minus 3",
        [("loops", "loops +1")] = "set loops to loops plus 1",
        [("displayed", "'options'")] = "set displayed to options",
        [("displayed", "'fish'")] = "set displayed to fish",
        [("displayed", "'salad'")] = "set displayed to salad",
        [("displayed", "'beef'")] = "set displayed to beef",
        [("displayed", "'cart'")] = "set displayed to cart",
        [("cart", "displayed")] = "set cart to the value of displayed",
        [("cart", "'empty'")] = "set cart to empty",
        [("buy", "'done'")] = "set buy to done",
        [("name", "'Action1'")] = "set name to Action1",
        [("name", "'Action2'")] = "set name to Action2",
        [("name", "'Action3'")] = "set name to Action3",
        [("name", "'Action4'")] = "set name to Action4",
        [("name", "'Action5'")] = "set name to Action5",
        [("branch", "'branch1'")] = "set branch to branch1",
        [("branch", "'branch2'")] = "set branch to branch2",
        [("branch", "'trunk'")] = "set branch to trunk",
    };

    /// <summary>The whole text of the rectangle of a rule.</summary>
    public static string OfRule(BuildRuleData rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        return string.Join('\n', [rule.Name, "", $"When: {Conditions[rule.Condition]}",
            .. rule.Transformations.Select(t => Changes[(t.Key, t.Value)]).DefaultIfEmpty("No transformations")]);
    }
}
