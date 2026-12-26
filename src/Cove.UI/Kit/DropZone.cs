using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Serilog;

namespace Cove.UI.Kit;

/// <summary>
/// The area files are dropped on (SPEC.md §9). It lights up while files are dragged over it and says
/// how many it would add. Its content is what else can be done there, such as a "Browse" link.
/// </summary>
public sealed class DropZone : ContentControl
{
    /// <summary>Identifies the <see cref="DropCommand"/> property.</summary>
    public static readonly DependencyProperty DropCommandProperty = DependencyProperty.Register(
        nameof(DropCommand), typeof(ICommand), typeof(DropZone));

    private static readonly DependencyPropertyKey IsDragOverPropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(IsDragOver), typeof(bool), typeof(DropZone), new PropertyMetadata(false));

    private static readonly DependencyPropertyKey MessagePropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(Message), typeof(string), typeof(DropZone), new PropertyMetadata(MessageFor(0)));

    /// <summary>Identifies the <see cref="IsDragOver"/> property.</summary>
    public static readonly DependencyProperty IsDragOverProperty = IsDragOverPropertyKey.DependencyProperty;

    /// <summary>Identifies the <see cref="Message"/> property.</summary>
    public static readonly DependencyProperty MessageProperty = MessagePropertyKey.DependencyProperty;

    public DropZone()
    {
        AllowDrop = true;
        Focusable = false;
    }

    /// <summary>Runs when files are dropped, with their full paths (<see cref="IReadOnlyList{T}"/> of string).</summary>
    public ICommand? DropCommand
    {
        get => (ICommand?)GetValue(DropCommandProperty);
        set => SetValue(DropCommandProperty, value);
    }

    /// <summary>Whether files are being dragged over it right now.</summary>
    public bool IsDragOver => (bool)GetValue(IsDragOverProperty);

    /// <summary>What it says: "Drop files here", or "Drop to add 3 files" during a drag.</summary>
    public string Message => (string)GetValue(MessageProperty);

    /// <summary>The message while <paramref name="fileCount"/> files are dragged over it; 0 when nothing is.</summary>
    public static string MessageFor(int fileCount) => fileCount switch
    {
        0 => "Drop files here",
        1 => "Drop to add 1 file",
        _ => $"Drop to add {fileCount} files",
    };

    /// <summary>
    /// The full paths of the files and folders in a drag; empty for anything else, such as text or a
    /// picture dragged from a web page.
    /// </summary>
    public static IReadOnlyList<string> FilesIn(IDataObject data)
    {
        ArgumentNullException.ThrowIfNull(data);
        try
        {
            return data.GetData(DataFormats.FileDrop) as string[] ?? [];
        }
        catch (COMException ex)
        {
            // The app the drag started in hands over the data, and it can fail or close meanwhile.
            Log.Warning("Couldn't read what was dragged ({Error})", ex.GetType().Name);
            return [];
        }
    }

    protected override void OnDragEnter(DragEventArgs e)
    {
        base.OnDragEnter(e);
        ShowDrag(FilesIn(e.Data).Count);
        Accept(e);
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        base.OnDragOver(e);
        Accept(e);
    }

    // Also raised when the drag moves onto something inside the zone, but then DragEnter follows
    // before anything is redrawn, so the highlight doesn't flicker.
    protected override void OnDragLeave(DragEventArgs e)
    {
        base.OnDragLeave(e);
        ShowDrag(0);
        e.Handled = true;
    }

    protected override void OnDrop(DragEventArgs e)
    {
        base.OnDrop(e);
        Accept(e);
        ShowDrag(0);

        var files = FilesIn(e.Data);
        if (files.Count > 0 && DropCommand is { } command && command.CanExecute(files))
        {
            command.Execute(files);
        }
    }

    // Copy, never move: Cove leaves the originals where they are.
    private void Accept(DragEventArgs e)
    {
        e.Effects = IsDragOver ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private void ShowDrag(int fileCount)
    {
        SetValue(IsDragOverPropertyKey, fileCount > 0);
        SetValue(MessagePropertyKey, MessageFor(fileCount));
    }
}
