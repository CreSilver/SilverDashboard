using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;

namespace AppLib.ContextMenus;

/// @brief Describes a command or separator displayed in a context menu.
public class ContextMenuItemDef
{
    public string Label { get; init; } = string.Empty;
    public string? Shortcut { get; init; }
    public bool IsDestructive { get; init; }
    public bool IsSeparator { get; init; }
    public bool IsEnabled { get; init; } = true;
    public Action? OnClick { get; init; }

    /// @brief Creates a menu item definition that renders as a separator.
    /// @return A separator definition with no command action.
    public static ContextMenuItemDef Separator() => new() { IsSeparator = true };
}

/// @brief Base class for building and displaying application context menus.
/// @details Stores menu item definitions and creates a themed Avalonia flyout on demand.
public abstract class ContextMenu
{
    protected readonly List<ContextMenuItemDef> Items = new();

    /// @brief Adds an actionable item to the menu.
    /// @param label Text shown for the item.
    /// @param onClick Action invoked when the item is selected.
    /// @param shortcut Optional keyboard shortcut text.
    /// @param isDestructive Whether the item is styled as destructive.
    /// @param isEnabled Whether the item can be selected.
    /// @return This menu, allowing further items to be chained.
    public ContextMenu AddItem(
        string label,
        Action onClick,
        string? shortcut = null,
        bool isDestructive = false,
        bool isEnabled = true)
    {
        Items.Add(new ContextMenuItemDef
        {
            Label = label,
            Shortcut = shortcut,
            IsDestructive = isDestructive,
            IsEnabled = isEnabled,
            OnClick = onClick
        });
        return this;
    }

    /// @brief Adds a visual separator after the current menu items.
    /// @return This menu, allowing further items to be chained.
    public ContextMenu AddSeparator()
    {
        Items.Add(ContextMenuItemDef.Separator());
        return this;
    }

    /// @brief Removes all item definitions from the menu.
    public void Clear() => Items.Clear();

    /// @brief Builds a themed flyout from the currently configured items.
    /// @return A flyout containing the menu items and their configured actions.
    public Flyout BuildFlyout()
    {
        var panel = new StackPanel
        {
            Spacing = 2,
            MinWidth = 160
        };

        Flyout? flyout = null;

        foreach (var item in Items)
        {
            if (item.IsSeparator)
            {
                var sep = new Border
                {
                    Height = 2,
                    Margin = new Thickness(2, 4)
                };
                sep.Bind(Border.BackgroundProperty, sep.GetResourceObservable("BorderFloatingBrush"));
                panel.Children.Add(sep);
                continue;
            }

            var itemBorder = new Border
            {
                BorderThickness = new Thickness(2),
                BorderBrush = Brushes.Transparent,
                CornerRadius = new CornerRadius(4),
                Padding = new Thickness(8, 5),
                Background = Brushes.Transparent,
                Cursor = item.IsEnabled ? new Cursor(StandardCursorType.Hand) : Cursor.Default
            };

            var row = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto")
            };

            // Design rule: NEVER show icons in context menu
            var labelText = new TextBlock
            {
                Text = item.Label,
                FontSize = 13,
                VerticalAlignment = VerticalAlignment.Center
            };

            if (!item.IsEnabled)
            {
                labelText.Bind(TextBlock.ForegroundProperty, labelText.GetResourceObservable("TextSecondaryBrush"));
            }
            else if (item.IsDestructive)
            {
                labelText.Bind(TextBlock.ForegroundProperty, labelText.GetResourceObservable("StatusRedBrush"));
            }
            else
            {
                labelText.Bind(TextBlock.ForegroundProperty, labelText.GetResourceObservable("TextPrimaryBrush"));
            }

            Grid.SetColumn(labelText, 0);
            row.Children.Add(labelText);

            if (!string.IsNullOrEmpty(item.Shortcut))
            {
                var shortcutText = new TextBlock
                {
                    Text = item.Shortcut,
                    FontSize = 11,
                    Margin = new Thickness(16, 0, 0, 0),
                    VerticalAlignment = VerticalAlignment.Center
                };
                shortcutText.Bind(TextBlock.ForegroundProperty, shortcutText.GetResourceObservable("TextSecondaryBrush"));
                Grid.SetColumn(shortcutText, 1);
                row.Children.Add(shortcutText);
            }

            itemBorder.Child = row;

            if (item.IsEnabled)
            {
                itemBorder.PointerEntered += (_, _) =>
                {
                    itemBorder.Bind(Border.BorderBrushProperty, itemBorder.GetResourceObservable("BorderFloatingBrush"));
                };
                itemBorder.PointerExited += (_, _) =>
                {
                    itemBorder.BorderBrush = Brushes.Transparent;
                };
                itemBorder.PointerPressed += (_, e) =>
                {
                    e.Handled = true;
                    flyout?.Hide();
                    item.OnClick?.Invoke();
                };
            }

            panel.Children.Add(itemBorder);
        }

        var container = new Border
        {
            CornerRadius = new CornerRadius(8),
            BorderThickness = new Thickness(2),
            Padding = new Thickness(4),
            Child = panel,
            BoxShadow = new BoxShadows(new BoxShadow
            {
                Blur = 16,
                OffsetX = 0,
                OffsetY = 6,
                Color = Color.FromArgb(64, 15, 15, 15)
            })
        };
        container.Bind(Border.BackgroundProperty, container.GetResourceObservable("BgGlassBrush"));
        container.Bind(Border.BorderBrushProperty, container.GetResourceObservable("BorderFloatingBrush"));

        flyout = new Flyout
        {
            Content = container,
            Placement = PlacementMode.Pointer
        };

        flyout.FlyoutPresenterClasses.Add("sd-ctx-flyout");

        return flyout;
    }

    /// @brief Opens this menu when the target receives a right-button press.
    /// @param target Control to monitor for right-click input.
    public virtual void Attach(Control target)
    {
        target.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(target).Properties.IsRightButtonPressed)
            {
                e.Handled = true;
                ShowAt(target);
            }
        };
    }

    /// @brief Builds and displays this menu at the target control.
    /// @param target Control to which the menu is anchored.
    public virtual void ShowAt(Control target)
    {
        var flyout = BuildFlyout();
        flyout.ShowAt(target, true);
    }
}
