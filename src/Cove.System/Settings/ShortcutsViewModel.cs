using System.Windows.Input;
using Cove.Core.Contracts;
using Cove.SystemModules.Shortcuts;

namespace Cove.SystemModules.Settings;

/// <summary>
/// The Shortcuts page (card S-09): each shortcut's keys, recording new ones, reset and on/off. It only
/// saves the settings; <see cref="ShortcutService"/> follows them. Use it on the UI thread, and dispose
/// it when the window closes.
/// </summary>
public sealed class ShortcutsViewModel : IDisposable
{
    // The order on the page, with the names people see (CLAUDE.md 9.4).
    private static readonly (string Name, string Label)[] All =
    [
        ("menu", "Cove key Menu"),
        ("files", "Files panel"),
        ("media", "Media and Mixer"),
        ("timer", "Timer"),
        ("shelf", "Shelf"),
        ("mic", "Mute or unmute mic"),
        ("voice", "Push-to-talk voice"),
    ];

    private readonly ShortcutService _shortcuts;
    private readonly ISettingsStore _settings;
    private readonly IDisposable _subscription;

    private ShortcutRow? _recording;
    private IDisposable? _pause;

    /// <param name="shortcuts">Says which shortcuts exist, and is paused while recording.</param>
    /// <param name="settings">Where the choices are saved.</param>
    /// <param name="bus">Where changes to the settings are announced.</param>
    public ShortcutsViewModel(ShortcutService shortcuts, ISettingsStore settings, IEventBus bus)
    {
        ArgumentNullException.ThrowIfNull(shortcuts);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(bus);
        _shortcuts = shortcuts;
        _settings = settings;

        Rows = All
            .Select(item => new ShortcutRow(
                item.Name, item.Label, shortcuts.IsRegistered(item.Name), StartRecording, Reset, Switch))
            .ToList();
        Refresh();

        _subscription = bus.Subscribe(CoveEventTypes.SettingsChanged, OnSettingsChanged);
    }

    public IReadOnlyList<ShortcutRow> Rows { get; }

    /// <summary>True while a row waits for new keys.</summary>
    public bool IsRecording => _recording is not null;

    /// <summary>A key was pressed while recording, with the modifiers held with it.</summary>
    public void Press(ModifierKeys modifiers, Key key)
    {
        if (_recording is not { } row)
        {
            return;
        }

        // Reading it back applies the same rules as everywhere else: Ctrl, Alt or Win, and a real key.
        if (!KeyCombination.TryParse(new KeyCombination(modifiers, key).ToString(), out var keys))
        {
            row.Message = "Use Ctrl, Alt or Win with another key.";
            return;
        }

        if (OtherUsing(row, keys) is { } other)
        {
            row.Message = $"{other.Label} already uses {keys}.";
            return;
        }

        Save(row.Name, keys);
        CancelRecording();
    }

    /// <summary>Stops recording, if a row is, and brings Cove's shortcuts back.</summary>
    public void CancelRecording()
    {
        if (_recording is not { } row)
        {
            return;
        }

        _recording = null;
        row.IsRecording = false;
        _pause?.Dispose();
        _pause = null;

        // After resuming, which is when Windows may refuse the new keys.
        Refresh();
    }

    public void Dispose()
    {
        CancelRecording();
        _subscription.Dispose();
    }

    private static KeyCombination DefaultOf(string name) => KeyCombination.Parse(DefaultShortcuts.ByName[name]);

    private static KeyCombination KeysOf(string name, ShortcutSettings settings) =>
        settings.Keys.TryGetValue(name, out var text) && KeyCombination.TryParse(text, out var chosen)
            ? chosen
            : DefaultOf(name);

    private void StartRecording(ShortcutRow row)
    {
        CancelRecording();
        _pause = _shortcuts.Pause();
        _recording = row;
        row.Message = null;
        row.IsRecording = true;
    }

    private void Reset(ShortcutRow row)
    {
        CancelRecording();
        var keys = DefaultOf(row.Name);
        if (OtherUsing(row, keys) is { } other)
        {
            row.Message = $"{other.Label} already uses {keys}.";
            return;
        }

        Save(row.Name, keys);
    }

    private void Switch(ShortcutRow row, bool isOn)
    {
        CancelRecording();
        var settings = Read();
        settings.Disabled.Remove(row.Name);
        if (!isOn)
        {
            settings.Disabled.Add(row.Name);
        }

        Write(settings);
    }

    // Every other shortcut counts, also switched off or not built yet, so they can't clash later.
    private ShortcutRow? OtherUsing(ShortcutRow row, KeyCombination keys)
    {
        var settings = Read();
        return Rows.FirstOrDefault(other => other != row && KeysOf(other.Name, settings) == keys);
    }

    private void Save(string name, KeyCombination keys)
    {
        var settings = Read();

        // Only keys the user changed are stored (ShortcutSettings).
        if (keys == DefaultOf(name))
        {
            settings.Keys.Remove(name);
        }
        else
        {
            settings.Keys[name] = keys.ToString();
        }

        Write(settings);
    }

    private ShortcutSettings Read() => _settings.Get<ShortcutSettings>(ShortcutSettings.SectionId);

    private void Write(ShortcutSettings settings)
    {
        _settings.Save(ShortcutSettings.SectionId, settings);
        Refresh();
    }

    private void Refresh()
    {
        var settings = Read();
        foreach (var row in Rows)
        {
            var keys = KeysOf(row.Name, settings);
            row.Show(keys.ToString(), !settings.Disabled.Contains(row.Name), canReset: keys != DefaultOf(row.Name));

            // While recording, the row keeps saying why the last keys weren't taken.
            if (!row.IsRecording)
            {
                row.Message = row.IsBuilt && settings.Conflicts.Contains(row.Name)
                    ? "Another app is using these keys."
                    : null;
            }
        }
    }

    private void OnSettingsChanged(CoveEvent coveEvent)
    {
        if (coveEvent.GetData<string>() == ShortcutSettings.SectionId)
        {
            Refresh();
        }
    }
}
