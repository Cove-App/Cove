using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Cove.UI.Pill;

/// <summary>
/// What the progress pill shows (SPEC.md §9): "Compressing clip.mp4", "48% · 20 s", and a cancel button.
/// Whoever started the work creates one, keeps it up to date on the UI thread, and passes it to
/// <see cref="PillController.ShowProgress"/>.
/// </summary>
public sealed partial class PillProgress : ObservableObject
{
    private const int SecondsPerMinute = 60;
    private const int MinutesPerHour = 60;

    private readonly Action _cancel;
    private bool _isCancelled;

    /// <summary>What's running: "Converting 3 files".</summary>
    [ObservableProperty]
    private string _label = string.Empty;

    /// <summary>How far along it is, from 0 to 100.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Detail))]
    private double _percent;

    /// <summary>About how long it still needs; null while that isn't known.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Detail))]
    private TimeSpan? _timeLeft;

    /// <param name="cancel">Stops the work. Called at most once, on the UI thread.</param>
    public PillProgress(Action cancel)
    {
        ArgumentNullException.ThrowIfNull(cancel);
        _cancel = cancel;
    }

    /// <summary>The percent, and the time left when it's known: "48% · 20 s".</summary>
    public string Detail
    {
        get
        {
            // Rounded down, so it doesn't say 100% while there's still work to do.
            var percent = $"{(int)Math.Clamp(Percent, 0, 100)}%";
            return TimeLeft is { } left ? $"{percent} · {TimeText(left)}" : percent;
        }
    }

    // Rounded up, so it never says 0 s: "20 s", "3 min", "1 h 5 min".
    private static string TimeText(TimeSpan left)
    {
        var seconds = Math.Max(1, (int)Math.Ceiling(left.TotalSeconds));
        if (seconds < SecondsPerMinute)
        {
            return $"{seconds} s";
        }

        var minutes = (int)Math.Ceiling((double)seconds / SecondsPerMinute);
        return minutes < MinutesPerHour
            ? $"{minutes} min"
            : $"{minutes / MinutesPerHour} h {minutes % MinutesPerHour} min";
    }

    private bool CanCancel() => !_isCancelled;

    // Stopping can take a moment, so the button greys out until the pill goes away.
    [RelayCommand(CanExecute = nameof(CanCancel))]
    private void Cancel()
    {
        _isCancelled = true;
        CancelCommand.NotifyCanExecuteChanged();
        _cancel();
    }
}
