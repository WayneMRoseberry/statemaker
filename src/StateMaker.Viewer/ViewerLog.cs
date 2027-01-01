namespace StateMaker.Viewer;

// The StateMaker library has a LogLevel of its own.
using LogLevel = Microsoft.Extensions.Logging.LogLevel;

/// <summary>
/// Everything the viewer logs. Something a user can cause, such as a bad file, is a Warning;
/// only a fault in the viewer is an Error. Entries never have file contents or variable values,
/// except where the reason for a refusal quotes a part of the file, as the page does too.
/// </summary>
internal static partial class ViewerLog
{
    public const string Category = "StateMaker.Viewer";

    [LoggerMessage(1, LogLevel.Information, "Loaded machine '{FileName}' with {StateCount} states.")]
    public static partial void MachineLoaded(ILogger logger, string? fileName, int stateCount);

    [LoggerMessage(2, LogLevel.Information, "Loaded build file '{FileName}' with {RuleCount} rules.")]
    public static partial void BuildFileLoaded(ILogger logger, string? fileName, int ruleCount);

    [LoggerMessage(3, LogLevel.Information, "Loaded filter '{FileName}' with {RuleCount} rules.")]
    public static partial void FilterLoaded(ILogger logger, string? fileName, int ruleCount);

    [LoggerMessage(4, LogLevel.Information, "Built '{FileName}' in {DurationMs} ms: {StateCount} states,"
        + " {TransitionCount} transitions. Limits reached: {LimitsReached}")]
    public static partial void BuildFinished(ILogger logger, string? fileName, long durationMs, int stateCount,
        int transitionCount, string limitsReached);

    [LoggerMessage(5, LogLevel.Information, "View set to {View}.")]
    public static partial void ViewSet(ILogger logger, ViewerView view);

    [LoggerMessage(6, LogLevel.Information, "Display mode set to {Mode}.")]
    public static partial void ModeSet(ILogger logger, ViewMode mode);

    [LoggerMessage(7, LogLevel.Information, "Filter cleared. Display mode set to {Mode}.")]
    public static partial void FilterCleared(ILogger logger, ViewMode mode);

    [LoggerMessage(8, LogLevel.Information, "Created {Format} file '{FileName}' with {StateCount} states.")]
    public static partial void FileCreated(ILogger logger, string format, string fileName, int stateCount);

    [LoggerMessage(9, LogLevel.Warning, "Refused: {Operation} '{FileName}'. {Reason}")]
    public static partial void FileRefused(ILogger logger, string operation, string? fileName, string reason);

    [LoggerMessage(10, LogLevel.Warning, "Refused: {Operation}. {Reason}")]
    public static partial void RequestRefused(ILogger logger, string operation, string reason);

    [LoggerMessage(11, LogLevel.Error, "Unexpected error in {Operation}.")]
    public static partial void UnexpectedError(ILogger logger, Exception exception, string operation);

    [LoggerMessage(12, LogLevel.Information, "Created build file '{FileName}'.")]
    public static partial void BuildFileCreated(ILogger logger, string? fileName);

    [LoggerMessage(13, LogLevel.Information, "Edited build file '{FileName}': {Edit}. It has {RuleCount} rules"
        + " and {VariableCount} variables.")]
    public static partial void BuildFileEdited(ILogger logger, string? fileName, string edit, int ruleCount,
        int variableCount);

    // Without the reasons, because they quote what the user typed.
    [LoggerMessage(14, LogLevel.Warning, "Refused: {Operation} in '{FileName}'. Problems found: {ProblemCount}.")]
    public static partial void EditRefused(ILogger logger, string operation, string? fileName, int problemCount);

    [LoggerMessage(15, LogLevel.Information, "Applied edited filter '{FileName}' with {RuleCount} rules."
        + " Display mode set to {Mode}.")]
    public static partial void FilterApplied(ILogger logger, string? fileName, int ruleCount, string mode);

    [LoggerMessage(16, LogLevel.Information, "Created filter file '{FileName}' with {RuleCount} rules.")]
    public static partial void FilterFileCreated(ILogger logger, string fileName, int ruleCount);

    [LoggerMessage(17, LogLevel.Information, "Keep the filter after a build: {Keep}.")]
    public static partial void KeepFilterSet(ILogger logger, bool keep);

    [LoggerMessage(18, LogLevel.Warning, "The filter '{FileName}' was kept after the build, but does not work on the"
        + " new machine.")]
    public static partial void KeptFilterNotApplied(ILogger logger, string? fileName);

    [LoggerMessage(19, LogLevel.Information, "Saved build file '{FileName}' with {RuleCount} rules.")]
    public static partial void BuildFileSaved(ILogger logger, string? fileName, int ruleCount);

    [LoggerMessage(20, LogLevel.Information, "Saved filter '{FileName}' with {RuleCount} rules.")]
    public static partial void FilterSaved(ILogger logger, string? fileName, int ruleCount);
}
