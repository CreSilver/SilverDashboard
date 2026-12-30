using System;
using System.Collections.Generic;
using System.IO;
using System.Security;
using System.Text.Json;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using SilverDashboard.Core;
using SilverDashboard.Models;
using SilverDashboard.ViewModels;

namespace SilverDashboard.Services;

/// @brief Wraps an exported notebook and backup metadata in a .bacnote archive payload.
public sealed class NotebookBackupData
{
    public int Version { get; set; } = 1;
    public DateTime ExportedAt { get; set; } = DateTime.UtcNow;
    public NotebookData Notebook { get; set; } = new();
}

/// @brief Exports and imports notebook dashes using the .bacnote backup format.
public static class BackupService
{
    public const string FileExtension = ".bacnote";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    /// @brief Builds a sanitized backup filename in the "name-day.bacnote" format.
    /// @param name Display name of the notebook.
    /// @param date Optional date used for the day segment; defaults to local today.
    /// @return File name ending with .bacnote.
    public static string BuildSuggestedFileName(string? name, DateTime? date = null)
    {
        var invalidChars = Path.GetInvalidFileNameChars();
        var rawName = string.IsNullOrWhiteSpace(name) ? "notebook" : name.Trim();
        var safeChars = new char[rawName.Length];
        for (var i = 0; i < rawName.Length; i++)
        {
            var ch = rawName[i];
            safeChars[i] = Array.IndexOf(invalidChars, ch) >= 0 ? '_' : ch;
        }

        var safeName = new string(safeChars).Trim();
        if (string.IsNullOrWhiteSpace(safeName))
            safeName = "notebook";

        var day = (date ?? DateTime.Now).ToString("yyyy-MM-dd");
        return $"{safeName}-{day}{FileExtension}";
    }

