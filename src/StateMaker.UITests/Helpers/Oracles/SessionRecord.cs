using StateMaker.Viewer;

namespace StateMaker.UITests.Helpers.Oracles;

/// <summary>
/// What should be loaded and shown after the actions so far. It is worked out from the actions
/// and the facts about the test files, and not from the page. The one exception is a machine
/// that was built: what it contains is read from the server once, right after the build.
/// </summary>
public sealed record SessionRecord
{
    public static SessionRecord Empty { get; } = new();

    public BuildFileData? BuildFile { get; private init; }

    /// <summary>The name of the machine, or null when there is no machine.</summary>
    public string? MachineName { get; private init; }

    /// <summary>What the machine contains. Null when there is none, or when it was built just now.</summary>
    public MachineContent? Machine { get; private init; }

    /// <summary>The file the machine was loaded from. Null when it was built.</summary>
    public MachineFile? MachineFile { get; private init; }

    public FilterFileData? Filter { get; private init; }

    public ViewMode Mode { get; private init; } = ViewMode.ShowAll;

    public ViewerView View { get; private init; } = ViewerView.Machine;

    /// <summary>
    /// Whether the last step used a file that the viewer must refuse, or a build that must fail.
    /// After a start with such a file, this stays true when the page is opened, which shows the error.
    /// </summary>
    public bool MustBeRefused { get; private init; }

    /// <summary>The last file that had to be refused. Its error message can still be on the page.</summary>
    public string? RefusedFilePath { get; private init; }

    public bool HasMachine => MachineName is not null;

    public bool IsBuilt => HasMachine && BuildFile is not null;

    public bool IsFilterActive => Filter is not null && Mode != ViewMode.ShowAll;

    /// <summary>The files that are loaded, and the last one that was refused.</summary>
    public IEnumerable<string> FilePaths =>
        new[] { BuildFile?.FullPath, MachineFile?.FullPath, Filter?.FullPath, RefusedFilePath }.OfType<string>();

    public SessionRecord After(UserAction action)
    {
        ArgumentNullException.ThrowIfNull(action);

        var accepted = this with { MustBeRefused = false };
        return action.Kind switch
        {
            UserActionKind.Start => action.Machine is null ? Empty : Empty.AfterLoading(action.Machine),
            UserActionKind.Open => this,
            UserActionKind.LoadMachine => AfterLoading(action.Machine!),
            UserActionKind.LoadBuildFile => action.BuildFile!.IsValid
                ? new SessionRecord { BuildFile = action.BuildFile, View = ViewerView.Rules, RefusedFilePath = RefusedFilePath }
                : Refused(action.BuildFile.FullPath),
            UserActionKind.Build => BuildFile?.CanBeBuilt == true
                ? new SessionRecord
                {
                    BuildFile = BuildFile,
                    MachineName = Path.GetFileNameWithoutExtension(BuildFile.FileName) + "-machine.json",
                    RefusedFilePath = RefusedFilePath,
                }
                : Refused(BuildFile?.FullPath),
            UserActionKind.ShowRules => accepted with { View = ViewerView.Rules },
            UserActionKind.ShowMachine => accepted with { View = ViewerView.Machine },
            UserActionKind.LoadFilter => Machine is not null && action.Filter!.FindMatches(Machine) is not null
                // The first filter emphasizes its matches; another one keeps the mode.
                ? accepted with { Filter = action.Filter, Mode = Filter is null ? ViewMode.Emphasize : Mode }
                : Refused(action.Filter!.FullPath),
            UserActionKind.SetMode => accepted with { Mode = action.Mode },
            UserActionKind.ClearFilter => accepted with { Filter = null, Mode = ViewMode.ShowAll },
            _ => accepted,
        };
    }

    /// <summary>Fills in the content of a machine that was built.</summary>
    public SessionRecord WithBuiltMachine(MachineContent? machine) => this with { Machine = machine };

    private SessionRecord AfterLoading(MachineFile file) => file.IsValid
        ? new SessionRecord
        {
            MachineName = file.FileName,
            Machine = file.Content,
            MachineFile = file,
            RefusedFilePath = RefusedFilePath,
        }
        : Refused(file.FullPath);

    private SessionRecord Refused(string? path) => this with { MustBeRefused = true, RefusedFilePath = path };
}
