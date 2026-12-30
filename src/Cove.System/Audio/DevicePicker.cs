using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cove.SystemModules.Audio;

/// <summary>A row in the Mixer for choosing the output or the microphone, with its list of devices.</summary>
public sealed partial class DevicePicker : ObservableObject
{
    [ObservableProperty]
    private bool _isOpen;

    // The device in use, shown on the row.
    [ObservableProperty]
    private string _currentName = "None";

    /// <param name="glyph">The row's icon, from the kit's glyphs.</param>
    /// <param name="buttonLabel">What screen readers call the button that opens the list.</param>
    /// <param name="toggle">Called to open or close the list.</param>
    /// <param name="choose">Called with the device the user picks.</param>
    public DevicePicker(
        string glyph,
        string buttonLabel,
        Action<DevicePicker> toggle,
        Action<DevicePicker, AudioDevice> choose)
    {
        ArgumentNullException.ThrowIfNull(toggle);
        ArgumentNullException.ThrowIfNull(choose);
        Glyph = glyph;
        ButtonLabel = buttonLabel;
        ToggleCommand = new RelayCommand(() => toggle(this));
        ChooseCommand = new RelayCommand<AudioDevice>(device =>
        {
            if (device is not null)
            {
                choose(this, device);
            }
        });
    }

    public string Glyph { get; }

    public string ButtonLabel { get; }

    public ObservableCollection<AudioDevice> Devices { get; } = new();

    public IRelayCommand ToggleCommand { get; }

    public IRelayCommand<AudioDevice> ChooseCommand { get; }

    /// <summary>Shows what Windows says.</summary>
    internal void Show(IReadOnlyList<AudioDevice> devices)
    {
        CurrentName = devices.FirstOrDefault(device => device.IsDefault)?.Name ?? "None";

        // Rebuilt only when it changed, so keyboard focus in the list isn't lost.
        if (!Devices.SequenceEqual(devices))
        {
            Devices.Clear();
            foreach (var device in devices)
            {
                Devices.Add(device);
            }
        }
    }
}
