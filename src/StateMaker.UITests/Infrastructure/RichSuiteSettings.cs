using System.Globalization;

namespace StateMaker.UITests.Infrastructure;

/// <summary>The settings of the rich UI test suite, which come from environment variables.</summary>
/// <param name="Walks">How many walks each walk test does.</param>
/// <param name="Steps">The most steps in one walk.</param>
/// <param name="Seed">When set, only the walk with this seed is done.</param>
public sealed record RichSuiteSettings(int Walks, int Steps, int? Seed)
{
    public const string EnabledVariable = "STATEMAKER_RICH_UI";
    public const string WalksVariable = "STATEMAKER_RICH_UI_WALKS";
    public const string StepsVariable = "STATEMAKER_RICH_UI_STEPS";
    public const string SeedVariable = "STATEMAKER_RICH_UI_SEED";

    public const int DefaultWalks = 5;
    public const int DefaultSteps = 30;

    /// <summary>Why the suite is skipped, or null when it was asked for.</summary>
    public static string? SkipReason { get; } =
        Environment.GetEnvironmentVariable(EnabledVariable) == "1"
            ? null
            : $"The rich UI suite runs only on demand. Set the environment variable {EnabledVariable} to 1,"
              + " then run: dotnet test src/StateMaker.UITests --filter \"Suite=RichStories\"";

    /// <summary>
    /// Reads the settings. Throws <see cref="InvalidOperationException"/> if one is not valid, so
    /// that a mistake stops the tests instead of being replaced by a default.
    /// </summary>
    public static RichSuiteSettings Read(Func<string, string?> getVariable)
    {
        ArgumentNullException.ThrowIfNull(getVariable);

        return new RichSuiteSettings(
            ReadNumber(WalksVariable, 1) ?? DefaultWalks,
            ReadNumber(StepsVariable, 1) ?? DefaultSteps,
            ReadNumber(SeedVariable, 0));

        int? ReadNumber(string name, int lowest)
        {
            var text = getVariable(name);
            // On Windows, a variable cannot be set to an empty text; elsewhere, that means not set.
            if (string.IsNullOrEmpty(text))
                return null;
            if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) && number >= lowest)
                return number;
            throw new InvalidOperationException($"The environment variable {name} is '{text}'."
                + $" It must be a whole number from {lowest} to {int.MaxValue}, or not set.");
        }
    }

    /// <summary>Returns the PowerShell lines that run a test again, with the same choices if it has a seed.</summary>
    public string GetReplayCommand(string testName, int? seed)
    {
        var lines = new List<string> { $"$env:{EnabledVariable} = \"1\"" };
        if (seed is not null)
        {
            lines.Add($"$env:{SeedVariable} = \"{seed}\"");
            // The number of steps decides where the walk ends.
            if (Steps != DefaultSteps)
                lines.Add($"$env:{StepsVariable} = \"{Steps}\"");
        }
        lines.Add($"dotnet test src/StateMaker.UITests --filter \"FullyQualifiedName~{testName}\"");
        return string.Join(Environment.NewLine, lines);
    }

    public static RichSuiteSettings FromEnvironment() => Read(Environment.GetEnvironmentVariable);
}
