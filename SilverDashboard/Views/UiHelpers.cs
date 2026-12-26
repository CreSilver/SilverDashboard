using System;
using System.Collections.Generic;
using AppLib.ContextMenus;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SilverDashboard.Core;
using SilverDashboard.Services;
using SilverDashboard.ViewModels;

namespace SilverDashboard.Views;

/// @brief Creates common themed controls used throughout dashboard views.
public static class UiHelpers
{
    /// @brief Wraps a control in the standard rounded, theme-aware surface.
    /// @param child Control displayed inside the box.
    /// @param padding Inner padding.
    /// @param borderBrush Optional explicit border brush.
    /// @return Configured surface border.
    public static Border CreateBox(Control child, double padding = 12, IBrush? borderBrush = null)
    {
        var box = new Border
        {
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(2),
            Padding = new Thickness(padding),
            Child = child
        };
        box.Bind(Border.BackgroundProperty, box.GetResourceObservable("BgElevatedBrush"));
        if (borderBrush != null)
            box.BorderBrush = borderBrush;
        else
            box.Bind(Border.BorderBrushProperty, box.GetResourceObservable("BorderSubtleBrush"));
        return box;
    }

    /// @brief Creates a wrapped text block using the primary or secondary theme brush.
    /// @param text Text to display.
    /// @param fontSize Font size.
    /// @param weight Font weight.
    /// @param secondary Whether to use the secondary text brush.
    /// @return Configured text block.
    public static TextBlock CreateText(string text, double fontSize = 13, FontWeight weight = FontWeight.Normal, bool secondary = false)
    {
        var tb = new TextBlock
        {
            Text = text,
            FontSize = fontSize,
            FontWeight = weight,
            TextWrapping = TextWrapping.Wrap
        };
        tb.Bind(TextBlock.ForegroundProperty, tb.GetResourceObservable(secondary ? "TextSecondaryBrush" : "TextPrimaryBrush"));
        return tb;
    }

    /// @brief Creates an application icon control from stored image data or a fallback icon.
    /// @param iconData Encoded icon data, when available.
    /// @param size Width and height of the icon.
    /// @param ownedResources Collection that owns any decoded bitmap created by this method.
    /// @param useGenericSvgFallback Whether to use a theme-tinted generic SVG when no image is available.
    /// @return Icon control suitable for insertion into a view.
    public static Control CreateAppIcon(
        byte[]? iconData,
        double size,
        ICollection<IDisposable> ownedResources,
        bool useGenericSvgFallback = false)
    {
        var bitmap = QuickAppIconService.CreateBitmap(iconData);
        if (bitmap != null)
        {
            ownedResources.Add(bitmap);
            return new Image
            {
                Width = size,
                Height = size,
                Stretch = Stretch.Uniform,
                Source = bitmap
            };
        }

        if (!useGenericSvgFallback)
        {
            bitmap = AppInfo.AppIcon;
            if (bitmap != null)
            {
                return new Image
                {
                    Width = size,
                    Height = size,
                    Stretch = Stretch.Uniform,
                    Source = bitmap
                };
            }

            return CreateText("▣", size * 0.65);
        }

        var placeholderIcon = AppIconService.CreateImage("image", size);
        /// @brief Applies the active theme text color to the generic placeholder icon.
        void ApplyThemeTint()
        {
            if (Application.Current?.TryGetResource(
                    "TextPrimaryBrush",
                    placeholderIcon.ActualThemeVariant,
                    out var resource) == true &&
                resource is SolidColorBrush brush)
            {
                placeholderIcon.SetIconTint(brush);
            }
        }

        placeholderIcon.ActualThemeVariantChanged += (_, _) => ApplyThemeTint();
        placeholderIcon.AttachedToVisualTree += (_, _) => ApplyThemeTint();
        ApplyThemeTint();
        return placeholderIcon;
    }

    /// @brief Creates a styled text input with the application's localized edit context menu.
    /// @param state Shared state used to resolve context-menu labels.
    /// @param placeholder Placeholder displayed while the input is empty.
    /// @param text Initial text.
    /// @param free Whether to use the free-form input style.
    /// @param acceptsReturn Whether Enter inserts a newline.
    /// @return Configured text box.
    public static TextBox CreateInput(AppState state, string placeholder = "", string text = "", bool free = false, bool acceptsReturn = false)
    {
        var tb = new TextBox
        {
            Text = text,
            PlaceholderText = placeholder,
            AcceptsReturn = acceptsReturn,
            TextWrapping = acceptsReturn ? TextWrapping.Wrap : TextWrapping.NoWrap
        };
        tb.Classes.Add(free ? "sd-input-free" : "sd-input");

        // Enforce custom context menu on every TextBox per Design/src/elements.md #06
        RightClickContext.ApplyToTextBox(
            tb,
            state.T("ctx_cut"),
            state.T("ctx_copy"),
            state.T("ctx_paste"),
            state.T("ctx_select_all"));

        return tb;
    }

