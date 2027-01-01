using StateMaker.Viewer.Editing;

namespace StateMaker.Viewer;

/// <summary>
/// The endpoints for editing. An edit returns the whole graph. A refused one returns status 400
/// with its errors and changes nothing. The checks and the endpoints for expressions never
/// change anything and are not logged, because the page uses them while the user types.
/// </summary>
internal static class EditingEndpoints
{
    public static void Map(WebApplication app, ViewerSession session, ILogger logger)
    {
        app.MapPost("/api/build-file/new", () =>
        {
            session.CreateBuildFile();
            ViewerLog.BuildFileCreated(logger, session.BuildFileName);
            return session.GetGraph();
        });

        MapRules(app, session, logger);
        MapVariables(app, session, logger);

        app.MapPost("/api/build-file/configuration", (ConfigurationModel request) =>
            Edit(session, logger, "change configuration",
                () => session.EditBuildFile(d => d.ChangeConfiguration(request))));

        app.MapPost("/api/expressions/read", (ReadExpressionRequest request) =>
            request.Text is { } text ? Results.Ok(Read(text)) : Missing(logger, "read expression", "a text"));
        app.MapPost("/api/expressions/write", (WriteExpressionRequest request) =>
            request.Condition is { } condition
                ? Check(() => new ExpressionResponse(ExpressionWriter.WriteCondition(condition),
                    ExpressionDescriber.DescribeCondition(condition), condition, null))
                : Missing(logger, "write expression", "a condition"));
    }

    private static void MapRules(WebApplication app, ViewerSession session, ILogger logger)
    {
        app.MapPost("/api/build-file/rules/add", (EditRuleRequest request) =>
            request.Rule is { } rule
                ? Edit(session, logger, "add rule", () => session.AddRule(rule, request.NewVariables))
                : Missing(logger, "add rule", "a rule"));
        app.MapPost("/api/build-file/rules/change", (EditRuleRequest request) =>
            request is { Position: { } position, Rule: { } rule }
                ? Edit(session, logger, "change rule", () => session.ChangeRule(position, rule, request.NewVariables))
                : Missing(logger, "change rule", "a position and a rule"));
        app.MapPost("/api/build-file/rules/duplicate", (RulePositionRequest request) =>
            request.Position is { } position
                ? Edit(session, logger, "duplicate rule", () => session.EditBuildFile(d => d.DuplicateRule(position)))
                : Missing(logger, "duplicate rule", "a position"));
        app.MapPost("/api/build-file/rules/move", (RulePositionRequest request) =>
            request is { Position: { } position, NewPosition: { } newPosition }
                ? Edit(session, logger, "move rule", () => session.EditBuildFile(d => d.MoveRule(position, newPosition)))
                : Missing(logger, "move rule", "a position and a new position"));
        app.MapPost("/api/build-file/rules/delete", (RulePositionRequest request) =>
            request.Position is { } position
                ? Edit(session, logger, "delete rule", () => session.EditBuildFile(d => d.DeleteRule(position)))
                : Missing(logger, "delete rule", "a position"));
        app.MapPost("/api/build-file/rules/check", (EditRuleRequest request) =>
            request.Rule is { } rule
                ? Check(() => new CheckResponse(
                    session.GetBuildDocument().CheckRule(request.Position, rule, request.NewVariables)))
                : Missing(logger, "check rule", "a rule"));
    }

    private static void MapVariables(WebApplication app, ViewerSession session, ILogger logger)
    {
        app.MapPost("/api/build-file/variables/add", (EditVariableRequest request) =>
            Edit(session, logger, "add variable",
                () => session.EditBuildFile(d => d.AddVariable(request.Name, request.Value))));
        app.MapPost("/api/build-file/variables/change", (EditVariableRequest request) =>
            request.Name is { } name
                ? Edit(session, logger, "change variable",
                    () => session.EditBuildFile(d => d.ChangeVariable(name, request.Value)))
                : Missing(logger, "change variable", "a name"));
        app.MapPost("/api/build-file/variables/rename", (EditVariableRequest request) =>
            request.Name is { } name
                ? Edit(session, logger, "rename variable",
                    () => session.EditBuildFile(d => d.RenameVariable(name, request.NewName)))
                : Missing(logger, "rename variable", "a name"));
        app.MapPost("/api/build-file/variables/delete", (EditVariableRequest request) =>
            request.Name is { } name
                ? Edit(session, logger, "delete variable",
                    () => session.EditBuildFile(d => d.DeleteVariable(name)))
                : Missing(logger, "delete variable", "a name"));
        app.MapPost("/api/build-file/variables/check", (EditVariableRequest request) =>
            Check(() => CheckVariable(session.GetBuildDocument(), request)));
    }

    private static IResult Edit(ViewerSession session, ILogger logger, string operation, Action edit)
    {
        try
        {
            edit();
        }
        catch (EditException ex)
        {
            ViewerLog.EditRefused(logger, operation, session.BuildFileName, ex.Errors.Count);
            return Results.BadRequest(new ErrorResponse(ex.Message, ex.Errors));
        }
        catch (BuildFileLoadException ex)
        {
            ViewerLog.EditRefused(logger, operation, session.BuildFileName, 1);
            return Results.BadRequest(new ErrorResponse(ex.Message));
        }

        var graph = session.GetGraph();
        ViewerLog.BuildFileEdited(logger, graph.BuildFile?.FileName, operation,
            graph.BuildFile?.Rules.Count ?? 0, graph.BuildFile?.InitialState.Count ?? 0);
        return Results.Ok(graph);
    }

    private static IResult Check<T>(Func<T> check)
    {
        try
        {
            return Results.Ok(check());
        }
        catch (EditException ex)
        {
            return Results.BadRequest(new ErrorResponse(ex.Message, ex.Errors));
        }
    }

    // A variable without a starting value has no value to check.
    private static CheckResponse CheckVariable(BuildDocument document, EditVariableRequest request)
    {
        if (request.Value is not null)
            document.AddVariable(request.Name, request.Value);
        return new CheckResponse(document.CheckNewName(request.Name) is { } warning
            ? [new EditError(warning, "name")]
            : []);
    }

    private static ExpressionResponse Read(string text)
    {
        var (condition, reason) = ExpressionReader.ReadCondition(text);
        return new ExpressionResponse(text, ExpressionDescriber.DescribeCondition(condition), condition, reason);
    }

    private static IResult Missing(ILogger logger, string operation, string parts) =>
        Program.Refuse(logger, operation, $"The request must include {parts}.");
}
