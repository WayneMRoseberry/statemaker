using StateMaker.UITests.PageObjects;

namespace StateMaker.UITests.Helpers.Walks;

/// <summary>Walks flowchart C5: saves in every format, cancels, and opens saved machines again.</summary>
public sealed class SaveGuide : WalkGuide
{
    private const int DefaultScale = 2;
    private const int HidesAllOneIn = 4;
    private static readonly int[] Scales = [1, 2, 3];

    // Whether the walk is hiding all states, to see that nothing can be saved then. It takes two
    // particular steps, which would almost never follow each other by chance.
    private bool _isHidingAll;

    private SaveFormat _format;
    private int _scale;
    private int _largestScale;
    private JsonScope _scope;
    private SavedFile? _saved;

    public SaveGuide(IWalkTools tools) : base(tools)
    {
    }

    public override Flowchart Flowchart => Flowcharts.Save;

    private bool HasVisibleStates => FilterGuide.HasVisibleStates(Session);

    private bool IsJpgTooLarge => _format == SaveFormat.Jpg && IsTooLarge(_scale) == true;

    public override bool IsPossible(FlowchartArrow arrow)
    {
        ArgumentNullException.ThrowIfNull(arrow);
        return (arrow.From, arrow.To) switch
        {
            ("A1", "A2") => !_isHidingAll,
            ("D2", "C1") => !HasVisibleStates,
            ("D2", "A6") => HasVisibleStates,
            ("D2", "A3") => HasVisibleStates && FindScales(Scales[^1]).Count > 0,
            ("D2", "A5") => HasVisibleStates && IsTooLarge(DefaultScale) is not null,
            ("D3", "A6") => !Session.IsFilterActive,
            ("D3", _) => Session.IsFilterActive,
            ("D4", "C2") => IsJpgTooLarge,
            ("D4", _) => !IsJpgTooLarge,
            ("C2", "A3") => FindScales(_scale - 1).Count > 0,
            ("D5", "C3") => _saved is null,
            ("D5", _) => _saved is not null,
            // Only a machine can be opened in the viewer. The oracles read the other files.
            ("C4", "A7") => _format == SaveFormat.Json && Tools.Files.MayUse(ReadSaved().IsLarge),
            _ => true,
        };
    }

    public override void OnTaken(FlowchartArrow arrow)
    {
        switch (arrow?.From, arrow?.To)
        {
            case ("D2", "A6"):
                _format = SaveFormat.Mermaid;
                break;
            case ("D2", "A3") or ("D2", "A5"):
                (_format, _scale, _largestScale) = (SaveFormat.Jpg, DefaultScale, Scales[^1]);
                break;
            case ("D1", "D3"):
                (_format, _scope) = (SaveFormat.Json, JsonScope.Full);
                break;
            case ("C2", "A3"):
                _largestScale = _scale - 1;
                break;
        }
    }

    protected override Func<Task>? GetAction(string nodeId) => nodeId switch
    {
        "A1" => PrepareAsync,
        "A2" => Tools.Save.OpenMenuAsync,
        "A3" => SelectScaleAsync,
        "A4" => SelectScopeAsync,
        "A5" => ChooseSaveAsync,
        "A6" => AnswerAsync,
        "A7" => OpenSavedAsync,
        _ => null,
    };

    protected override Func<Task>? GetArrowAction(FlowchartArrow arrow) => (arrow?.From, arrow?.To) switch
    {
        ("D2", "A3") or ("D2", "A5") => Tools.Save.OpenJpgDialogAsync,
        ("D3", "A4") or ("D3", "A5") => Tools.Save.OpenJsonDialogAsync,
        ("C1", "D6") => Tools.Viewer.CloseDialogAsync,
        ("C2", "D6") => Tools.Save.CloseJpgDialogAsync,
        _ => null,
    };

    private async Task PrepareAsync()
    {
        _isHidingAll |= HasVisibleStates && Tools.Random.Next(HidesAllOneIn) == 0;
        if (_isHidingAll)
            await SideSteps.HideAllStatesAsync();
        else
            await SideSteps.DoOneOfAsync(SideSteps.FilterAsync, SideSteps.MoveViewAsync);
        _isHidingAll &= HasVisibleStates;
    }

    private Task SelectScaleAsync()
    {
        var scales = FindScales(_largestScale);
        _scale = scales[Tools.Random.Next(scales.Count)];
        return Tools.Save.SelectScaleAsync(_scale);
    }

    private Task SelectScopeAsync()
    {
        _scope = HasVisibleStates && Tools.Random.Next(2) == 0 ? JsonScope.Visible : JsonScope.Full;
        return Tools.Save.SelectScopeAsync(_scope);
    }

    // Playwright gets the file, or the stand-in for the dialog its answer, from the click itself.
    // So when the viewer accepts the choice, the click is done together with the answer, at A6.
    private Task ChooseSaveAsync() => IsJpgTooLarge
        ? Tools.Save.SaveTooLargeJpgAsync()
        : Tools.Steps.DoAsync("Decide to save, which is clicked with the answer to the save dialog", UserAction.SaveMenu,
            () => Task.CompletedTask);

    private async Task AnswerAsync()
    {
        var cancels = Tools.Random.Next(3) == 0;
        var attempt = new SaveAttempt(_format, _scale, _scope);
        _saved = null;
        if (cancels)
            await Tools.Save.CancelInMenuAsync(attempt, hasDialog: HasDialog);
        else
            _saved = await Tools.Save.SaveInMenuAsync(attempt, hasDialog: HasDialog);
    }

    private bool HasDialog => _format == SaveFormat.Jpg || _format == SaveFormat.Json && Session.IsFilterActive;

    private Task OpenSavedAsync()
    {
        var machine = ReadSaved();
        Tools.Files.Use(machine.IsLarge);
        return Tools.Viewer.LoadMachineAsync(machine);
    }

    private MachineFile ReadSaved() => MachineFile.FromFile(_saved!.FullPath);

    // Only scales for which it is clear what the viewer must do.
    private List<int> FindScales(int largest) => Scales.Where(s => s <= largest && IsTooLarge(s) is not null).ToList();

    private bool? IsTooLarge(int scale) => JpgSize.IsTooLarge(Tools.Page!.Drawn, scale);
}
