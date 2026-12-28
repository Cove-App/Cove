using Cove.Core.Contracts;

namespace Cove.UI.Files;

/// <summary>
/// Opens the Files panel with files loaded and an action already picked, such as from a download
/// alert's "Convert" button (card S-07). Pass it to <see cref="IPanelHost.OpenPanel"/>.
/// </summary>
/// <param name="Action">The action to start on.</param>
/// <param name="Paths">The full paths of the files to load.</param>
public sealed record FilesPanelRequest(JobKind Action, IReadOnlyList<string> Paths);
