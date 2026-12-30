using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AppLib.Buttons;
using AppLib.ContextMenus;
using AppLib.Modals;
using AppLib.Switches;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using SilverDashboard.Core;
using SilverDashboard.Models;
using SilverDashboard.Services;
using SilverDashboard.Views;

namespace SilverDashboard.ViewModels;

/// @brief Presents quick-launch applications, pin slots, and application editing workflows.
public class QuickRunner : IWorkspaceContent, IDisposable
{
    private readonly AppState _state;
    private readonly Action<SmallModal> _showModal;
    private readonly ScrollViewer _scrollView;
    private readonly StackPanel _root;
    private readonly List<IDisposable> _renderedIconBitmaps = new();
    private readonly List<MusicPlayer> _musicWidgets = new();
    private bool _disposed;
    private bool _isActive;
    private bool _showMusic;

    public string Id => "quick_runner";
    public string Title => _state.T("sidebar_quick_runner");
    public string Icon => "🚀";
    public IBrush AccentBorderBrush => Setting.GetAccentBrush();

    /// @brief Creates the quick runner and subscribes to application and accent changes.
    /// @param state Shared application state.
    /// @param showModal Callback used to display application dialogs.
    public QuickRunner(AppState state, Action<SmallModal> showModal)
    {
        _state = state;
        _showModal = showModal;

        _root = new StackPanel
        {
            Spacing = 14,
            Margin = new Thickness(16)
        };

        _scrollView = new ScrollViewer
        {
            Content = _root,
            HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
            AllowAutoHide = false
        };

        _state.QuickAppsChanged += OnDataChanged;
        _state.MusicPinsChanged += OnDataChanged;
        Setting.AccentColorChanged += OnDataChanged;
    }

    /// @brief Gets the scrollable quick-runner view.
    /// @return Quick-runner control.
    public Control GetView() => _scrollView;

    /// @brief Rebuilds the view when the workspace activates this content.
    public void OnActivated()
    {
        if (_disposed)
            return;

        _isActive = true;
        _ = _state.EnsureQuickAppsLoadedAsync();
        _ = _state.EnsureMusicPinsLoadedAsync();
        Rebuild();
    }

    /// @brief Releases rendered bitmaps and music player widgets when leaving this view.
    public bool OnDeactivated()
    {
        if (_disposed || !_isActive)
            return true;

        _isActive = false;
        foreach (var widget in _musicWidgets) widget.Dispose();
        _musicWidgets.Clear();
        _root.Children.Clear();
        DisposeRenderedIconBitmaps();
        return true;
    }

