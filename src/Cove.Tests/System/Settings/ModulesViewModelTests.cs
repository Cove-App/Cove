using Cove.Core.Contracts;
using Cove.Core.Modules;
using Cove.Core.Settings;
using Cove.SystemModules.Settings;
using Cove.Tests.Files.Jobs;
using Cove.Tests.SystemModules.Shortcuts;

namespace Cove.Tests.SystemModules.Settings;

public sealed class ModulesViewModelTests
{
    private readonly RecordingEventBus _bus = new();
    private readonly InMemorySettingsStore _settings;

    public ModulesViewModelTests()
    {
        _settings = new InMemorySettingsStore(_bus);
    }

    [Fact]
    public void EveryModuleHasACard_OnByDefault()
    {
        using var model = NewModel(ModuleState.On);

        var card = Assert.Single(model.Modules);
        Assert.Equal(("media", "Now Playing", "Shows what's playing."), (card.Id, card.Name, card.Description));
        Assert.True(card.IsOn);
        Assert.False(card.HasFailed);
    }

    [Fact]
    public void SwitchingOff_IsSaved_AndShownNextTime()
    {
        using (var model = NewModel(ModuleState.On))
        {
            model.Modules[0].IsOn = false;
        }

        Assert.False(_settings.Get<ModuleSwitches>(ModuleSwitches.SectionId).Enabled["media"]);
        using var reopened = NewModel(ModuleState.Off);
        Assert.False(reopened.Modules[0].IsOn);
    }

    [Fact]
    public void AFailedModule_SaysSo_UntilItsSwitchChanges()
    {
        using var model = NewModel(ModuleState.On);

        _bus.Publish(new CoveEvent(CoveEventTypes.ModuleFailed, "core", AlertPriority.JobFailed, "It stopped.", "media"));
        Assert.True(model.Modules[0].HasFailed);

        model.Modules[0].IsOn = false;
        Assert.False(model.Modules[0].HasFailed);
    }

    private ModulesViewModel NewModel(ModuleState state) => new([new FakeModule()], _settings, _ => state, _bus);

    private sealed class FakeModule : IModule
    {
        public string Id => "media";

        public string DisplayName => "Now Playing";

        public string Description => "Shows what's playing.";

        public Task EnableAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task DisableAsync() => Task.CompletedTask;
    }
}
