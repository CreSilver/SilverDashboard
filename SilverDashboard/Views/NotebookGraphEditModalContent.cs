using System;
using System.Collections.Generic;
using System.Linq;
using AppLib.Buttons;
using AppLib.Modals;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using SilverDashboard.Models;
using SilverDashboard.Services;
using SilverDashboard.ViewModels;

namespace SilverDashboard.Views;

/// @brief Builds the editor modal for notebook graph type, minimum value, and data entries.
public static class NotebookGraphEditModalContent
{
    private sealed class PointDraft
    {
        public string Label { get; set; } = string.Empty;
        public double X { get; set; }
        public double Y { get; set; }
    }

    /// @brief Creates an editor modal for a notebook graph block.
    /// @param state Shared application state and localization.
    /// @param block Notebook graph block being edited.
    /// @param onSaved Callback invoked with the updated title, graph type, min value, and data points.
    /// @return Configured graph-edit modal.
    public static SmallModal Create(
        AppState state,
        NotebookBlock block,
        Action<string, NotebookGraphType, double, List<NotebookGraphPoint>> onSaved)
    {
        var drafts = block.GraphPoints
            .Select(p => new PointDraft { Label = p.Label, X = p.X, Y = p.Y })
            .ToList();
        if (drafts.Count == 0)
        {
            drafts.Add(new PointDraft { Label = "A", X = 1, Y = 10 });
            drafts.Add(new PointDraft { Label = "B", X = 2, Y = 25 });
            drafts.Add(new PointDraft { Label = "C", X = 3, Y = 18 });
        }

        var titleInput = UiHelpers.CreateInput(
            state,
            state.T("notebook_graph_title_placeholder"),
            block.GraphTitle);

        var typeCombo = new ComboBox
        {
            ItemsSource = new[]
            {
                state.T("notebook_graph_type_scatter"),
                state.T("notebook_graph_type_bar"),
                state.T("notebook_graph_type_pie")
            },
            SelectedIndex = block.GraphType switch
            {
                NotebookGraphType.Scatter => 0,
                NotebookGraphType.Bar => 1,
                NotebookGraphType.Pie => 2,
                _ => 1
            },
            HorizontalAlignment = HorizontalAlignment.Stretch
        };
        typeCombo.Classes.Add("sd-combo");

        var minValueInput = new NumericUpDown
        {
            Minimum = -1_000_000,
            Maximum = 1_000_000,
            Increment = 1,
            Value = (decimal)block.GraphMinValue,
            FormatString = "0.##",
            HorizontalAlignment = HorizontalAlignment.Stretch
        };

        var minValueSection = new StackPanel
        {
            Spacing = 4,
            Children =
            {
                UiHelpers.CreateText(state.T("notebook_graph_min_value"), 13),
                minValueInput
            }
        };

        var rowsPanel = new StackPanel { Spacing = 6 };

        NotebookGraphType GetSelectedType() => typeCombo.SelectedIndex switch
        {
            0 => NotebookGraphType.Scatter,
            2 => NotebookGraphType.Pie,
            _ => NotebookGraphType.Bar
        };

        void RebuildRows()
        {
            var graphType = GetSelectedType();
            minValueSection.IsVisible = graphType != NotebookGraphType.Pie;
            rowsPanel.Children.Clear();

            for (var i = 0; i < drafts.Count; i++)
            {
                var draft = drafts[i];
                var removeBtn = new OnlyIconButton(string.Empty, state.T("notebook_graph_remove_point"))
                {
                    Density = SidebarButtonDensity.Compact,
                    VerticalAlignment = VerticalAlignment.Center
                };
                removeBtn.SetIconControl(AppIconService.CreateImage("trash", 14));
                removeBtn.Click += (_, _) =>
                {
                    drafts.Remove(draft);
                    RebuildRows();
                };

                Grid rowGrid;
                if (graphType == NotebookGraphType.Scatter)
                {
                    var xInput = new NumericUpDown
                    {
                        Minimum = -1_000_000,
                        Maximum = 1_000_000,
                        Increment = 1,
                        Value = (decimal)draft.X,
                        FormatString = "0.##",
                        PlaceholderText = "X"
                    };
                    xInput.ValueChanged += (_, _) => draft.X = (double)(xInput.Value ?? 0);

                    var yInput = new NumericUpDown
                    {
                        Minimum = -1_000_000,
                        Maximum = 1_000_000,
                        Increment = 1,
                        Value = (decimal)draft.Y,
                        FormatString = "0.##",
                        PlaceholderText = "Y"
                    };
                    yInput.ValueChanged += (_, _) => draft.Y = (double)(yInput.Value ?? 0);

                    rowGrid = new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("*,*,Auto"),
                        ColumnSpacing = 6,
                        Children = { xInput, yInput, removeBtn }
                    };
                    Grid.SetColumn(xInput, 0);
                    Grid.SetColumn(yInput, 1);
                    Grid.SetColumn(removeBtn, 2);
                }
                else
                {
                    var labelInput = UiHelpers.CreateInput(
                        state,
                        state.T("notebook_graph_label_placeholder"),
                        draft.Label);
                    labelInput.TextChanged += (_, _) => draft.Label = labelInput.Text ?? string.Empty;

                    var valueInput = new NumericUpDown
                    {
                        Minimum = graphType == NotebookGraphType.Pie ? 0 : -1_000_000,
                        Maximum = 1_000_000,
                        Increment = 1,
                        Value = (decimal)(graphType == NotebookGraphType.Pie ? Math.Max(0, draft.Y) : draft.Y),
                        FormatString = "0.##",
                        PlaceholderText = state.T("notebook_graph_value")
                    };
                    valueInput.ValueChanged += (_, _) => draft.Y = (double)(valueInput.Value ?? 0);

                    rowGrid = new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("1.2*,1*,Auto"),
                        ColumnSpacing = 6,
                        Children = { labelInput, valueInput, removeBtn }
                    };
                    Grid.SetColumn(labelInput, 0);
                    Grid.SetColumn(valueInput, 1);
                    Grid.SetColumn(removeBtn, 2);
                }

                rowsPanel.Children.Add(rowGrid);
            }
        }

        typeCombo.SelectionChanged += (_, _) => RebuildRows();

        var addPointBtn = new StandardButton($"+ {state.T("notebook_graph_add_point")}")
        {
            HorizontalAlignment = HorizontalAlignment.Left
        };
        addPointBtn.Click += (_, _) =>
        {
            var nextIndex = drafts.Count + 1;
            drafts.Add(new PointDraft
            {
                Label = nextIndex.ToString(),
                X = nextIndex,
                Y = 10
            });
            RebuildRows();
        };

        RebuildRows();

        var body = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        UiHelpers.CreateText(state.T("notebook_graph_title"), 13, FontWeight.SemiBold),
                        titleInput
                    }
                },
                new StackPanel
                {
                    Spacing = 4,
                    Children =
                    {
                        UiHelpers.CreateText(state.T("notebook_graph_type"), 13, FontWeight.SemiBold),
                        typeCombo
                    }
                },
                minValueSection,
                new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        UiHelpers.CreateText(state.T("notebook_graph_values"), 13, FontWeight.SemiBold),
                        rowsPanel,
                        addPointBtn
                    }
                }
            }
        };

        var bodyScroll = new ScrollViewer
        {
            Content = body,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            AllowAutoHide = false,
            MaxHeight = 440
        };

        SmallModal? modal = null;
        var cancelButton = new CancelButton(state.T("btn_cancel"));
        cancelButton.Click += (_, _) => modal?.Close();

        var saveButton = new AllowButton(state.T("btn_save"));
        saveButton.Click += (_, _) =>
        {
            var selectedType = GetSelectedType();
            var points = drafts
                .Select(d => new NotebookGraphPoint
                {
                    Label = d.Label.Trim(),
                    X = d.X,
                    Y = selectedType == NotebookGraphType.Pie ? Math.Max(0, d.Y) : d.Y
                })
                .ToList();

            var minVal = selectedType == NotebookGraphType.Pie
                ? 0
                : (double)(minValueInput.Value ?? 0);

            onSaved(titleInput.Text?.Trim() ?? string.Empty, selectedType, minVal, points);
            modal?.Close();
        };

        modal = new SmallModal(
            state.T("notebook_graph_edit_title"),
            bodyScroll,
            460,
            560,
            cancelButton,
            saveButton);
        return modal;
    }
}
