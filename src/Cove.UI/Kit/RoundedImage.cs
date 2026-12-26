using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Cove.UI.Kit;

/// <summary>
/// An image with rounded corners, such as a song's cover (<c>CoverImageStyle</c>) or an app's icon
/// (<c>AppIconStyle</c>). It fills its space, cropping if it has to, and shows an icon while there's
/// no image. Screen readers skip it; the text beside it says what it is.
/// </summary>
public sealed class RoundedImage : Control
{
    /// <summary>Identifies the <see cref="Source"/> property.</summary>
    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(
        nameof(Source),
        typeof(ImageSource),
        typeof(RoundedImage),
        new PropertyMetadata(null, (image, e) => image.SetValue(HasImagePropertyKey, e.NewValue is not null)));

    /// <summary>Identifies the <see cref="PlaceholderGlyph"/> property.</summary>
    public static readonly DependencyProperty PlaceholderGlyphProperty = DependencyProperty.Register(
        nameof(PlaceholderGlyph), typeof(string), typeof(RoundedImage), new PropertyMetadata(string.Empty));

    private static readonly DependencyPropertyKey HasImagePropertyKey = DependencyProperty.RegisterReadOnly(
        nameof(HasImage), typeof(bool), typeof(RoundedImage), new PropertyMetadata(false));

    /// <summary>Identifies the <see cref="HasImage"/> property.</summary>
    public static readonly DependencyProperty HasImageProperty = HasImagePropertyKey.DependencyProperty;

    /// <summary>The image, or null to show the placeholder.</summary>
    public ImageSource? Source
    {
        get => (ImageSource?)GetValue(SourceProperty);
        set => SetValue(SourceProperty, value);
    }

    /// <summary>The icon shown while there's no image, from <see cref="Glyphs"/>.</summary>
    public string PlaceholderGlyph
    {
        get => (string)GetValue(PlaceholderGlyphProperty);
        set => SetValue(PlaceholderGlyphProperty, value);
    }

    /// <summary>Whether <see cref="Source"/> is set.</summary>
    public bool HasImage => (bool)GetValue(HasImageProperty);
}
