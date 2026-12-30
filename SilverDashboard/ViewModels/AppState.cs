using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using AppLib.Localization;
using Avalonia.Threading;
using SilverDashboard.Core;
using SilverDashboard.Models;
using SilverDashboard.Services;

namespace SilverDashboard.ViewModels;

/// @brief Holds shared application data and coordinates persistence, navigation, and notifications.
public class AppState : IDisposable
{
    private Task? _quickAppsLoadTask;
    private Task? _musicPinsLoadTask;
    private Task? _todosLoadTask;

    public Localization Localization { get; }
    public List<QuickAppItem> QuickApps { get; private set; }
    public List<MusicPinItem> MusicPins { get; private set; }
    public MusicPlaybackService MusicPlayback { get; }
    public List<TodoItem> Todos { get; private set; }
    public List<NotebookData> Notebooks { get; private set; }
    public bool QuickAppsLoaded { get; private set; }
    public bool MusicPinsLoaded { get; private set; }
    public bool TodosLoaded { get; private set; }
    public bool NotebookCatalogLoaded { get; private set; }

    public event EventHandler? QuickAppsChanged;
    public event EventHandler? MusicPinsChanged;
    public event EventHandler? TodosChanged;
    public event EventHandler? NotebooksChanged;
    public event EventHandler<string>? RequestNavigate;

    /// @brief Loads shared data and prepares the notebook catalog state.
    /// @param localization Localization service used by the view models.
    public AppState(Localization localization)
    {
        Localization = localization;
        QuickApps = new List<QuickAppItem>();
        MusicPins = new List<MusicPinItem>();
        MusicPlayback = new MusicPlaybackService();
        Todos = new List<TodoItem>();
        Notebooks = new List<NotebookData>();
    }

    /// @brief Resolves a phrase through the configured localization service.
    /// @param code Localization phrase key.
    /// @return Localized phrase text.
    public string T(string code) => Localization.GetPhrase(code);

    public void Dispose() => MusicPlayback.Dispose();

    /// @brief Lazily loads tasks, pinned apps, and music pins off the UI thread.
    public Task InitializeDashboardDataAsync() =>
        Task.WhenAll(
            EnsureQuickAppsLoadedAsync(),
            EnsureMusicPinsLoadedAsync(),
            EnsureTodosLoadedAsync());

    /// @brief Lazily loads quick-launch applications once off the UI thread.
    public Task EnsureQuickAppsLoadedAsync()
    {
        if (QuickAppsLoaded)
            return Task.CompletedTask;

        return _quickAppsLoadTask ??= LoadQuickAppsCoreAsync();
    }

    /// @brief Lazily loads pinned music sources once off the UI thread and initializes playback sources.
    public Task EnsureMusicPinsLoadedAsync()
    {
        if (MusicPinsLoaded)
            return Task.CompletedTask;

        return _musicPinsLoadTask ??= LoadMusicPinsCoreAsync();
    }

    /// @brief Lazily loads to-do items once off the UI thread.
    public Task EnsureTodosLoadedAsync()
    {
        if (TodosLoaded)
            return Task.CompletedTask;

        return _todosLoadTask ??= LoadTodosCoreAsync();
    }

