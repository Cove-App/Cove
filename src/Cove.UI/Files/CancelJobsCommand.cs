using Cove.Core.Contracts;

namespace Cove.UI.Files;

/// <summary>
/// "cancel": stops the running jobs. The progress pill never takes focus, so this is how to do it without
/// a mouse (Lead, 2026-12-27).
/// </summary>
/// <param name="cancel">Stops them, and returns false if there were none: <see cref="RunningJobs.Cancel"/>.</param>
public sealed class CancelJobsCommand(Func<bool> cancel) : ICoveCommand
{
    public string Name => "cancel";

    // Not "stop", which could also mean a timer or a song.
    public IReadOnlyList<string> Aliases => [];

    public string Description => "Stop the files Cove is working on.";

    public string ArgumentHint => string.Empty;

    public IReadOnlyList<string> SpokenArguments => [];

    // No message when it worked: the progress pill going away says it.
    public Task<CommandResult> RunAsync(string arguments, CancellationToken cancellationToken) =>
        Task.FromResult(cancel() ? CommandResult.Ok() : CommandResult.Fail("Nothing is running"));
}
