using CommunityToolkit.Mvvm.ComponentModel;

namespace Cove.SystemModules.Settings;

/// <summary>One module on the Modules page: its name, what it does and its switch.</summary>
public sealed partial class ModuleCard : ObservableObject
{
    private readonly Action<string, bool> _switched;

    [ObservableProperty]
    private bool _isOn;

    // True after the module stopped with an error, until its switch is changed.
    [ObservableProperty]
    private bool _hasFailed;

    /// <param name="id">The module's id.</param>
    /// <param name="name">Its name for people.</param>
    /// <param name="description">One sentence about it.</param>
    /// <param name="isOn">Whether its switch is on.</param>
    /// <param name="switched">Called with the id and the new value when the switch changes.</param>
    public ModuleCard(string id, string name, string description, bool isOn, Action<string, bool> switched)
    {
        ArgumentNullException.ThrowIfNull(switched);
        Id = id;
        Name = name;
        Description = description;
        _isOn = isOn;
        _switched = switched;
    }

    public string Id { get; }

    public string Name { get; }

    public string Description { get; }

    partial void OnIsOnChanged(bool value)
    {
        HasFailed = false;
        _switched(Id, value);
    }
}
