using System;
using System.Collections.Generic;
using AppLib.Buttons;
using AppLib.Modals;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SilverDashboard.Core;
using SilverDashboard.Models;
using SilverDashboard.Services;
using SilverDashboard.ViewModels;

namespace SilverDashboard.Views;

/// @brief Builds the notebook creation and metadata-editing dialog.
public static class NotebookConfigModalContent
{
    /// @brief Creates a modal form for notebook name, accent color, and icon selection.
    /// @param state Shared application state and localization service.
    /// @param existing Notebook metadata to edit, or null to create a notebook.
    /// @param onSaved Callback receiving the completed notebook metadata.
    /// @return Configured notebook modal.
    public static SmallModal Create(AppState state, NotebookData? existing, Action<NotebookData> onSaved)
    {
        var isEdit = existing != null;
        var title = isEdit ? state.T("notebook_modal_edit_title") : state.T("notebook_modal_create_title");

        var nameInput = UiHelpers.CreateInput(
            state,
            state.T("notebook_name_placeholder"),
            existing?.Name ?? string.Empty);

        var selectedColor = existing?.ColorHex ?? Setting.GetNotebookAccentColor();
        var colorBorders = new List<(string Hex, Border Border)>();
        var colorPanel = new WrapPanel { Orientation = Orientation.Horizontal };

        /// @brief Updates the color swatches to indicate the currently selected color.
        void RefreshColors()
        {
            foreach (var (hex, b) in colorBorders)
            {
                var selected = string.Equals(hex, selectedColor, StringComparison.OrdinalIgnoreCase);
                b.BorderThickness = new Thickness(selected ? 3 : 2);
                if (selected)
                    b.Bind(Border.BorderBrushProperty, b.GetResourceObservable("TextPrimaryBrush"));
                else
                    b.BorderBrush = Brushes.Transparent;
            }
        }

        foreach (var opt in Setting.AccentPalette)
        {
            var swatch = new Border
            {
                Width = 30,
                Height = 30,
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(0, 0, 6, 6),
                Background = UiHelpers.ParseBrush(opt.Hex),
                Cursor = new Cursor(StandardCursorType.Hand)
            };
            ToolTip.SetTip(swatch, opt.Name);
            swatch.PointerPressed += (_, _) =>
            {
                selectedColor = opt.Hex;
                RefreshColors();
            };
            colorBorders.Add((opt.Hex, swatch));
            colorPanel.Children.Add(swatch);
        }
        RefreshColors();

        var selectedIcon = NotebookIconService.NormalizeIconName(existing?.Icon);
        var iconBorders = new List<(string Icon, Border Border)>();
        var iconPanel = new WrapPanel { Orientation = Orientation.Horizontal };

        /// @brief Updates the icon tiles to indicate the currently selected icon.
        void RefreshIcons()
        {
            foreach (var (icon, b) in iconBorders)
            {
                var selected = icon == selectedIcon;
                b.BorderThickness = new Thickness(2);
                if (selected)
                    b.Bind(Border.BorderBrushProperty, b.GetResourceObservable("AccentBrush"));
                else
                    b.Bind(Border.BorderBrushProperty, b.GetResourceObservable("BorderSubtleBrush"));
            }
        }

        foreach (var icon in Setting.NotebookIcons)
        {
            var tile = new Border
            {
                Width = 34,
                Height = 34,
                CornerRadius = new CornerRadius(6),
                Margin = new Thickness(0, 0, 6, 6),
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = new Image
                {
                    Source = NotebookIconService.GetBitmap(icon),
                    Width = 22,
                    Height = 22,
                    Stretch = Stretch.Uniform,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center
                }
            };
            tile.Bind(Border.BackgroundProperty, tile.GetResourceObservable("BgElevatedBrush"));
            ToolTip.SetTip(tile, char.ToUpperInvariant(icon[0]) + icon[1..]);
            tile.PointerPressed += (_, _) =>
            {
                selectedIcon = icon;
                RefreshIcons();
            };
            iconBorders.Add((icon, tile));
            iconPanel.Children.Add(tile);
        }
        RefreshIcons();

        var body = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new StackPanel
                {
                    Spacing = 4,
                    Children = { UiHelpers.CreateText(state.T("notebook_name_label"), 13, FontWeight.SemiBold), nameInput }
                },
                new StackPanel
                {
                    Spacing = 6,
                    Children = { UiHelpers.CreateText(state.T("notebook_color_label"), 13, FontWeight.SemiBold), colorPanel }
                },
                new StackPanel
                {
                    Spacing = 6,
                    Children = { UiHelpers.CreateText(state.T("notebook_icon_label"), 13, FontWeight.SemiBold), iconPanel }
                }
            }
        };

        SmallModal? modal = null;
        var cancelBtn = new CancelButton(state.T("btn_cancel"));
        cancelBtn.SetIconControl(AppIconService.CreateImage("close", 16));
        cancelBtn.Click += (_, _) => modal?.Close();

        var saveBtn = new AllowButton(state.T("btn_save"));
        saveBtn.SetIconControl(AppIconService.CreateImage("save", 16));
        saveBtn.Click += (_, _) =>
        {
            var name = (nameInput.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(name))
            {
                ErrorHandler.ShowError("NOTEBOOK_EMPTY_NAME");
                return;
            }

            var data = existing == null
                ? new NotebookData()
                : DataStore.CreateMetadataShell(existing);
            data.Name = name;
            data.ColorHex = selectedColor;
            data.Icon = selectedIcon;
            if (!isEdit && data.Blocks.Count == 0)
            {
                data.Blocks.Add(new NotebookBlock { Type = NotebookBlockType.Text, Text = string.Empty });
            }

            onSaved(data);
            modal?.Close();
        };

        modal = new SmallModal(title, body, 380, 480, cancelBtn, saveBtn);
        return modal;
    }
}
