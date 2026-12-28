# Cove's UI kit

Build every panel from these pieces. They follow Windows' light and dark mode and accent colour, and they already have keyboard focus and screen-reader support.

**See them live:** run a Debug build, press **Ctrl+Alt+Space**, then **K**. **Copy from:** [Gallery/KitPanelView.xaml](Gallery/KitPanelView.xaml), which has every control and two sample panels (Now Playing and Convert).

## A panel in short

```xml
<UserControl xmlns:ui="http://schemas.lepo.co/wpfui/2022/xaml"
             xmlns:kit="clr-namespace:Cove.UI.Kit;assembly=Cove.UI" ...>
  <kit:PanelFrame Title="25 minutes" Width="{StaticResource PanelWidthSmall}">
    <kit:PanelFrame.MainButton>
      <ui:Button Style="{StaticResource MainButtonStyle}" Content="Start" Command="{Binding StartCommand}" />
    </kit:PanelFrame.MainButton>

    <ui:TextBox Style="{StaticResource TextFieldStyle}" PlaceholderText="Name (optional)"
                AutomationProperties.Name="Name" />
  </kit:PanelFrame>
</UserControl>
```

Return that view from your `IPanel.CreateView()`. `PanelFrame` gives you:

- the close button, which closes the panel and returns focus
- scrolling, once the panel reaches 420 px
- a back button and Esc for going back, if you set `BackCommand`
- focus on your first control when the panel opens (to choose another one, focus it in its `Loaded` event)

## The pieces

| You need | Use |
| --- | --- |
| Panel layout | `kit:PanelFrame`, with `Title` or `Header`, `BackCommand`, `FooterOptions`, `MainButton`. Widths: `PanelWidthSmall` (320 px), `PanelWidthMedium` (360, the default), `PanelWidthLarge` (400) |
| Tabs in the header | `ListBox` with `PanelTabsStyle` |
| Text | `TitleTextStyle`, `BodyTextStyle`, `SecondaryTextStyle`, `TimeTextStyle` (digits that don't jitter) |
| Main button, one per panel | `ui:Button` with `MainButtonStyle` |
| Other buttons | `ui:Button` with `StandardButtonStyle` (or `StandardButtonSmallStyle` for a short choice), or `Button` with `LinkButtonStyle` |
| Icon tiles with keys, such as the Files actions | `kit:KeyTipStrip` holding `kit:KeyTipTile`s with `Glyph`, `Label` and `KeyTip`. If that's the whole panel, set `kit:PanelShape.IsStrip="True"` on your view |
| Pick one of a few | `ListBox` with `ChoiceListStyle`, after a `TextBlock` with `ChoiceLabelStyle` |
| Somewhere to drop files | `kit:DropZone` with `DropCommand`, which gets the paths. Its content is the links under the text (`LinkButtonSmallStyle`) |
| Icon button | `kit:IconButton` with `Glyph` and `Label`. Also `IconButtonFilledStyle` (play/pause) and `IconButtonSmallStyle` (inside a row) |
| Row | `kit:ListRow`. Set `ContentFills="True"` for a slider row |
| File | `kit:FileRow` |
| List to pick from | `ListBox` with `RowListStyle` |
| Line between groups | `Border` with `DividerStyle` |
| Cover or app icon | `kit:RoundedImage` with `CoverImageStyle` or `AppIconStyle` |
| Slider, progress bar | `Slider`, `ProgressBar`. No style needed |
| Toggle | `ui:ToggleSwitch`. No style needed |
| Text field | `ui:TextBox` with `TextFieldStyle`, or `TextFieldSmallStyle` for a short number |
| Gaps | `GapLeft`, `GapTop`, `GapRight`, `GapBottom` (8 px) as a `Margin` |

## Rules

- **No colours, fonts or sizes in your views.** Use the kit's styles, or a theme brush with `DynamicResource`. For example, a muted app's slider sets `Foreground="{DynamicResource TextFillColorDisabledBrush}"`.
- **Use `StaticResource` for kit styles and sizes, and `DynamicResource` for brushes.** Brushes change when Windows switches between light and dark.
- **Name every control that has no text of its own.** Icon buttons use `Label`. Sliders, toggles, text fields and list items use `AutomationProperties.Name`.
- **Something missing?** Ask the Lead to add it to the kit instead of styling it in your module.
