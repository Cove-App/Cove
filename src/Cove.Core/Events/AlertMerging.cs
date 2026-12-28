using Cove.Core.Contracts;

namespace Cove.Core.Events;

/// <summary>
/// Which alerts can be told as one, and what they say together: "3 files downloaded" instead of three
/// alerts (card C-11). <see cref="AlertQueue"/> decides when; this only knows the kinds and the wording.
/// </summary>
/// <remarks>
/// The wording lives here, not in the modules, because <see cref="CoveEvent"/> has no text for several
/// events at once (K-08). A kind of alert that isn't listed here is never merged, so nothing is lost by
/// guessing at its wording. Failures are left out on purpose: each one needs its own message and Retry.
/// </remarks>
internal static class AlertMerging
{
    private enum Kind
    {
        /// <summary>Always gets its own alert.</summary>
        Separate,

        Downloads,
        SavedFiles,
        Timers,

        /// <summary>Only the latest is still true, e.g. the song that's playing now.</summary>
        NewestOnly,
    }

    /// <summary>
    /// Whether two alerts can share one. The priority has to match too, since some event types cover two
    /// alerts, such as the mic being in use and the mic being muted.
    /// </summary>
    public static bool CanMerge(CoveEvent earlier, CoveEvent later) =>
        KindOf(earlier) is not Kind.Separate and var kind
        && KindOf(later) == kind
        && earlier.Type == later.Type
        && earlier.Priority == later.Priority;

    /// <summary>
    /// The one alert that stands for all of <paramref name="alerts"/>, oldest first, which all passed
    /// <see cref="CanMerge"/>. An alert that counts has no button: a button belongs to one file.
    /// </summary>
    public static CoveEvent Merge(IReadOnlyList<CoveEvent> alerts)
    {
        var newest = alerts[^1];
        if (alerts.Count == 1)
        {
            return newest;
        }

        return KindOf(newest) switch
        {
            Kind.Downloads => Counted(newest, $"{alerts.Count} files downloaded"),
            Kind.SavedFiles => Counted(newest, $"Saved {alerts.Sum(SavedFileCount)} files"),
            Kind.Timers => Counted(newest, $"{alerts.Count} timers done"),
            _ => newest,
        };
    }

    private static CoveEvent Counted(CoveEvent newest, string message) => newest with { Message = message, Actions = [] };

    private static Kind KindOf(CoveEvent alert) => alert.Type switch
    {
        CoveEventTypes.FileArrived when alert.Priority == AlertPriority.DownloadFinished => Kind.Downloads,
        JobEventTypes.Completed when IsPlainSave(alert) => Kind.SavedFiles,
        CoveEventTypes.TimerFinished => Kind.Timers,
        CoveEventTypes.SongChanged or CoveEventTypes.MicStateChanged => Kind.NewestOnly,
        _ => Kind.Separate,
    };

    // Only a job that says nothing but "Saved ..." can be counted. A job that also couldn't convert a file
    // says so in its message and nowhere else (JobResult has no list of failed files, K-08), so any other
    // message keeps its own alert. The wording matches Cove.Files' JobService; a test keeps them together.
    private static bool IsPlainSave(CoveEvent alert)
    {
        if (alert.GetData<JobResult>() is not { OutputPaths: { Count: > 0 } paths })
        {
            return false;
        }

        return alert.Message == (paths.Count == 1 ? $"Saved {Path.GetFileName(paths[0])}" : $"Saved {paths.Count} files");
    }

    private static int SavedFileCount(CoveEvent alert) => alert.GetData<JobResult>()?.OutputPaths.Count ?? 0;
}
