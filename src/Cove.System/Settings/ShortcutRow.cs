using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cove.SystemModules.Settings;

/// <summary>One shortcut on the Shortcuts page: its keys, its buttons and its switch.</summary>
public sealed partial class ShortcutRow : ObservableObject
{
    private readonly Action<ShortcutRow, bool> _switched;

    // True while Show sets the values, so that isn't taken for the user flipping the switch.
    private bool _showing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ButtonText), nameof(RecordName))]
    private string _keys = string.Empty;

    [ObservableProperty]
    private bool _isOn;

    [ObservableProperty]
    private bool _canReset;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasMessage))]
    private string? _message;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ButtonText), nameof(RecordName))]
    private bool _isRecording;

    /// <param name="name">The shortcut's id, e.g. "files".</param>
    /// <param name="label">Its name for people.</param>
    /// <param name="isBuilt">False for a feature that doesn't exist yet; its row is greyed out.</param>
    /// <param name="record">Called to start recording new keys.</param>
    /// <param name="reset">Called to go back to the default keys.</param>
    /// <param name="switched">Called with the new value when the user flips the switch.</param>
    public ShortcutRow(
        string name,
        string label,
        bool isBuilt,
        Action<ShortcutRow> record,
        Action<ShortcutRow> reset,
        Action<ShortcutRow, bool> switched)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(reset);
        ArgumentNullException.ThrowIfNull(switched);
        Name = name;
        Label = label;
        IsBuilt = isBuilt;
        _switched = switched;
        RecordCommand = new RelayCommand(() => record(this));
        ResetCommand = new RelayCommand(() => reset(this), () => CanReset);
    }

    public string Name { get; }

    public string Label { get; }

    public bool IsBuilt { get; }

    public IRelayCommand RecordCommand { get; }

    public IRelayCommand ResetCommand { get; }

    public string ButtonText => IsRecording ? "Press keys…" : Keys;

    public bool HasMessage => !string.IsNullOrEmpty(Message);

    // The next three are what screen readers say.
    public string RecordName => IsRecording
        ? $"Press the new keys for {Label}"
        : $"Change the {Label} shortcut, now {Keys}";

    public string ResetName => $"Reset the {Label} shortcut";

    public string SwitchName => $"{Label} shortcut";

    /// <summary>Shows the saved values.</summary>
    internal void Show(string keys, bool isOn, bool canReset)
    {
        _showing = true;
        Keys = keys;
        IsOn = isOn;
        CanReset = canReset;
        _showing = false;
    }

    partial void OnCanResetChanged(bool value) => ResetCommand.NotifyCanExecuteChanged();

    partial void OnIsOnChanged(bool value)
    {
        if (!_showing)
        {
            _switched(this, value);
        }
    }
}