    /// @brief Unsubscribes notifications and disposes generated icons and controls.
    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _state.QuickAppsChanged -= OnDataChanged;
        _state.MusicPinsChanged -= OnDataChanged;
        Setting.AccentColorChanged -= OnDataChanged;
        foreach (var widget in _musicWidgets) widget.Dispose();
        _musicWidgets.Clear();
        _root.Children.Clear();
        DisposeRenderedIconBitmaps();
        _scrollView.Content = null;
    }

    /// @brief Reconstructs pinned slots and the application list from current state.
    private void Rebuild()
    {
        if (_disposed)
            return;

        foreach (var widget in _musicWidgets) widget.Dispose();
        _musicWidgets.Clear();
        _root.Children.Clear();
        DisposeRenderedIconBitmaps();
        _root.Children.Add(UiHelpers.CreateText(_state.T("quickrunner_title"), 22, FontWeight.Bold));

        _root.Children.Add(BuildPinnedMusicWidget());

        // 8 pinned slots for LaunchDash
        var slotsPanel = new StackPanel { Spacing = 8 };
        slotsPanel.Children.Add(UiHelpers.CreateText(_state.T("quickrunner_pinned_title"), 15, FontWeight.SemiBold));
        slotsPanel.Children.Add(UiHelpers.CreateText(_state.T("quickrunner_pinned_hint"), 12, secondary: true));

        var slotsGrid = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,*,*,*"),
            RowDefinitions = new RowDefinitions("Auto,Auto"),
            ColumnSpacing = 8,
            RowSpacing = 8
        };

        for (var i = 0; i < QuickAppItem.MaxPinnedApps; i++)
        {
            var slotIndex = i;
            var assigned = _state.QuickApps.FirstOrDefault(a => a.PinnedSlot == slotIndex);

            var slotStack = new StackPanel { Spacing = 6 };

            if (assigned != null)
            {
                var icon = UiHelpers.CreateAppIcon(assigned.IconData, 28, _renderedIconBitmaps, useGenericSvgFallback: true);
                var name = UiHelpers.CreateText(assigned.Name, 13, FontWeight.Medium);
                name.TextWrapping = TextWrapping.NoWrap;
                name.TextTrimming = TextTrimming.CharacterEllipsis;
                name.VerticalAlignment = VerticalAlignment.Center;

                var appDetails = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*"),
                    ColumnSpacing = 8,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { icon, name }
                };
                Grid.SetColumn(name, 1);
                var slotNumber = UiHelpers.CreateText($"#{slotIndex + 1}", 11, FontWeight.SemiBold, secondary: true);
                slotNumber.VerticalAlignment = VerticalAlignment.Center;

                var unpinBtn = new CancelButton(string.Empty)
                {
                    Width = 26,
                    Height = 26,
                    MinWidth = 26,
                    Padding = new Thickness(3),
                    VerticalAlignment = VerticalAlignment.Center
                };
                unpinBtn.SetIconControl(AppIconService.CreateImage("pin", 16));
                ToolTip.SetTip(unpinBtn, _state.T("quickrunner_unpin"));
                unpinBtn.Click += (_, _) =>
                {
                    assigned.PinnedSlot = null;
                    _state.SaveAndNotifyQuickApps();
                };

                var slotHeader = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
                    ColumnSpacing = 8,
                    Children = { appDetails, slotNumber, unpinBtn }
                };
                Grid.SetColumn(slotNumber, 1);
                Grid.SetColumn(unpinBtn, 2);
                slotStack.Children.Add(slotHeader);
            }
            else
            {
                slotStack.Children.Add(UiHelpers.CreateText($"#{slotIndex + 1}", 11, FontWeight.SemiBold, secondary: true));
                slotStack.Children.Add(UiHelpers.CreateText(_state.T("quickrunner_slot_empty"), 12, secondary: true));
            }

            var slotBox = UiHelpers.CreateBox(slotStack, 10);
            Grid.SetRow(slotBox, i / 4);
            Grid.SetColumn(slotBox, i % 4);
            slotsGrid.Children.Add(slotBox);
        }

        slotsPanel.Children.Add(slotsGrid);
        _root.Children.Add(UiHelpers.CreateBox(slotsPanel, 14, Setting.GetAccentBrush()));

        var actionsRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var addButton = new AllowButton(_state.T("quickrunner_add_title"));
        addButton.Click += (_, _) => ShowCreateAppModal();
        var addMusicButton = new AllowButton(_state.T("quickrunner_add_music"));
        addMusicButton.Click += async (_, _) => await AddMusicAsync();
        actionsRow.Children.Add(addButton);
        actionsRow.Children.Add(addMusicButton);
        _root.Children.Add(actionsRow);

        var librarySwitch = new BoxSwich()
            .AddTab(_state.T("quickrunner_all_title"), BuildAppsList())
            .AddTab(_state.T("quickrunner_all_music"), BuildMusicList());
        librarySwitch.SelectedIndex = _showMusic ? 1 : 0;
        librarySwitch.SelectedIndexChanged += (_, index) => _showMusic = index == 1;
        _root.Children.Add(librarySwitch);
    }

    /// @brief Builds the list of all configured quick-launch applications.
    /// @return Control containing the application rows or an empty-state message.
    private Control BuildAppsList()
    {
        var listPanel = new StackPanel { Spacing = 8 };

        if (_state.QuickApps.Count == 0)
        {
            listPanel.Children.Add(UiHelpers.CreateText(_state.T("quickrunner_empty"), 13, secondary: true));
            return listPanel;
        }

        foreach (var app in _state.QuickApps.ToList())
        {
            var info = new StackPanel
            {
                Spacing = 2,
                Children =
                {
                    UiHelpers.CreateText(app.Name, 14, FontWeight.SemiBold),
                    UiHelpers.CreateText(string.IsNullOrEmpty(app.Arguments) ? app.Path : $"{app.Path} {app.Arguments}", 12, secondary: true)
                }
            };

            var runBtn = new AllowButton(_state.T("btn_run"));
            runBtn.SetIconControl(AppIconService.CreateImage("play", 16));
            runBtn.Click += (_, _) => _state.LaunchApp(app);

            Button pinBtn;
            if (app.PinnedSlot.HasValue)
            {
                var cancelPinButton = new CancelButton(string.Empty)
                {
                    Width = 28,
                    Height = 28,
                    MinWidth = 28,
                    Padding = new Thickness(4)
                };
                cancelPinButton.SetIconControl(AppIconService.CreateImage("pin", 16));
                pinBtn = cancelPinButton;
            }
            else
            {
                var regularPinButton = new OnlyIconButton(string.Empty, _state.T("quickrunner_pin"))
                {
                    Density = SidebarButtonDensity.Compact
                };
                regularPinButton.SetIconControl(AppIconService.CreateImage("pin", 16));
                pinBtn = regularPinButton;
            }
            ToolTip.SetTip(pinBtn, _state.T(app.PinnedSlot.HasValue ? "quickrunner_unpin" : "quickrunner_pin"));
            pinBtn.Click += (_, _) =>
            {
                if (app.PinnedSlot.HasValue)
                {
                    app.PinnedSlot = null;
                    _state.SaveAndNotifyQuickApps();
                    return;
                }

                var usedSlots = _state.QuickApps.Where(a => a.PinnedSlot.HasValue).Select(a => a.PinnedSlot!.Value).ToHashSet();
                var freeSlot = Enumerable.Range(0, QuickAppItem.MaxPinnedApps).FirstOrDefault(s => !usedSlots.Contains(s), -1);
                if (freeSlot == -1)
                {
                    ErrorHandler.ShowError("PIN_LIMIT");
                    return;
                }

                app.PinnedSlot = freeSlot;
                _state.SaveAndNotifyQuickApps();
            };

            var optionsBtn = new OnlyIconButton(string.Empty, _state.T("quickrunner_app_options"))
            {
                Density = SidebarButtonDensity.Compact
            };
            optionsBtn.SetIconControl(AppIconService.CreateImage("context_horizontal", 16));
            var optionsMenu = new MenuContext();
            optionsMenu
                .AddItem(_state.T("btn_edit"), () => ShowCreateAppModal(app))
                .AddSeparator()
                .AddItem(_state.T("btn_delete"), () => ShowDeleteAppConfirmation(app), isDestructive: true);
            optionsBtn.Click += (_, _) => optionsMenu.ShowAt(optionsBtn);

            var actions = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 6,
                VerticalAlignment = VerticalAlignment.Center,
                Children = { runBtn, pinBtn, optionsBtn }
            };

            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
            var details = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
            Grid.SetColumn(info, 1);
            details.Children.Add(UiHelpers.CreateAppIcon(app.IconData, 36, _renderedIconBitmaps, useGenericSvgFallback: true));
            details.Children.Add(info);
            Grid.SetColumn(details, 0);
            Grid.SetColumn(actions, 1);
            row.Children.Add(details);
            row.Children.Add(actions);

            listPanel.Children.Add(UiHelpers.CreateBox(row, 10));
        }

        return listPanel;
    }

    private Control BuildMusicList()
    {
        var panel = new StackPanel { Spacing = 8 };
        if (_state.MusicPins.Count == 0)
            panel.Children.Add(UiHelpers.CreateText(_state.T("quickrunner_music_library_empty"), 13, secondary: true));
        else
        {
            foreach (var pin in _state.MusicPins.ToList())
            {
                var name = Path.GetFileName(pin.Path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
                var info = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        UiHelpers.CreateText(name, 14, FontWeight.SemiBold),
                        UiHelpers.CreateText(pin.Path, 12, secondary: true)
                    }
                };
                var details = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), ColumnSpacing = 10 };
                var musicIcon = AppIconService.CreateImage("note", 28);
                void ApplyMusicIconTint()
                {
                    if (Application.Current?.TryGetResource(
                            "TextPrimaryBrush",
                            musicIcon.ActualThemeVariant,
                            out var resource) == true &&
                        resource is SolidColorBrush brush)
                    {
                        musicIcon.SetIconTint(brush);
                    }
                }
                musicIcon.ActualThemeVariantChanged += (_, _) => ApplyMusicIconTint();
                musicIcon.AttachedToVisualTree += (_, _) => ApplyMusicIconTint();
                ApplyMusicIconTint();
                details.Children.Add(musicIcon);
                Grid.SetColumn(info, 1);
                details.Children.Add(info);

                Button pinButton;
                if (pin.IsPinned)
                {
                    var cancelPinButton = new CancelButton(string.Empty)
                    {
                        Width = 28,
                        Height = 28,
                        MinWidth = 28,
                        Padding = new Thickness(4)
                    };
                    cancelPinButton.SetIconControl(AppIconService.CreateImage("pin", 16));
                    pinButton = cancelPinButton;
                }
                else
                {
                    var regularPinButton = new OnlyIconButton(string.Empty, _state.T("quickrunner_pin"))
                    {
                        Density = SidebarButtonDensity.Compact
                    };
                    regularPinButton.SetIconControl(AppIconService.CreateImage("pin", 16));
                    pinButton = regularPinButton;
                }
                ToolTip.SetTip(pinButton, _state.T(pin.IsPinned ? "quickrunner_unpin" : "quickrunner_pin"));
                pinButton.Click += (_, _) =>
                {
                    if (!pin.IsPinned && _state.MusicPins.Any(item => item.IsPinned))
                    {
                        ErrorHandler.ShowError("MUSIC_PIN_LIMIT");
                        return;
                    }

                    pin.IsPinned = !pin.IsPinned;
                    _state.SaveAndNotifyMusicPins();
                };

                var optionsButton = new OnlyIconButton(string.Empty, _state.T("quickrunner_music_options"))
                {
                    Density = SidebarButtonDensity.Compact
                };
                optionsButton.SetIconControl(AppIconService.CreateImage("context_horizontal", 16));
                var optionsMenu = new MenuContext();
                optionsMenu
                    .AddItem(_state.T("btn_edit"), () => ShowEditMusicSource(pin))
                    .AddSeparator()
                    .AddItem(_state.T("btn_delete"), () => ShowDeleteMusicConfirmation(pin), isDestructive: true);
                optionsButton.Click += (_, _) => optionsMenu.ShowAt(optionsButton);

                var actions = new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 6,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children = { pinButton, optionsButton }
                };
                var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), ColumnSpacing = 12 };
                Grid.SetColumn(actions, 1);
                row.Children.Add(details);
                row.Children.Add(actions);
                panel.Children.Add(UiHelpers.CreateBox(row, 10));
            }
        }
        return panel;
    }

    private void ShowDeleteMusicConfirmation(MusicPinItem item)
    {
        var displayName = Path.GetFileName(item.Path.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));
        _showModal(SmallModal.CreateConfirm(
            _state.T("quickrunner_music_delete_title"),
            string.Format(_state.T("quickrunner_music_delete_message"), displayName),
            _state.T("btn_delete"),
            _state.T("btn_cancel"),
            () =>
            {
                _state.MusicPins.Remove(item);
                _state.SaveAndNotifyMusicPins();
            }));
    }

    private void ShowEditMusicSource(MusicPinItem item)
    {
        var top = TopLevel.GetTopLevel(_scrollView);
        if (top?.StorageProvider == null) return;
        var pickFile = new AllowButton(_state.T("quickrunner_music_choose_file"));
        var pickFolder = new AllowButton(_state.T("quickrunner_music_choose_folder"));
        var cancel = new CancelButton(_state.T("btn_cancel"));
        SmallModal? modal = null;
        modal = new SmallModal(_state.T("quickrunner_music_edit_title"),
            UiHelpers.CreateText(_state.T("quickrunner_music_picker_hint"), 13),
            buttons: new Control[] { pickFile, pickFolder, cancel });
        _showModal(modal);
        cancel.Click += (_, _) => modal.Close();
        pickFile.Click += async (_, _) =>
        {
            modal.Close();
            var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = _state.T("quickrunner_music_choose_file"),
                AllowMultiple = false,
                FileTypeFilter = new[] { new FilePickerFileType("Audio") { Patterns = new[] { "*.wav", "*.mp3", "*.flac", "*.ogg" } } }
            });
            if (files.Count == 0) return;
            item.Path = files[0].Path.LocalPath;
            item.IsFolder = false;
            _state.SaveAndNotifyMusicPins();
        };
        pickFolder.Click += async (_, _) =>
        {
            modal.Close();
            var folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = _state.T("quickrunner_music_choose_folder"),
                AllowMultiple = false
            });
            if (folders.Count == 0) return;
            item.Path = folders[0].Path.LocalPath;
            item.IsFolder = true;
            _state.SaveAndNotifyMusicPins();
        };
    }

    private Border BuildPinnedMusicWidget()
    {
        var panel = new StackPanel { Spacing = 8 };
        panel.Children.Add(UiHelpers.CreateText(_state.T("quickrunner_pinned_music_title"), 15, FontWeight.SemiBold));
        if (!_state.MusicPins.Any(item => item.IsPinned))
        {
            panel.Children.Add(UiHelpers.CreateText(_state.T("quickrunner_music_none_pinned"), 12, secondary: true));
        }
        else
        {
            var playerWidget = new MusicPlayer(_state, framed: false, showTitle: false);
            _musicWidgets.Add(playerWidget);
            panel.Children.Add(playerWidget);
        }
        return UiHelpers.CreateBox(panel, 12, Setting.GetAccentBrush());
    }

    private async System.Threading.Tasks.Task AddMusicAsync()
    {
        var top = TopLevel.GetTopLevel(_scrollView);
        if (top?.StorageProvider == null) return;
        var pickFile = new AllowButton(_state.T("quickrunner_music_choose_file"));
        var pickFolder = new AllowButton(_state.T("quickrunner_music_choose_folder"));
        var cancel = new CancelButton(_state.T("btn_cancel"));
        SmallModal? modal = null;
        modal = new SmallModal(_state.T("quickrunner_add_music"),
            UiHelpers.CreateText(_state.T("quickrunner_music_picker_hint"), 13),
            buttons: new Control[] { pickFile, pickFolder, cancel });
        _showModal(modal);
        cancel.Click += (_, _) => modal.Close();
        pickFile.Click += async (_, _) =>
        {
            modal.Close();
            var files = await top.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = _state.T("quickrunner_music_choose_file"), AllowMultiple = true,
                FileTypeFilter = new[] { new FilePickerFileType("Audio") { Patterns = new[] { "*.wav", "*.mp3", "*.flac", "*.ogg" } } }
            });
            foreach (var file in files) _state.MusicPins.Add(new MusicPinItem { Path = file.Path.LocalPath, IsPinned = false });
            if (files.Count > 0) _state.SaveAndNotifyMusicPins();
        };
        pickFolder.Click += async (_, _) =>
        {
            modal.Close();
            var folders = await top.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = _state.T("quickrunner_music_choose_folder"), AllowMultiple = true
            });
            foreach (var folder in folders) _state.MusicPins.Add(new MusicPinItem { Path = folder.Path.LocalPath, IsFolder = true, IsPinned = false });
            if (folders.Count > 0) _state.SaveAndNotifyMusicPins();
        };
    }

    /// @brief Prompts before removing an application from quick-launch state.
    /// @param app Application selected for deletion.
    private void ShowDeleteAppConfirmation(QuickAppItem app)
    {
        _showModal(SmallModal.CreateConfirm(
            _state.T("quickrunner_delete_confirm_title"),
            string.Format(_state.T("quickrunner_delete_confirm_msg"), app.Name),
            _state.T("btn_delete"),
            _state.T("btn_cancel"),
            () =>
            {
                _state.QuickApps.Remove(app);
                _state.SaveAndNotifyQuickApps();
            }));
    }

    /// @brief Opens an application form for adding or editing a quick-launch entry.
    /// @param appToEdit Existing application to edit, or null to create a new entry.
    private void ShowCreateAppModal(QuickAppItem? appToEdit = null)
    {
        var nameInput = UiHelpers.CreateInput(
            _state,
            _state.T("quickrunner_app_name_placeholder"),
            appToEdit?.Name ?? string.Empty);
        var pathInput = UiHelpers.CreateInput(
            _state,
            _state.T("quickrunner_app_path_placeholder"),
            appToEdit?.Path ?? string.Empty);
        var argsInput = UiHelpers.CreateInput(_state, "--flag", appToEdit?.Arguments ?? string.Empty);
        var iconStatus = UiHelpers.CreateText(
            _state.T(appToEdit?.IconData == null ? "quickrunner_icon_default" : "quickrunner_icon_current"),
            12,
            secondary: true);
        byte[]? selectedIcon = appToEdit?.IconData;
        var defaultIcon = AppIconService.CreateImage("image", 48);
        var iconPreview = new Image
        {
            Width = 48,
            Height = 48,
            Stretch = Stretch.Uniform,
            Source = defaultIcon.Source
        };
        var iconSelectionFailed = false;
        Bitmap? previewBitmap = null;
        SmallModal? modal = null;
        var previewingDefaultIcon = true;

        /// @brief Refreshes the default icon tint when the theme changes.
        void RefreshDefaultIcon()
        {
            if (Application.Current?.TryGetResource(
                    "TextPrimaryBrush",
                    iconPreview.ActualThemeVariant,
                    out var resource) == true &&
                resource is SolidColorBrush brush)
            {
                defaultIcon.SetIconTint(brush);
            }

            if (previewingDefaultIcon)
                iconPreview.Source = defaultIcon.Source;
        }

        iconPreview.ActualThemeVariantChanged += (_, _) => RefreshDefaultIcon();
        iconPreview.AttachedToVisualTree += (_, _) => RefreshDefaultIcon();

        /// @brief Recreates the preview bitmap from the currently selected icon data.
        void RefreshIconPreview()
        {
            var nextBitmap = QuickAppIconService.CreateBitmap(selectedIcon);
            var previousBitmap = previewBitmap;
            previewBitmap = nextBitmap;
            previewingDefaultIcon = nextBitmap == null;
            if (previewingDefaultIcon)
                RefreshDefaultIcon();
            else
                iconPreview.Source = nextBitmap;
            previousBitmap?.Dispose();
        }

        RefreshIconPreview();

        var chooseIcon = new StandardButton(_state.T("quickrunner_icon_browse"));
        chooseIcon.Click += async (_, _) =>
        {
            var topLevel = TopLevel.GetTopLevel(_scrollView);
            if (topLevel == null)
            {
                ErrorHandler.ShowError("ICON_PICKER");
                return;
            }

            IReadOnlyList<IStorageFile> files;
            try
            {
                files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
                {
                    AllowMultiple = false,
                    FileTypeFilter =
                    [
                        new FilePickerFileType(_state.T("quickrunner_app_icon"))
                        {
                            Patterns = ["*.png", "*.jpg", "*.jpeg", "*.svg"]
                        }
                    ]
                });
            }
            catch (Exception ex)
            {
                ErrorHandler.ShowError("ICON_PICKER", ex.Message);
                return;
            }

            var file = files.FirstOrDefault();
            if (file == null)
                return;

            var filePath = file.TryGetLocalPath();
            if (string.IsNullOrWhiteSpace(filePath))
            {
                ErrorHandler.ShowError("ICON_PICKER");
                return;
            }

            try
            {
                selectedIcon = QuickAppIconService.LoadIconFile(filePath);
                iconSelectionFailed = selectedIcon == null;
                if (iconSelectionFailed)
                    ErrorHandler.ShowError("ICON_LOAD");
                else
                    iconStatus.Text = Path.GetFileName(filePath);
                RefreshIconPreview();
            }
            catch (Exception ex)
            {
                selectedIcon = null;
                iconSelectionFailed = true;
                iconStatus.Text = _state.T("quickrunner_icon_default");
                RefreshIconPreview();
                ErrorHandler.ShowError("ICON_LOAD", ex.Message);
            }
        };

        var clearIcon = new StandardButton(_state.T("quickrunner_icon_clear"));
        clearIcon.Click += (_, _) =>
        {
            selectedIcon = null;
            iconSelectionFailed = false;
            iconStatus.Text = _state.T("quickrunner_icon_default");
            RefreshIconPreview();
        };

        var iconRow = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 10,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new Border
                {
                    Width = 56,
                    Height = 56,
                    Padding = new Thickness(4),
                    Child = iconPreview
                },
                new StackPanel
                {
                    Spacing = 6,
                    Children =
                    {
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 6,
                            Children = { chooseIcon, clearIcon }
                        },
                        iconStatus
                    }
                }
            }
        };

        var content = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                UiHelpers.CreateText(_state.T("quickrunner_app_name"), 12, secondary: true),
                nameInput,
                UiHelpers.CreateText(_state.T("quickrunner_app_path"), 12, secondary: true),
                pathInput,
                UiHelpers.CreateText(_state.T("quickrunner_app_args"), 12, secondary: true),
                argsInput,
                UiHelpers.CreateText(_state.T("quickrunner_app_icon"), 12, secondary: true),
                iconRow
            }
        };

        var cancelButton = new CancelButton(_state.T("btn_cancel"));
        cancelButton.SetIconControl(AppIconService.CreateImage("close", 16));
        cancelButton.Click += (_, _) => modal?.Close();
        var addButton = new AllowButton(_state.T("btn_add"));
        addButton.Click += (_, _) =>
        {
            var name = (nameInput.Text ?? string.Empty).Trim();
            var path = (pathInput.Text ?? string.Empty).Trim();
            if (string.IsNullOrEmpty(name))
            {
                ErrorHandler.ShowError("EMPTY_NAME");
                return;
            }
            if (string.IsNullOrEmpty(path))
            {
                ErrorHandler.ShowError("EMPTY_PATH");
                return;
            }

            var iconData = selectedIcon;
            if (iconData == null && !iconSelectionFailed)
            {
                var errorReported = false;
                try
                {
                    iconData = QuickAppIconService.LoadTargetIcon(path);
                }
                catch (Exception ex)
                {
                    ErrorHandler.ShowError("ICON_LOAD", ex.Message);
                    errorReported = true;
                }

                if (iconData == null && !errorReported)
                    ErrorHandler.ShowError("ICON_LOAD");
            }

            if (appToEdit == null)
            {
                _state.QuickApps.Add(new QuickAppItem
                {
                    Name = name,
                    Path = path,
                    Arguments = (argsInput.Text ?? string.Empty).Trim(),
                    IconData = iconData
                });
            }
            else
            {
                appToEdit.Name = name;
                appToEdit.Path = path;
                appToEdit.Arguments = (argsInput.Text ?? string.Empty).Trim();
                appToEdit.IconData = iconData;
            }

            _state.SaveAndNotifyQuickApps();
            modal?.Close();
        };

        var modalTitle = appToEdit == null
            ? _state.T("quickrunner_add_title")
            : _state.T("quickrunner_app_settings");
        if (appToEdit != null)
            addButton.Text = _state.T("btn_save");

        modal = new SmallModal(modalTitle, content, 440, 560, cancelButton, addButton);
        modal.Closed += (_, _) =>
        {
            previewingDefaultIcon = true;
            RefreshDefaultIcon();
            previewBitmap?.Dispose();
            previewBitmap = null;
        };
        _showModal(modal);
    }

    /// @brief Rebuilds the view after application or accent data changes.
    private void OnDataChanged(object? sender, EventArgs e)
    {
        if (_isActive)
            Rebuild();
    }

    /// @brief Disposes and removes all rendered icon bitmaps owned by this view.
    private void DisposeRenderedIconBitmaps()
    {
        foreach (var bitmap in _renderedIconBitmaps)
            bitmap.Dispose();
        _renderedIconBitmaps.Clear();
    }

}