    private async Task LoadQuickAppsCoreAsync()
    {
        var loaded = await Task.Run(DataStore.LoadQuickApps).ConfigureAwait(false);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            QuickApps = loaded;
            QuickAppsLoaded = true;
            QuickAppsChanged?.Invoke(this, EventArgs.Empty);
        });
    }

    private async Task LoadMusicPinsCoreAsync()
    {
        var loaded = await Task.Run(() =>
        {
            var pins = DataStore.LoadMusicPins();
            var existingPinnedMusic = pins.Where(item => item.IsPinned).ToList();
            if (existingPinnedMusic.Count > 1)
            {
                foreach (var item in existingPinnedMusic.Skip(1))
                    item.IsPinned = false;
                DataStore.SaveMusicPins(pins);
            }
            return pins;
        }).ConfigureAwait(false);

        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            MusicPins = loaded;
            MusicPinsLoaded = true;
            _ = MusicPlayback.SetSourcesAsync(MusicPins);
            MusicPinsChanged?.Invoke(this, EventArgs.Empty);
        });
    }

    private async Task LoadTodosCoreAsync()
    {
        var loaded = await Task.Run(DataStore.LoadTodos).ConfigureAwait(false);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            Todos = loaded;
            TodosLoaded = true;
            TodosChanged?.Invoke(this, EventArgs.Empty);
        });
    }

    /// @brief Loads the notebook catalog off the UI thread and publishes it on the UI thread.
    public async Task InitializeNotebookCatalogAsync()
    {
        var result = await Task.Run(DataStore.LoadNotebookCatalog).ConfigureAwait(false);
        await Dispatcher.UIThread.InvokeAsync(() =>
        {
            Notebooks = result.Notebooks;
            NotebookCatalogLoaded = true;
            if (result.Errors.Count > 0)
            {
                ErrorHandler.ShowError(
                    "DATA_LOAD",
                    string.Join(Environment.NewLine, result.Errors),
                    "Notebook catalog initialization");
            }

            NotebooksChanged?.Invoke(this, EventArgs.Empty);
        });
    }

    /// @brief Persists quick-launch applications and notifies subscribers.
    public void SaveAndNotifyQuickApps()
    {
        DataStore.SaveQuickApps(QuickApps);
        QuickAppsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void SaveAndNotifyMusicPins()
    {
        DataStore.SaveMusicPins(MusicPins);
        _ = MusicPlayback.SetSourcesAsync(MusicPins);
        MusicPinsChanged?.Invoke(this, EventArgs.Empty);
    }

    /// @brief Persists to-do items and notifies subscribers.
    public void SaveAndNotifyTodos()
    {
        DataStore.SaveTodos(Todos);
        TodosChanged?.Invoke(this, EventArgs.Empty);
    }

    /// @brief Loads notebook content and reconciles stale catalog metadata.
    /// @param metadata Catalog entry identifying the notebook.
    /// @return Loaded notebook, or null when the file is missing or unreadable.
    public NotebookData? LoadNotebook(NotebookData metadata)
    {
        var notebook = DataStore.LoadNotebook(metadata, out var metadataChanged, out var missing);
        if (missing)
        {
            Notebooks.Remove(metadata);
            DataStore.SaveNotebookCatalog(Notebooks);
            NotebooksChanged?.Invoke(this, EventArgs.Empty);
            return null;
        }

        if (notebook != null && metadataChanged)
        {
            Notebooks = Notebooks
                .OrderBy(item => item.Order)
                .ThenBy(item => item.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();
            DataStore.SaveNotebookCatalog(Notebooks);
            NotebooksChanged?.Invoke(this, EventArgs.Empty);
        }

        return notebook;
    }

    /// @brief Saves notebook content while preserving catalog-owned metadata.
    /// @param notebook Notebook content to persist.
    /// @return True when the content was saved successfully; otherwise, false.
    public bool SaveNotebook(NotebookData notebook)
    {
        var metadata = Notebooks.FirstOrDefault(item => item.Id == notebook.Id);
        if (metadata != null)
        {
            notebook.Name = metadata.Name;
            notebook.Icon = metadata.Icon;
            notebook.ColorHex = metadata.ColorHex;
            notebook.Order = metadata.Order;
            notebook.FileName = metadata.FileName;
        }

        if (!DataStore.SaveNotebook(notebook))
            return false;

        if (metadata != null)
        {
            DataStore.CopyMetadata(notebook, metadata);
            DataStore.SaveNotebookCatalog(Notebooks);
        }

        return true;
    }

    /// @brief Persists and publishes updated notebook metadata.
    /// @param updatedMetadata New notebook metadata.
    /// @return True when metadata was updated; otherwise, false.
    public bool UpdateNotebookMetadata(NotebookData updatedMetadata)
    {
        var metadata = Notebooks.FirstOrDefault(item => item.Id == updatedMetadata.Id);
        if (metadata == null)
            return false;

        updatedMetadata.Order = metadata.Order;
        updatedMetadata.FileName = metadata.FileName;
        updatedMetadata.FileLength = metadata.FileLength;
        updatedMetadata.LastWriteUtcTicks = metadata.LastWriteUtcTicks;
        var previousMetadata = DataStore.CreateMetadataShell(metadata);
        DataStore.CopyMetadata(updatedMetadata, metadata);
        if (!DataStore.SaveNotebookCatalog(Notebooks))
        {
            DataStore.CopyMetadata(previousMetadata, metadata);
            return false;
        }

        NotebooksChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// @brief Requests navigation to the workspace item with the supplied identifier.
    /// @param id Workspace item identifier.
    public void NavigateTo(string id) => RequestNavigate?.Invoke(this, id);

    /// @brief Persists a new notebook, adds its catalog entry, and requests navigation to it.
    /// @param notebook Notebook to create.
    public void AddNotebook(NotebookData notebook)
    {
        if (!NotebookCatalogLoaded)
            return;

        notebook.Order = Notebooks.Count == 0 ? 0 : Notebooks.Max(item => item.Order) + 1;
        if (string.IsNullOrWhiteSpace(notebook.FileName))
            notebook.FileName = $"{notebook.Id}.json";
        if (notebook.Blocks.Count == 0)
            notebook.Blocks.Add(new NotebookBlock { Type = NotebookBlockType.Text, Text = string.Empty });
        if (!DataStore.SaveNotebook(notebook))
            return;

        Notebooks.Add(DataStore.CreateMetadataShell(notebook));
        NormalizeNotebookOrder();
        DataStore.SaveNotebookCatalog(Notebooks);
        NotebooksChanged?.Invoke(this, EventArgs.Empty);
        RequestNavigate?.Invoke(this, notebook.Id);
    }

    /// @brief Creates a deep copy of an existing notebook right after it in the catalog and navigates to the copy.
    /// @param sourceMetadata Catalog entry of the notebook to duplicate.
    /// @return True when the notebook was duplicated successfully; otherwise, false.
    public bool DuplicateNotebook(NotebookData sourceMetadata)
    {
        if (!NotebookCatalogLoaded)
            return false;

        var sourceIndex = Notebooks.IndexOf(sourceMetadata);
        if (sourceIndex < 0)
            return false;

        var loaded = LoadNotebook(sourceMetadata);
        if (loaded == null)
            return false;

        var serializedBlocks = System.Text.Json.JsonSerializer.Serialize(
            loaded.Blocks ?? new List<NotebookBlock>(),
            SilverDashboardJsonContext.Default.ListNotebookBlock);
        var clonedBlocks = System.Text.Json.JsonSerializer.Deserialize(
                               serializedBlocks,
                               SilverDashboardJsonContext.Default.ListNotebookBlock)
                           ?? new List<NotebookBlock>();
        foreach (var block in clonedBlocks)
            block.Id = Guid.NewGuid().ToString("N");

        var newId = Guid.NewGuid().ToString("N");
        var duplicate = new NotebookData
        {
            Id = newId,
            FileName = $"{newId}.json",
            Name = string.Format(T("notebook_copy_suffix"), loaded.Name),
            Icon = loaded.Icon,
            ColorHex = loaded.ColorHex,
            Order = sourceIndex + 1,
            Blocks = clonedBlocks
        };

        if (!DataStore.SaveNotebook(duplicate))
            return false;

        Notebooks.Insert(sourceIndex + 1, DataStore.CreateMetadataShell(duplicate));
        SaveNotebookOrderAndCatalog();
        RequestNavigate?.Invoke(this, duplicate.Id);
        return true;
    }

    /// @brief Moves a notebook by a relative number of catalog positions.
    /// @param notebook Notebook to move.
    /// @param delta Number of positions to move; negative values move earlier.
    public void MoveNotebook(NotebookData notebook, int delta)
    {
        var idx = Notebooks.IndexOf(notebook);
        if (idx < 0)
            return;

        var targetIdx = idx + delta;
        if (targetIdx < 0 || targetIdx >= Notebooks.Count)
            return;

        Notebooks.RemoveAt(idx);
        Notebooks.Insert(targetIdx, notebook);
        SaveNotebookOrderAndCatalog();
    }

    /// @brief Moves one notebook before or after another and persists the resulting order.
    /// @param sourceId Identifier of the notebook being moved.
    /// @param targetId Identifier of the destination notebook.
    /// @param insertAfter Whether to insert after the destination rather than before it.
    public void ReorderNotebook(string sourceId, string targetId, bool insertAfter = false)
    {
        if (sourceId == targetId)
            return;

        var sourceIdx = Notebooks.FindIndex(n => n.Id == sourceId);
        var targetIdx = Notebooks.FindIndex(n => n.Id == targetId);
        if (sourceIdx < 0 || targetIdx < 0)
            return;

        var item = Notebooks[sourceIdx];
        Notebooks.RemoveAt(sourceIdx);
        targetIdx = Notebooks.FindIndex(n => n.Id == targetId);
        if (targetIdx < 0)
            return;

        Notebooks.Insert(targetIdx + (insertAfter ? 1 : 0), item);
        SaveNotebookOrderAndCatalog();
    }

    /// @brief Replaces notebook order with the order represented by the supplied identifiers.
    /// @param orderedIds Notebook identifiers in their desired order.
    public void SetNotebookOrder(IReadOnlyList<string> orderedIds)
    {
        if (orderedIds.Count != Notebooks.Count)
            return;

        var notebooksById = Notebooks.ToDictionary(notebook => notebook.Id, StringComparer.Ordinal);
        if (orderedIds.Distinct(StringComparer.Ordinal).Count() != Notebooks.Count ||
            orderedIds.Any(id => !notebooksById.ContainsKey(id)))
            return;

        var reordered = orderedIds.Select(id => notebooksById[id]).ToList();
        Notebooks = reordered;
        SaveNotebookOrderAndCatalog();
    }

    /// @brief Reassigns notebook order values to match their current list positions.
    private void NormalizeNotebookOrder()
    {
        for (var i = 0; i < Notebooks.Count; i++)
            Notebooks[i].Order = i;
    }

    /// @brief Persists notebook ordering to the catalog cache without opening notebook files.
    private void SaveNotebookOrderAndCatalog()
    {
        NormalizeNotebookOrder();
        DataStore.SaveNotebookCatalog(Notebooks);
        NotebooksChanged?.Invoke(this, EventArgs.Empty);
    }

    /// @brief Deletes a notebook and updates the remaining catalog order.
    /// @param notebook Notebook to remove.
    /// @return True when the notebook was removed; otherwise, false.
    public bool RemoveNotebook(NotebookData notebook)
    {
        if (!Notebooks.Contains(notebook) || !DataStore.DeleteNotebook(notebook))
            return false;

        Notebooks.Remove(notebook);
        NormalizeNotebookOrder();
        DataStore.SaveNotebookCatalog(Notebooks);
        NotebooksChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// @brief Starts a quick-launch application using its configured path and arguments.
    /// @param item Application record to launch.
    public void LaunchApp(QuickAppItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Path))
        {
            ErrorHandler.ShowError("EMPTY_PATH");
            return;
        }

        try
        {
            if (OperatingSystem.IsLinux())
            {
                LaunchOnLinux(item);
                return;
            }

            var psi = new ProcessStartInfo
            {
                FileName = item.Path.Trim(),
                Arguments = item.Arguments ?? string.Empty,
                UseShellExecute = true
            };
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            ErrorHandler.ShowError("LAUNCH_APP", $"{item.Name}: {ex.Message}");
        }
    }

    /// @brief Launches binaries, .desktop entries, URLs, or general files on Linux.
    private static void LaunchOnLinux(QuickAppItem item)
    {
        var rawPath = item.Path.Trim();
        var expandedPath = ExpandHomePath(rawPath);
        var extraArgs = item.Arguments ?? string.Empty;

        // 1. URLs -> xdg-open
        if (IsUriLike(expandedPath))
        {
            StartWithXdgOpen(expandedPath);
            return;
        }

        // 2. .desktop files -> parse [Desktop Entry] and launch as application (or URL for Type=Link)
        if (expandedPath.EndsWith(".desktop", StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(expandedPath))
        {
            LaunchDesktopEntry(expandedPath, extraArgs);
            return;
        }

        // 3. Existing directory -> xdg-open
        if (System.IO.Directory.Exists(expandedPath))
        {
            StartWithXdgOpen(expandedPath);
            return;
        }

        // 4. Existing file: executable -> run directly, otherwise open with default handler (xdg-open)
        if (System.IO.File.Exists(expandedPath))
        {
            if (IsExecutableOnLinux(expandedPath))
            {
                var psi = new ProcessStartInfo
                {
                    FileName = expandedPath,
                    Arguments = extraArgs,
                    WorkingDirectory = System.IO.Path.GetDirectoryName(expandedPath) ?? string.Empty,
                    UseShellExecute = false
                };
                Process.Start(psi);
            }
            else
            {
                StartWithXdgOpen(expandedPath);
            }
            return;
        }

        // 5. Command on PATH (e.g. code, firefox, konsole)
        var cmdPsi = new ProcessStartInfo
        {
            FileName = expandedPath,
            Arguments = extraArgs,
            UseShellExecute = false
        };
        Process.Start(cmdPsi);
    }

    /// @brief Parses a freedesktop .desktop entry and launches its Exec command or URL.
    private static void LaunchDesktopEntry(string desktopFilePath, string extraArgs)
    {
        string? execLine = null;
        string? workDir = null;
        string? entryType = null;
        string? url = null;
        var inDesktopEntrySection = false;

        foreach (var rawLine in System.IO.File.ReadAllLines(desktopFilePath))
        {
            var line = rawLine.Trim();
            if (string.IsNullOrEmpty(line) || line.StartsWith('#'))
                continue;

            if (line.StartsWith('[') && line.EndsWith(']'))
            {
                inDesktopEntrySection = string.Equals(line, "[Desktop Entry]", StringComparison.Ordinal);
                continue;
            }

            if (!inDesktopEntrySection)
                continue;

            var sep = line.IndexOf('=');
            if (sep <= 0)
                continue;

            var key = line[..sep].Trim();
            var value = line[(sep + 1)..].Trim();

            switch (key)
            {
                case "Type":
                    entryType = value;
                    break;
                case "Exec":
                    execLine = value;
                    break;
                case "Path":
                    workDir = value;
                    break;
                case "URL":
                    url = value;
                    break;
            }
        }

        if (string.Equals(entryType, "Link", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrWhiteSpace(url))
        {
            StartWithXdgOpen(url);
            return;
        }

        if (!string.IsNullOrWhiteSpace(execLine))
        {
            var tokens = SplitDesktopExecLine(execLine);
            if (tokens.Count > 0)
            {
                var psi = new ProcessStartInfo
                {
                    FileName = ExpandHomePath(tokens[0]),
                    UseShellExecute = false
                };

                for (var i = 1; i < tokens.Count; i++)
                {
                    var arg = CleanDesktopFieldCodes(tokens[i]);
                    if (!string.IsNullOrEmpty(arg))
                        psi.ArgumentList.Add(arg);
                }

                if (!string.IsNullOrWhiteSpace(extraArgs))
                {
                    foreach (var extra in SplitDesktopExecLine(extraArgs))
                        psi.ArgumentList.Add(extra);
                }

                if (!string.IsNullOrWhiteSpace(workDir))
                {
                    var expandedWorkDir = ExpandHomePath(workDir);
                    if (System.IO.Directory.Exists(expandedWorkDir))
                        psi.WorkingDirectory = expandedWorkDir;
                }

                Process.Start(psi);
                return;
            }
        }

        // Fallback if Exec line is missing or could not be parsed
        StartWithXdgOpen(desktopFilePath);
    }

    /// @brief Opens a file, directory, or URL using xdg-open on Linux.
    private static void StartWithXdgOpen(string target)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "xdg-open",
            UseShellExecute = false,
            CreateNoWindow = true
        };
        psi.ArgumentList.Add(target);
        Process.Start(psi);
    }

    /// @brief Checks whether a Linux file has any execute permission bit set.
    private static bool IsExecutableOnLinux(string filePath)
    {
        if (!OperatingSystem.IsLinux())
            return false;

        try
        {
            var mode = System.IO.File.GetUnixFileMode(filePath);
            return (mode & (System.IO.UnixFileMode.UserExecute |
                            System.IO.UnixFileMode.GroupExecute |
                            System.IO.UnixFileMode.OtherExecute)) != 0;
        }
        catch
        {
            return false;
        }
    }

    /// @brief Expands a leading "~/" to the current user's home directory.
    private static string ExpandHomePath(string path)
    {
        if (path.StartsWith("~/", StringComparison.Ordinal))
        {
            var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(home))
                return System.IO.Path.Combine(home, path[2..]);
        }
        return path;
    }

    /// @brief Returns true for common URI schemes that should be handed to the OS handler.
    private static bool IsUriLike(string value)
    {
        return value.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
               value.StartsWith("https://", StringComparison.OrdinalIgnoreCase) ||
               value.StartsWith("mailto:", StringComparison.OrdinalIgnoreCase) ||
               value.StartsWith("file://", StringComparison.OrdinalIgnoreCase);
    }

    /// @brief Removes freedesktop Exec field codes (e.g. %u, %U, %f, %F) while unescaping %%.
    private static string CleanDesktopFieldCodes(string token)
    {
        var sb = new System.Text.StringBuilder(token.Length);
        for (var i = 0; i < token.Length; i++)
        {
            if (token[i] == '%' && i + 1 < token.Length)
            {
                var next = token[i + 1];
                if (next == '%')
                {
                    sb.Append('%');
                }
                i++; // skip field code char
                continue;
            }
            sb.Append(token[i]);
        }
        return sb.ToString();
    }

    /// @brief Splits a command/Exec line into tokens respecting quotes and backslash escapes.
    private static List<string> SplitDesktopExecLine(string commandLine)
    {
        var tokens = new List<string>();
        var current = new System.Text.StringBuilder();
        var inSingleQuote = false;
        var inDoubleQuote = false;
        var escaped = false;

        foreach (var ch in commandLine)
        {
            if (escaped)
            {
                current.Append(ch);
                escaped = false;
                continue;
            }

            if (ch == '\\' && !inSingleQuote)
            {
                escaped = true;
                continue;
            }

            if (ch == '\'' && !inDoubleQuote)
            {
                inSingleQuote = !inSingleQuote;
                continue;
            }

            if (ch == '"' && !inSingleQuote)
            {
                inDoubleQuote = !inDoubleQuote;
                continue;
            }

            if (char.IsWhiteSpace(ch) && !inSingleQuote && !inDoubleQuote)
            {
                if (current.Length > 0)
                {
                    tokens.Add(current.ToString());
                    current.Clear();
                }
                continue;
            }

            current.Append(ch);
        }

        if (current.Length > 0)
            tokens.Add(current.ToString());

        return tokens;
    }
}