    /// @brief Prompts for a destination file and exports the selected notebook as a .bacnote file.
    /// @param state Application state used to load notebook content and translations.
    /// @param metadata Metadata of the notebook to export.
    /// @param topLevel Window top-level providing the storage picker.
    /// @return True when the backup file was written; false when cancelled or failed.
    public static async Task<bool> ExportNotebookAsync(
        AppState state,
        NotebookData metadata,
        TopLevel? topLevel)
    {
        if (topLevel?.StorageProvider == null)
            return false;

        var loaded = state.LoadNotebook(metadata);
        if (loaded == null)
            return false;

        IStorageFile? targetFile;
        try
        {
            targetFile = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = state.T("backup_export_title"),
                SuggestedFileName = BuildSuggestedFileName(loaded.Name),
                DefaultExtension = "bacnote",
                FileTypeChoices = new[]
                {
                    new FilePickerFileType("SilverDashboard Backup")
                    {
                        Patterns = new[] { $"*{FileExtension}" }
                    }
                }
            });
        }
        catch (Exception ex)
        {
            ErrorHandler.ShowError("DATA_SAVE", ex.Message);
            return false;
        }

        if (targetFile == null)
            return false;

        try
        {
            var backup = new NotebookBackupData
            {
                Version = 1,
                ExportedAt = DateTime.UtcNow,
                Notebook = new NotebookData
                {
                    Id = loaded.Id,
                    Name = loaded.Name,
                    ColorHex = loaded.ColorHex,
                    Icon = loaded.Icon,
                    Order = loaded.Order,
                    Blocks = CloneBlocks(loaded.Blocks),
                    UpdatedAt = loaded.UpdatedAt
                }
            };

            await using var stream = await targetFile.OpenWriteAsync();
            await JsonSerializer.SerializeAsync(stream, backup, JsonOptions);
            await stream.FlushAsync();
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or JsonException or NotSupportedException)
        {
            ErrorHandler.ShowError("DATA_SAVE", $"{metadata.Name}: {ex.Message}");
            return false;
        }
    }

    /// @brief Prompts for a .bacnote backup file and imports it as a new notebook dash.
    /// @param state Application state that persists and registers the imported notebook.
    /// @param topLevel Window top-level providing the storage picker.
    /// @return Imported notebook metadata when successful; otherwise, null.
    public static async Task<NotebookData?> ImportNotebookAsync(
        AppState state,
        TopLevel? topLevel)
    {
        if (topLevel?.StorageProvider == null)
            return null;

        IReadOnlyList<IStorageFile> files;
        try
        {
            files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = state.T("backup_import_title"),
                AllowMultiple = false,
                FileTypeFilter = new[]
                {
                    new FilePickerFileType("SilverDashboard Backup")
                    {
                        Patterns = new[] { $"*{FileExtension}" }
                    }
                }
            });
        }
        catch (Exception ex)
        {
            ErrorHandler.ShowError("DATA_LOAD", ex.Message);
            return null;
        }

        if (files.Count == 0)
            return null;

        try
        {
            await using var stream = await files[0].OpenReadAsync();
            using var document = await JsonDocument.ParseAsync(stream);
            var root = document.RootElement;

            if (root.ValueKind != JsonValueKind.Object)
            {
                ErrorHandler.ShowError("DATA_LOAD", state.T("err_backup_invalid"));
                return null;
            }

            NotebookData? sourceNotebook = null;
            if (TryGetPropertyIgnoreCase(root, nameof(NotebookBackupData.Notebook), out var notebookElement))
            {
                if (notebookElement.ValueKind != JsonValueKind.Object)
                {
                    ErrorHandler.ShowError("DATA_LOAD", state.T("err_backup_invalid"));
                    return null;
                }

                sourceNotebook = notebookElement.Deserialize<NotebookData>(JsonOptions);
            }
            else if (TryGetPropertyIgnoreCase(root, nameof(NotebookData.Name), out _) &&
                     TryGetPropertyIgnoreCase(root, nameof(NotebookData.Blocks), out _))
            {
                sourceNotebook = root.Deserialize<NotebookData>(JsonOptions);
            }
            else
            {
                ErrorHandler.ShowError("DATA_LOAD", state.T("err_backup_invalid"));
                return null;
            }

            if (sourceNotebook == null || string.IsNullOrWhiteSpace(sourceNotebook.Name))
            {
                ErrorHandler.ShowError("DATA_LOAD", state.T("err_backup_invalid"));
                return null;
            }

            var newId = Guid.NewGuid().ToString("N");
            var imported = new NotebookData
            {
                Id = newId,
                FileName = $"{newId}.json",
                Name = sourceNotebook.Name.Trim(),
                ColorHex = string.IsNullOrWhiteSpace(sourceNotebook.ColorHex) ? "#2563EB" : sourceNotebook.ColorHex,
                Icon = NotebookIconService.NormalizeIconName(sourceNotebook.Icon),
                Blocks = CloneBlocks(sourceNotebook.Blocks)
            };

            state.AddNotebook(imported);
            return imported;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or JsonException or NotSupportedException)
        {
            ErrorHandler.ShowError("DATA_LOAD", ex.Message);
            return null;
        }
    }

    /// @brief Finds a JSON object property regardless of casing.
    private static bool TryGetPropertyIgnoreCase(JsonElement element, string propertyName, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var prop in element.EnumerateObject())
            {
                if (string.Equals(prop.Name, propertyName, StringComparison.OrdinalIgnoreCase))
                {
                    value = prop.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    /// @brief Deep-clones notebook blocks and assigns fresh block identifiers for safe import/export.
    private static List<NotebookBlock> CloneBlocks(List<NotebookBlock>? blocks)
    {
        var serialized = JsonSerializer.Serialize(blocks ?? new List<NotebookBlock>(), JsonOptions);
        var cloned = JsonSerializer.Deserialize<List<NotebookBlock>>(serialized, JsonOptions)
                     ?? new List<NotebookBlock>();
        foreach (var block in cloned)
            block.Id = Guid.NewGuid().ToString("N");
        return cloned;
    }
}
