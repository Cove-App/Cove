using System.Windows.Input;
using Cove.SystemModules.Settings;
using Cove.SystemModules.Shortcuts;
using Cove.Tests.Files.Jobs;
using Cove.Tests.SystemModules.Shortcuts;

namespace Cove.Tests.SystemModules.Settings;

public sealed class ShortcutsViewModelTests : IDisposable
{
    private const ModifierKeys CtrlAlt = ModifierKeys.Control | ModifierKeys.Alt;

    private readonly RecordingEventBus _bus = new();
    private readonly FakeHotKeyRegistrar _registrar = new();
    private readonly InMemorySettingsStore _settings;
    private readonly ShortcutService _service;
    private readonly ShortcutsViewModel _model;

    public ShortcutsViewModelTests()
    {
        _settings = new InMemorySettingsStore(_bus);
        _service = new ShortcutService(_registrar, _settings, _bus);

        // Two built shortcuts, as if Files and Now Playing were there.
        _service.Register("files", "Ctrl+Alt+D", () => { });
        _service.Register("media", "Ctrl+Alt+M", () => { });
        _model = new ShortcutsViewModel(_service, _settings, _bus);
    }

    public void Dispose()
    {
        _model.Dispose();
        _service.Dispose();
    }

    [Fact]
    public void ListsAllSeven_AndOnlyTheRegisteredOnesAreBuilt()
    {
        Assert.Equal(DefaultShortcuts.ByName.Keys.Order(), _model.Rows.Select(row => row.Name).Order());
        Assert.Equal(new[] { "files", "media" }, _model.Rows.Where(row => row.IsBuilt).Select(row => row.Name));
        Assert.Equal("Ctrl+Alt+D", Row("files").Keys);
        Assert.True(Row("files").IsOn);
    }

    [Fact]
    public void RecordingNewKeys_PausesShortcuts_AndTheNewOnesWorkAtOnce()
    {
        Row("files").RecordCommand.Execute(null);
        Assert.Empty(_registrar.Registered);

        _model.Press(CtrlAlt, Key.F);

        Assert.False(_model.IsRecording);
        Assert.Equal("Ctrl+Alt+F", Row("files").Keys);
        Assert.True(_registrar.Press("Ctrl+Alt+F"));
        Assert.False(_registrar.Press("Ctrl+Alt+D"));
    }

    [Fact]
    public void Cancelling_KeepsTheOldKeys()
    {
        Row("files").RecordCommand.Execute(null);

        _model.CancelRecording();

        Assert.Equal("Ctrl+Alt+D", Row("files").Keys);
        Assert.True(_registrar.Press("Ctrl+Alt+D"));
    }

    [Theory]
    [InlineData(ModifierKeys.Control | ModifierKeys.Alt, Key.M, "Media and Mixer already uses Ctrl+Alt+M.")]
    [InlineData(ModifierKeys.Control | ModifierKeys.Alt, Key.T, "Timer already uses Ctrl+Alt+T.")] // not built yet
    [InlineData(ModifierKeys.Shift, Key.F, "Use Ctrl, Alt or Win with another key.")]
    public void KeysThatCannotBeUsed_AreRefused_AndRecordingGoesOn(ModifierKeys modifiers, Key key, string message)
    {
        Row("files").RecordCommand.Execute(null);

        _model.Press(modifiers, key);

        Assert.True(_model.IsRecording);
        Assert.Equal(message, Row("files").Message);
        Assert.Equal("Ctrl+Alt+D", Row("files").Keys);
    }

    [Fact]
    public void Reset_GoesBackToTheDefault_UnlessAnotherShortcutNowUsesIt()
    {
        Record("files", Key.F);
        Record("media", Key.D);

        Row("files").ResetCommand.Execute(null);
        Assert.Equal("Media and Mixer already uses Ctrl+Alt+D.", Row("files").Message);
        Assert.Equal("Ctrl+Alt+F", Row("files").Keys);

        Row("media").ResetCommand.Execute(null);
        Row("files").ResetCommand.Execute(null);
        Assert.Equal("Ctrl+Alt+D", Row("files").Keys);
    }

    [Fact]
    public void SwitchingOff_ReleasesTheKeys_AndKeepsThem()
    {
        Row("files").IsOn = false;

        Assert.False(_registrar.Press("Ctrl+Alt+D"));
        Assert.Equal("Ctrl+Alt+D", Row("files").Keys);
        Assert.Contains("files", _settings.Get<ShortcutSettings>(ShortcutSettings.SectionId).Disabled);

        Row("files").IsOn = true;
        Assert.True(_registrar.Press("Ctrl+Alt+D"));
    }

    [Fact]
    public void KeysWindowsRefuses_AreFlagged_UntilFreeOnesArePicked()
    {
        _registrar.TakenByOtherApps.Add(KeyCombination.Parse("Ctrl+Alt+F"));

        Record("files", Key.F);
        Assert.Equal("Another app is using these keys.", Row("files").Message);

        Record("files", Key.G);
        Assert.Null(Row("files").Message);
    }

    [Fact]
    public void ClosingWhileRecording_BringsTheShortcutsBack()
    {
        Row("files").RecordCommand.Execute(null);

        _model.Dispose();

        Assert.Equal(2, _registrar.Registered.Count);
    }

    private ShortcutRow Row(string name) => _model.Rows.Single(row => row.Name == name);

    private void Record(string name, Key key)
    {
        Row(name).RecordCommand.Execute(null);
        _model.Press(CtrlAlt, key);
    }
}
