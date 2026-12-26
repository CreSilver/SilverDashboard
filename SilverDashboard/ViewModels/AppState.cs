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
public class AppState
{
    public Localization Localization { get; }
    public List<QuickAppItem> QuickApps { get; private set; }
    public List<TodoItem> Todos { get; private set; }
    public List<NotebookData> Notebooks { get; private set; }
    public bool NotebookCatalogLoaded { get; private set; }

    public event EventHandler? QuickAppsChanged;
    public event EventHandler? TodosChanged;
    public event EventHandler? NotebooksChanged;
    public event EventHandler<string>? RequestNavigate;

    /// @brief Loads shared data and prepares the notebook catalog state.
    /// @param localization Localization service used by the view models.
    public AppState(Localization localization)
    {
        Localization = localization;
        QuickApps = DataStore.LoadQuickApps();
        Todos = DataStore.LoadTodos();
        Notebooks = new List<NotebookData>();
    }

    /// @brief Resolves a phrase through the configured localization service.
    /// @param code Localization phrase key.
    /// @return Localized phrase text.
    public string T(string code) => Localization.GetPhrase(code);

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
        if (!DataStore.UpdateNotebookMetadata(updatedMetadata))
            return false;

        DataStore.CopyMetadata(updatedMetadata, metadata);
        DataStore.SaveNotebookCatalog(Notebooks);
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

    /// @brief Reassigns notebook order values to match their current list positions.
    private void NormalizeNotebookOrder()
    {
        for (var i = 0; i < Notebooks.Count; i++)
            Notebooks[i].Order = i;
    }

    /// @brief Persists notebook ordering to notebook files and the catalog cache.
    private void SaveNotebookOrderAndCatalog()
    {
        NormalizeNotebookOrder();
        foreach (var nb in Notebooks)
            DataStore.UpdateNotebookMetadata(nb);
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
        foreach (var nb in Notebooks)
            DataStore.UpdateNotebookMetadata(nb);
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
            var psi = new ProcessStartInfo
            {
                FileName = item.Path,
                Arguments = item.Arguments ?? string.Empty,
                UseShellExecute = !OperatingSystem.IsLinux()
            };
            Process.Start(psi);
        }
        catch (Exception ex)
        {
            ErrorHandler.ShowError("LAUNCH_APP", $"{item.Name}: {ex.Message}");
        }
    }
}
