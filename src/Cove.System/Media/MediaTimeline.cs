namespace Cove.SystemModules.Media;

/// <summary>
/// Where the current song is, returned by <see cref="IMediaSessionSource.ReadTimeline"/>.
/// </summary>
/// <param name="Position">How far into the song it was at <paramref name="UpdatedAt"/>.</param>
/// <param name="Duration">The song's length; zero if the player doesn't say.</param>
/// <param name="CanSeek">Whether the player accepts jumping to another position.</param>
/// <param name="IsPlaying">True while the position is moving.</param>
/// <param name="UpdatedAt">When the player last reported <paramref name="Position"/>.</param>
/// <param name="Rate">Playback speed: 1 is normal.</param>
public sealed record MediaTimeline(
    TimeSpan Position,
    TimeSpan Duration,
    bool CanSeek,
    bool IsPlaying,
    DateTimeOffset UpdatedAt,
    double Rate = 1)
{
    /// <summary>
    /// The position at <paramref name="now"/>. Players only report it now and then, so while a song
    /// plays this adds the time since the last report, without going past the end.
    /// </summary>
    public TimeSpan PositionAt(DateTimeOffset now)
    {
        TimeSpan position = Position;

        // Some players never set the report time, which would count from the year 1601.
        if (IsPlaying && UpdatedAt > DateTimeOffset.UnixEpoch && now > UpdatedAt)
        {
            position += (now - UpdatedAt) * Rate;
        }

        if (position < TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        return Duration > TimeSpan.Zero && position > Duration ? Duration : position;
    }
}
