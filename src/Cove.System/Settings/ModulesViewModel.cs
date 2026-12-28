using Cove.Core.Contracts;
using Cove.Core.Modules;
using Cove.Core.Settings;

namespace Cove.SystemModules.Settings;

/// <summary>
/// The Modules page (card S-08). It only saves the switches; the module loader follows them and turns
/// modules on and off. Use it on the UI thread, and dispose it when the window closes.
/// </summary>
public sealed class ModulesViewModel : IDisposable
{
    private readonly ISettingsStore _settings;
    private readonly IDisposable _failures;

    /// <param name="modules">Every module Cove has.</param>
    /// <param name="settings">Where the switches are saved.</param>
    /// <param name="stateOf">Whether a module is off, on or failed, by id.</param>
    /// <param name="bus">Where module failures are reported.</param>
    public ModulesViewModel(
        IReadOnlyList<IModule> modules,
        ISettingsStore settings,
        Func<string, ModuleState> stateOf,
        IEventBus bus)
    {
        ArgumentNullException.ThrowIfNull(modules);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(stateOf);
        ArgumentNullException.ThrowIfNull(bus);
        _settings = settings;

        var switches = settings.Get<ModuleSwitches>(ModuleSwitches.SectionId);
        Modules = modules
            .Select(module => new ModuleCard(
                module.Id,
                module.DisplayName,
                module.Description,
                switches.Enabled.TryGetValue(module.Id, out var on) ? on : module.EnabledByDefault,
                Save)
            {
                HasFailed = stateOf(module.Id) == ModuleState.Failed,
            })
            .ToList();

        _failures = bus.Subscribe(CoveEventTypes.ModuleFailed, OnModuleFailed);
    }

    public IReadOnlyList<ModuleCard> Modules { get; }

    public void Dispose() => _failures.Dispose();

    // Read and written each time, so a switch changed elsewhere isn't undone.
    private void Save(string moduleId, bool isOn)
    {
        var switches = _settings.Get<ModuleSwitches>(ModuleSwitches.SectionId);
        switches.Enabled[moduleId] = isOn;
        _settings.Save(ModuleSwitches.SectionId, switches);
    }

    private void OnModuleFailed(CoveEvent coveEvent)
    {
        if (Modules.FirstOrDefault(card => card.Id == coveEvent.GetData<string>()) is { } card)
        {
            card.HasFailed = true;
        }
    }
}
