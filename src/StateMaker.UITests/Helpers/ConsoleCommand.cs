namespace StateMaker.UITests.Helpers;

/// <summary>What a command of <c>statemaker.console</c> returned and printed.</summary>
public sealed record ConsoleResult(int ExitCode, string Output, string Errors);

/// <summary>Runs <c>statemaker.console</c>, to show that it can use files that the viewer saved.</summary>
public static class ConsoleCommand
{
    public static ConsoleResult Run(params string[] arguments)
    {
        using var output = new StringWriter();
        using var errors = new StringWriter();
        var exitCode = StateMaker.Console.Program.Run(arguments, output, errors);
        return new ConsoleResult(exitCode, output.ToString(), errors.ToString());
    }
}
