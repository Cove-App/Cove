using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace Cove.UI.Kit;

/// <summary>
/// The layout every panel uses: a header (back, title or tabs, close), content that scrolls when it's
/// too tall, and an optional footer (options on the left, the main button on the right).
/// </summary>
/// <remarks>
/// Esc goes back a step when <see cref="BackCommand"/> can run. Otherwise it carries on to the pill,
/// which closes the panel (CLAUDE.md 9.5). When the panel opens, focus goes to the first control in
/// its content, not to the header's buttons.
/// </remarks>
[TemplatePart(Name = CloseButtonPart, Type = typeof(ButtonBase))]
[TemplatePart(Name = ContentPart, Type = typeof(FrameworkElement))]
public sealed class PanelFrame : ContentControl
{
    /// <summary>Identifies the <see cref="Title"/> property.</summary>
    public static readonly DependencyProperty TitleProperty = DependencyProperty.Register(
        nameof(Title), typeof(string), typeof(PanelFrame), new PropertyMetadata(string.Empty));

    /// <summary>Identifies the <see cref="Header"/> property.</summary>
    public static readonly DependencyProperty HeaderProperty = DependencyProperty.Register(
        nameof(Header), typeof(object), typeof(PanelFrame));

    /// <summary>Identifies the <see cref="BackCommand"/> property.</summary>
    public static readonly DependencyProperty BackCommandProperty = DependencyProperty.Register(
        nameof(BackCommand), typeof(ICommand), typeof(PanelFrame));

    /// <summary>Identifies the <see cref="FooterOptions"/> property.</summary>
    public static readonly DependencyProperty FooterOptionsProperty = DependencyProperty.Register(
        nameof(FooterOptions), typeof(object), typeof(PanelFrame));

    /// <summary>Identifies the <see cref="MainButton"/> property.</summary>
    public static readonly DependencyProperty MainButtonProperty = DependencyProperty.Register(
        nameof(MainButton), typeof(object), typeof(PanelFrame));

    private const string CloseButtonPart = "PART_CloseButton";
    private const string ContentPart = "PART_Content";

    private ButtonBase? _closeButton;
    private FrameworkElement? _content;

    public PanelFrame()
    {
        Loaded += (_, _) => FocusContent();
    }

    /// <summary>The panel's title. Leave it out when <see cref="Header"/> is set.</summary>
    public string Title
    {
        get => (string)GetValue(TitleProperty);
        set => SetValue(TitleProperty, value);
    }

    /// <summary>What the header shows in place of a title, such as tabs (<c>PanelTabsStyle</c>).</summary>
    public object? Header
    {
        get => GetValue(HeaderProperty);
        set => SetValue(HeaderProperty, value);
    }

    /// <summary>Goes back one step. Setting it shows the back button; without it there's none.</summary>
    public ICommand? BackCommand
    {
        get => (ICommand?)GetValue(BackCommandProperty);
        set => SetValue(BackCommandProperty, value);
    }

    /// <summary>The left of the footer, such as the formats to convert to.</summary>
    public object? FooterOptions
    {
        get => GetValue(FooterOptionsProperty);
        set => SetValue(FooterOptionsProperty, value);
    }

    /// <summary>The right of the footer: the panel's one main button (<c>MainButtonStyle</c>).</summary>
    public object? MainButton
    {
        get => GetValue(MainButtonProperty);
        set => SetValue(MainButtonProperty, value);
    }

    public override void OnApplyTemplate()
    {
        base.OnApplyTemplate();
        if (_closeButton is not null)
        {
            _closeButton.Click -= OnCloseClick;
        }

        _closeButton = GetTemplateChild(CloseButtonPart) as ButtonBase;
        _content = GetTemplateChild(ContentPart) as FrameworkElement;
        if (_closeButton is not null)
        {
            _closeButton.Click += OnCloseClick;
        }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape && !e.Handled && BackCommand is { } back && back.CanExecute(null))
        {
            e.Handled = true;
            back.Execute(null);
        }
    }

    // Sent from a click rather than set as the button's Command: WPF would show the button disabled
    // until it next re-checks its commands, which may be after the panel is already on screen.
    private void OnCloseClick(object sender, RoutedEventArgs e) => PanelCommands.Close.Execute(null, this);

    private void FocusContent()
    {
        // Unless the panel already chose where focus starts.
        if (!IsKeyboardFocusWithin)
        {
            _content?.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
    }
}
