using NCalc;
using StateMaker.Viewer.Editing;
using static StateMaker.Tests.Editing.EditingTestHelpers;

namespace StateMaker.Tests.Editing;

/// <summary>Reads the expressions of every valid sample file (PRD 8, metric 4).</summary>
[Collection(EditingTestGroup.Name)]
public class SampleExpressionTests
{
    private static IEnumerable<string> SampleFiles(string pattern) =>
        new[] { "sampledata", "samples" }
            .SelectMany(folder => Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, folder), pattern))
            .Where(path => !Path.GetFileName(path).Contains("invalid", StringComparison.Ordinal));

    private static List<DeclarativeRule> BuildRules() =>
        SampleFiles("*build*.json")
            .SelectMany(path => new BuildDefinitionLoader().LoadFromJson(File.ReadAllText(path)).Rules)
            .Cast<DeclarativeRule>()
            .ToList();

    private static List<string> Conditions() =>
        SampleFiles("filter_*.json")
            .SelectMany(path => FilterDefinitionLoader.LoadFromJson(File.ReadAllText(path)).Filters)
            .Select(rule => rule.Condition)
            .Concat(BuildRules().Select(rule => rule.Condition))
            .Distinct()
            .ToList();

    // Decided from the parsed expression, without the product's reader.
    private static bool UsesOnlyRows(LogicalExpression expression) => expression switch
    {
        BinaryExpression { Type: BinaryExpressionType.And or BinaryExpressionType.Or } b =>
            UsesOnlyRows(b.LeftExpression) && UsesOnlyRows(b.RightExpression),
        UnaryExpression { Type: UnaryExpressionType.Not } u => UsesOnlyRows(u.Expression),
        BinaryExpression
        {
            Type: BinaryExpressionType.Equal or BinaryExpressionType.NotEqual or BinaryExpressionType.Lesser
                or BinaryExpressionType.LesserOrEqual or BinaryExpressionType.Greater or BinaryExpressionType.GreaterOrEqual,
            LeftExpression: Identifier,
            RightExpression: Identifier or ValueExpression or UnaryExpression { Type: UnaryExpressionType.Negate, Expression: ValueExpression },
        } => true,
        ValueExpression { Value: true } => true,
        _ => false,
    };

    [Fact]
    public void Conditions_ThatUseOnlyComparisonsAndOrNot_OpenAsRows()
    {
        var conditions = Conditions();
        var asRows = conditions.Where(c => UsesOnlyRows(Parse(c)!)).ToList();

        // Guards against a pattern that finds no files.
        Assert.True(asRows.Count > 40, $"Only {asRows.Count} conditions were found.");
        Assert.All(asRows, condition =>
        {
            var reading = ExpressionReader.ReadCondition(condition);
            Assert.Null(reading.Reason);
            Assert.Equal(ParsedStructure(condition),
                ParsedStructure(ExpressionWriter.WriteCondition(reading.Condition)));
        });

        Assert.Equal(["step % 2 == 0"], conditions.Except(asRows));
        Assert.NotNull(ExpressionReader.ReadCondition("step % 2 == 0").Reason);
    }

    [Fact]
    public void Transformations_ReadAndWritten_HaveTheSameStructure()
    {
        var transformations = BuildRules().SelectMany(rule => rule.Transformations).Distinct().ToList();

        Assert.NotEmpty(transformations);
        Assert.All(transformations, t =>
        {
            var change = ExpressionReader.ReadChange(t.Key, t.Value);
            Assert.NotEqual(ChangeAction.Advanced, change.Action);
            Assert.Equal(ParsedStructure(t.Value), ParsedStructure(ExpressionWriter.WriteChange(change)));
        });
    }
}