    /// @brief Parses a color string into a brush, using a fallback for invalid input.
    /// @param hex Color string to parse.
    /// @param fallback Fallback color string.
    /// @return Brush for the parsed color or fallback.
    public static IBrush ParseBrush(string hex, string fallback = "#2563EB")
    {
        if (Color.TryParse(hex, out var c))
            return new SolidColorBrush(c);
        return new SolidColorBrush(Color.Parse(fallback));
    }

    /// @brief Creates selectable accent-color swatches and optionally a theme-color option.
    /// @param selectedHex Initially selected color.
    /// @param onSelected Callback invoked with the color selected by the user.
    /// @param includeThemeOption Whether to include the theme-provided accent.
    /// @param themeOptionLabel Tooltip for the theme-color option.
    /// @return Palette containing configured accent swatches.
    public static WrapPanel CreateAccentPalette(
        string selectedHex,
        Action<string> onSelected,
        bool includeThemeOption = false,
        string themeOptionLabel = "Theme")
    {
        var borders = new List<(string Hex, Border Border, SvgIconImage Checkmark)>();
        var panel = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        /// @brief Creates a checkmark icon tinted from the swatch's current theme.
        /// @param swatch Swatch whose theme controls the checkmark tint.
        /// @return Tintable checkmark icon.
        SvgIconImage CreateCheckmark(Border swatch)
        {
            var icon = AppIconService.CreateImage("checkmark", 18);
            /// @brief Refreshes the checkmark tint from the current theme resources.
            void ApplyThemeTint()
            {
                if (Application.Current?.TryGetResource(
                        "BorderDividerBrush",
                        swatch.ActualThemeVariant,
                        out var resource) == true &&
                    resource is SolidColorBrush brush)
                {
                    icon.SetIconTint(brush);
                }
            }

            swatch.ActualThemeVariantChanged += (_, _) => ApplyThemeTint();
            swatch.AttachedToVisualTree += (_, _) => ApplyThemeTint();
            ApplyThemeTint();
            return icon;
        }

        /// @brief Updates checkmarks and borders to match the selected accent.
        void RefreshSelection()
        {
            foreach (var (hex, border, checkmark) in borders)
            {
                var isSelected = string.Equals(hex, selectedHex, StringComparison.OrdinalIgnoreCase);
                checkmark.IsVisible = isSelected;
                border.BorderThickness = new Thickness(isSelected ? 3 : 2);
                if (isSelected)
                {
                    var selectionBorderBrush = string.Equals(hex, Setting.ThemeAccentOption, StringComparison.OrdinalIgnoreCase)
                        ? "BorderDividerBrush"
                        : "TextPrimaryBrush";
                    border.Bind(Border.BorderBrushProperty, border.GetResourceObservable(selectionBorderBrush));
                }
                else
                    border.BorderBrush = Brushes.Transparent;
            }
        }

        foreach (var option in Setting.AccentPalette)
        {
            var swatch = new Border
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(4),
                Background = ParseBrush(option.Hex),
                Cursor = new Cursor(StandardCursorType.Hand)
            };
            var checkmark = CreateCheckmark(swatch);
            checkmark.IsVisible = false;
            swatch.Child = checkmark;
            ToolTip.SetTip(swatch, option.Name);
            swatch.PointerPressed += (_, _) =>
            {
                selectedHex = option.Hex;
                onSelected(selectedHex);
                RefreshSelection();
            };
            borders.Add((option.Hex, swatch, checkmark));
            panel.Children.Add(swatch);
        }

        if (includeThemeOption)
        {
            var swatch = new Border
            {
                Width = 36,
                Height = 36,
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(4),
                Cursor = new Cursor(StandardCursorType.Hand)
            };
            var checkmark = CreateCheckmark(swatch);
            checkmark.IsVisible = false;
            swatch.Child = checkmark;
            swatch.Bind(Border.BackgroundProperty, swatch.GetResourceObservable("ThemeAccentBrush"));
            ToolTip.SetTip(swatch, themeOptionLabel);
            swatch.PointerPressed += (_, _) =>
            {
                selectedHex = Setting.ThemeAccentOption;
                onSelected(selectedHex);
                RefreshSelection();
            };
            borders.Add((Setting.ThemeAccentOption, swatch, checkmark));
            panel.Children.Add(swatch);
        }

        RefreshSelection();
        return panel;
    }
}
