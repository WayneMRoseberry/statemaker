using System.Text;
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

        app.MapGet("/api/build-file/json", () =>
            Run(logger, "create build file", () => session.BuildFileName, () =>
                JsonFile(session.BuildFileName, session.CreateBuildFileJson())));
        app.MapPost("/api/build-file/saved", (LoadFileRequest request) =>
            RecordSave(session, logger, "record saved build file", () => session.BuildFileName, request,
                file => session.RecordBuildFileSave(file.FileName, file.Content),
                graph => ViewerLog.BuildFileSaved(logger, graph.BuildFile?.FileName, graph.BuildFile?.Rules.Count ?? 0)));

        MapRules(app, session, logger);
        MapVariables(app, session, logger);
        MapFilters(app, session, logger);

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
        app.MapPost("/api/expressions/write-variable-as-text", (VariableAsTextRequest request) =>
            request is { Text: { } text, Name: { } name }
                ? Check(() => new VariableAsTextResponse(ExpressionReader.WriteVariableAsText(text, name)))
                : Missing(logger, "write variable as text", "a text and a name"));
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
                    () => session.EditBuildFile(d => request.NewName is null
                        ? d.ChangeVariable(name, request.Value)
                        : d.EditVariable(name, request.NewName, request.Value)))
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

    private static void MapFilters(WebApplication app, ViewerSession session, ILogger logger)
    {
        app.MapPost("/api/filter/apply", (EditFilterRequest request) => ApplyFilter(session, logger, request));
        app.MapPost("/api/filter/check", (EditFilterRequest request) =>
            request.Rules is { } rules
                ? Check(() => new CheckResponse(session.CheckFilter(request.IsNew, rules)))
                : Missing(logger, "check filter", "rules"));
        app.MapPost("/api/filter/json", (EditFilterRequest request) =>
            request.Rules is { } rules
                ? Run(logger, "create filter file", () => FilterName(session, request), () =>
                {
                    var (fileName, content) = session.CreateFilterJson(request.IsNew, rules);
                    ViewerLog.FilterFileCreated(logger, fileName, rules.Count);
                    return JsonFile(fileName, content);
                })
                : Missing(logger, "create filter file", "rules"));
        app.MapPost("/api/filter/saved", (LoadFileRequest request) =>
            RecordSave(session, logger, "record saved filter", () => session.FilterFileName, request,
                session.RecordFilterSave,
                graph => ViewerLog.FilterSaved(logger, graph.FilterFileName, graph.FilterRules?.Count ?? 0)));
        app.MapPost("/api/filter/keep", (KeepFilterRequest request) =>
        {
            if (request.Keep is not { } keep)
                return Missing(logger, "change filter setting", "whether to keep the filter");
            session.KeepFilter = keep;
            ViewerLog.KeepFilterSet(logger, keep);
            return Results.Ok(session.GetGraph());
        });
    }

    private static IResult ApplyFilter(ViewerSession session, ILogger logger, EditFilterRequest request)
    {
        const string Operation = "apply filter";
        if (request.Rules is not { } rules)
            return Missing(logger, Operation, "rules");

        var saved = ToSavedFile(request.Saved);
        if (request.Saved is not null && saved is null)
            return Missing(logger, Operation, SavedFileParts);

        ViewMode? mode = null;
        if (request.Mode is not null)
        {
            if (!Enum.TryParse<ViewMode>(request.Mode, out var parsed) || !Enum.IsDefined(parsed))
                return Program.Refuse(logger, Operation, $"Unknown display mode '{request.Mode}'.");
            mode = parsed;
        }

        return Run(logger, Operation, () => FilterName(session, request), () =>
        {
            session.ApplyFilter(request.IsNew, rules, mode, saved);
            var graph = session.GetGraph();
            ViewerLog.FilterApplied(logger, graph.FilterFileName, rules.Count, graph.Mode);
            return Results.Ok(graph);
        });
    }

    private static string? FilterName(ViewerSession session, EditFilterRequest request) =>
        request.IsNew ? ViewerSession.NewFilterFileName : session.FilterFileName;

    private const string SavedFileParts = "a file name and its content";

    private static SavedContent? ToSavedFile(LoadFileRequest? request) =>
        request is { FileName: { Length: > 0 } fileName, Content: { } content } ? new SavedContent(fileName, content) : null;

    private static IResult RecordSave(ViewerSession session, ILogger logger, string operation, Func<string?> getFileName,
        LoadFileRequest request, Action<SavedContent> record, Action<GraphDto> logSaved) =>
        ToSavedFile(request) is not { } file
            ? Missing(logger, operation, SavedFileParts)
            : Run(logger, operation, getFileName, () =>
            {
                record(file);
                var graph = session.GetGraph();
                logSaved(graph);
                return Results.Ok(graph);
            });

    private static IResult JsonFile(string? fileName, string content) =>
        Results.File(Encoding.UTF8.GetBytes(content), "application/json; charset=utf-8", fileName);

    private static IResult Edit(ViewerSession session, ILogger logger, string operation, Action edit) =>
        Run(logger, operation, () => session.BuildFileName, () =>
        {
            edit();
            var graph = session.GetGraph();
            ViewerLog.BuildFileEdited(logger, graph.BuildFile?.FileName, operation,
                graph.BuildFile?.Rules.Count ?? 0, graph.BuildFile?.InitialState.Count ?? 0);
            return Results.Ok(graph);
        });

    private static IResult Run(ILogger logger, string operation, Func<string?> getFileName, Func<IResult> run)
    {
        try
        {
            return run();
        }
        catch (EditException ex)
        {
            ViewerLog.EditRefused(logger, operation, getFileName(), ex.Errors.Count);
            return Results.BadRequest(new ErrorResponse(ex.Message, ex.Errors));
        }
        catch (BuildFileLoadException ex)
        {
            ViewerLog.EditRefused(logger, operation, getFileName(), 1);
            return Results.BadRequest(new ErrorResponse(ex.Message));
        }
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
