using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.Json;
using SilverDashboard.Core;
using SilverDashboard.Models;

namespace SilverDashboard.Services;

/// @brief Contains notebook metadata and recoverable scan errors from catalog loading.
public sealed record NotebookCatalogLoadResult(List<NotebookData> Notebooks, List<string> Errors);

/// @brief Persists dashboard data and maintains the notebook metadata catalog.
/// @details Notebook catalogs use a versioned binary cache; full notebook content remains in JSON files.
public static class DataStore
{
    private const string NotebookCatalogMagic = "SilverDashboardNotebookIndex";
    private const int NotebookCatalogVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private static string QuickRunnerPath => Path.Combine(Setting.DashboardsDir, "quickrunner.json");
    private static string MusicPinsPath => Path.Combine(Setting.DashboardsDir, "music-pins.json");
    private static string TodosPath => Path.Combine(Setting.DashboardsDir, "todos.json");
    private static string NotebookCatalogPath => Path.Combine(Setting.NotebooksDir, "notebooks.bin");

    /// @brief Stores the cached metadata and file stamp for one notebook.
    private sealed record NotebookCacheEntry(
        string FileName,
        string Id,
        string Name,
        string Icon,
        string ColorHex,
        int Order,
        long FileLength,
        long LastWriteUtcTicks);

    /// @brief Loads quick-launch application records from their JSON file.
    /// @return Loaded application records, or an empty list when unavailable.
    public static List<QuickAppItem> LoadQuickApps()
    {
        try
        {
            Setting.EnsureDirectories();
            if (!File.Exists(QuickRunnerPath))
                return new List<QuickAppItem>();

            var json = File.ReadAllText(QuickRunnerPath);
            return JsonSerializer.Deserialize<List<QuickAppItem>>(json, JsonOptions) ?? new List<QuickAppItem>();
        }
        catch
        {
            ErrorHandler.ShowError("DATA_LOAD", "quickrunner.json");
            return new List<QuickAppItem>();
        }
    }

    /// @brief Serializes quick-launch application records to their JSON file.
    /// @param items Application records to persist.
    public static void SaveQuickApps(List<QuickAppItem> items)
    {
        try
        {
            Setting.EnsureDirectories();
            var json = JsonSerializer.Serialize(items, JsonOptions);
            File.WriteAllText(QuickRunnerPath, json);
        }
        catch
        {
            ErrorHandler.ShowError("DATA_SAVE", "quickrunner.json");
        }
    }

    public static List<MusicPinItem> LoadMusicPins()
    {
        try
        {
            Setting.EnsureDirectories();
            if (!File.Exists(MusicPinsPath)) return new List<MusicPinItem>();
            return JsonSerializer.Deserialize<List<MusicPinItem>>(File.ReadAllText(MusicPinsPath), JsonOptions) ?? new();
        }
        catch
        {
            ErrorHandler.ShowError("DATA_LOAD", "music-pins.json");
            return new List<MusicPinItem>();
        }
    }

    public static void SaveMusicPins(List<MusicPinItem> items)
    {
        try
        {
            Setting.EnsureDirectories();
            File.WriteAllText(MusicPinsPath, JsonSerializer.Serialize(items, JsonOptions));
        }
        catch
        {
            ErrorHandler.ShowError("DATA_SAVE", "music-pins.json");
        }
    }

    /// @brief Loads to-do records from their JSON file.
    /// @return Loaded tasks, or an empty list when unavailable.
    public static List<TodoItem> LoadTodos()
    {
        try
        {
            Setting.EnsureDirectories();
            if (!File.Exists(TodosPath))
                return new List<TodoItem>();

            var json = File.ReadAllText(TodosPath);
            return JsonSerializer.Deserialize<List<TodoItem>>(json, JsonOptions) ?? new List<TodoItem>();
        }
        catch
        {
            ErrorHandler.ShowError("DATA_LOAD", "todos.json");
            return new List<TodoItem>();
        }
    }

    /// @brief Serializes to-do records to their JSON file.
    /// @param items Tasks to persist.
    public static void SaveTodos(List<TodoItem> items)
    {
        try
        {
            Setting.EnsureDirectories();
            var json = JsonSerializer.Serialize(items, JsonOptions);
            File.WriteAllText(TodosPath, json);
        }
        catch
        {
            ErrorHandler.ShowError("DATA_SAVE", "todos.json");
        }
    }

    /// @brief Loads notebook metadata using the catalog cache and current notebook files.
    /// @return Sorted notebook metadata together with any scan or cache errors.
    public static NotebookCatalogLoadResult LoadNotebookCatalog()
    {
        var errors = new List<string>();
        var cachedEntries = ReadNotebookCatalogCache(errors, out var cacheValid);
        string[] files;
        try
        {
            Directory.CreateDirectory(Setting.NotebooksDir);
            files = Directory.GetFiles(Setting.NotebooksDir, "*.json");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            errors.Add($"notebooks/: {ex.Message}");
            return new NotebookCatalogLoadResult(
                cachedEntries.Values.Select(CreateMetadataShell).ToList(),
                errors);
        }

        var result = new List<NotebookData>();
        var scanComplete = true;
        var cacheChanged = !cacheValid;
        foreach (var filePath in files)
        {
            var fileName = Path.GetFileName(filePath);
            try
            {
                var fileInfo = new FileInfo(filePath);
                var fileLength = fileInfo.Length;
                var lastWriteUtcTicks = fileInfo.LastWriteTimeUtc.Ticks;

                if (cachedEntries.TryGetValue(fileName, out var cached) &&
                    cached.FileLength == fileLength &&
                    cached.LastWriteUtcTicks == lastWriteUtcTicks)
                {
                    result.Add(CreateMetadataShell(cached));
                    continue;
                }

                NotebookData? data;
                using (var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read))
                {
                    data = JsonSerializer.Deserialize<NotebookData>(stream, JsonOptions);
                }

                if (data == null)
                    throw new JsonException("Notebook data is empty.");

                if (string.IsNullOrWhiteSpace(data.Id))
                    data.Id = Path.GetFileNameWithoutExtension(fileName);
                data.Name ??= string.Empty;
                data.Icon ??= "note";
                data.ColorHex ??= "#2563EB";
                data.Blocks ??= new List<NotebookBlock>();
                SetFileStamp(data, filePath);

                result.Add(CreateMetadataShell(data));
                cacheChanged = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or JsonException or NotSupportedException)
            {
                errors.Add($"{fileName}: {ex.Message}");
                scanComplete = false;
                if (cachedEntries.TryGetValue(fileName, out var cached))
                    result.Add(CreateMetadataShell(cached));
            }
        }

        result = result
            .OrderBy(n => n.Order)
            .ThenBy(n => n.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (cachedEntries.Count != result.Count)
            cacheChanged = true;

        if (cacheChanged && scanComplete && !TryWriteNotebookCatalogCache(result, out var cacheError))
            errors.Add($"notebooks.bin: {cacheError}");

        return new NotebookCatalogLoadResult(result, errors);
    }

    /// @brief Copies notebook metadata into a shell without notebook content blocks.
    /// @param notebook Source notebook.
    /// @return Metadata-only notebook instance.
    public static NotebookData CreateMetadataShell(NotebookData notebook)
    {
        return new NotebookData
        {
            Id = notebook.Id,
            Name = notebook.Name,
            Icon = notebook.Icon,
            ColorHex = notebook.ColorHex,
            Order = notebook.Order,
            FileName = notebook.FileName,
            FileLength = notebook.FileLength,
            LastWriteUtcTicks = notebook.LastWriteUtcTicks,
            Blocks = new List<NotebookBlock>()
        };
    }

    /// @brief Creates a metadata-only notebook from a cached catalog entry.
    /// @param entry Cached notebook metadata.
    /// @return Metadata-only notebook instance.
    private static NotebookData CreateMetadataShell(NotebookCacheEntry entry)
    {
        return new NotebookData
        {
            Id = entry.Id,
            Name = entry.Name,
            Icon = entry.Icon,
            ColorHex = entry.ColorHex,
            Order = entry.Order,
            FileName = entry.FileName,
            FileLength = entry.FileLength,
            LastWriteUtcTicks = entry.LastWriteUtcTicks,
            Blocks = new List<NotebookBlock>()
        };
    }

    /// @brief Loads a notebook's full content and refreshes its metadata from disk.
    /// @param metadata Catalog metadata identifying the notebook file.
    /// @param metadataChanged Set true when loaded metadata differs from the supplied metadata.
    /// @param missing Set true when the notebook file does not exist.
    /// @return Loaded notebook, or null when the file cannot be read.
    public static NotebookData? LoadNotebook(NotebookData metadata, out bool metadataChanged, out bool missing)
    {
        metadataChanged = false;
        missing = false;
        var fileName = GetNotebookFileName(metadata);
        var path = Path.Combine(Setting.NotebooksDir, fileName);
        try
        {
            NotebookData? notebook;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                notebook = JsonSerializer.Deserialize<NotebookData>(stream, JsonOptions);
            }

            if (notebook == null)
                throw new JsonException("Notebook data is empty.");

            notebook.Id = metadata.Id;
            notebook.Name ??= string.Empty;
            notebook.Icon ??= "note";
            notebook.ColorHex ??= "#2563EB";
            notebook.Blocks ??= new List<NotebookBlock>();
            notebook.FileName = fileName;
            SetFileStamp(notebook, path);
            metadataChanged = !MetadataMatches(metadata, notebook);
            CopyMetadata(notebook, metadata);
            return notebook;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            missing = true;
            ErrorHandler.ShowError("DATA_LOAD", $"{fileName}: {ex.Message}");
            return null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or JsonException or NotSupportedException)
        {
            ErrorHandler.ShowError("DATA_LOAD", $"{fileName}: {ex.Message}");
            return null;
        }
    }

    /// @brief Writes notebook content as JSON and updates its file stamp.
    /// @param notebook Notebook to persist.
    /// @return True when the notebook was written successfully; otherwise, false.
    public static bool SaveNotebook(NotebookData notebook)
    {
        try
        {
            Directory.CreateDirectory(Setting.NotebooksDir);
            notebook.UpdatedAt = DateTime.UtcNow;
            notebook.Blocks ??= new List<NotebookBlock>();
            notebook.Name ??= string.Empty;
            notebook.Icon ??= "note";
            notebook.ColorHex ??= "#2563EB";
            var fileName = GetNotebookFileName(notebook);
            var path = Path.Combine(Setting.NotebooksDir, fileName);
            using (var stream = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(stream, notebook, JsonOptions);
            }

            SetFileStamp(notebook, path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or JsonException or NotSupportedException)
        {
            ErrorHandler.ShowError("DATA_SAVE", $"{notebook.Name}: {ex.Message}");
            return false;
        }
    }

    /// @brief Updates catalog fields while retaining the notebook's existing content blocks.
    /// @param updatedMetadata New identity, appearance, and ordering metadata.
    /// @return True when the notebook was read and saved successfully; otherwise, false.
    public static bool UpdateNotebookMetadata(NotebookData updatedMetadata)
    {
        var fileName = GetNotebookFileName(updatedMetadata);
        var path = Path.Combine(Setting.NotebooksDir, fileName);
        NotebookData? notebook;
        try
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                notebook = JsonSerializer.Deserialize<NotebookData>(stream, JsonOptions);
            }

            if (notebook == null)
                throw new JsonException("Notebook data is empty.");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or JsonException or NotSupportedException)
        {
            ErrorHandler.ShowError("DATA_LOAD", $"{fileName}: {ex.Message}");
            return false;
        }

        notebook.FileName = fileName;
        notebook.Id = updatedMetadata.Id;
        notebook.Name = updatedMetadata.Name;
        notebook.Icon = updatedMetadata.Icon;
        notebook.ColorHex = updatedMetadata.ColorHex;
        notebook.Order = updatedMetadata.Order;
        notebook.Blocks ??= new List<NotebookBlock>();
        if (!SaveNotebook(notebook))
            return false;

        CopyMetadata(notebook, updatedMetadata);
        return true;
    }

    /// @brief Deletes the notebook file identified by its metadata.
    /// @param metadata Metadata used to resolve the notebook file name.
    /// @return True when the file is absent or was deleted successfully.
    public static bool DeleteNotebook(NotebookData metadata)
    {
        var fileName = GetNotebookFileName(metadata);
        var path = Path.Combine(Setting.NotebooksDir, fileName);
        try
        {
            if (File.Exists(path))
                File.Delete(path);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            ErrorHandler.ShowError("DATA_SAVE", $"{fileName}: {ex.Message}");
            return false;
        }
    }

    /// @brief Writes the supplied notebook metadata to the binary catalog cache.
    /// @param notebooks Notebook metadata to store.
    public static void SaveNotebookCatalog(List<NotebookData> notebooks)
    {
        if (!TryWriteNotebookCatalogCache(notebooks, out var error))
            ErrorHandler.ShowError("DATA_SAVE", $"notebooks.bin: {error}");
    }

    /// @brief Reads and validates the versioned binary notebook catalog.
    /// @param errors Collection receiving any cache read or validation error.
    /// @param cacheValid Set true only when the entire catalog is valid.
    /// @return Cache entries keyed by notebook file name.
    private static Dictionary<string, NotebookCacheEntry> ReadNotebookCatalogCache(
        List<string> errors,
        out bool cacheValid)
    {
        var entries = new Dictionary<string, NotebookCacheEntry>(StringComparer.Ordinal);
        cacheValid = false;
        if (!File.Exists(NotebookCatalogPath))
            return entries;

        try
        {
            using var stream = new FileStream(NotebookCatalogPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var reader = new BinaryReader(stream, Encoding.UTF8);
            if (reader.ReadString() != NotebookCatalogMagic || reader.ReadInt32() != NotebookCatalogVersion)
                throw new InvalidDataException("Unsupported notebook catalog format.");

            var count = reader.ReadInt32();
            if (count < 0 || count > 100_000)
                throw new InvalidDataException("Notebook catalog entry count is invalid.");

            for (var i = 0; i < count; i++)
            {
                var entry = new NotebookCacheEntry(
                    reader.ReadString(),
                    reader.ReadString(),
                    reader.ReadString(),
                    reader.ReadString(),
                    reader.ReadString(),
                    reader.ReadInt32(),
                    reader.ReadInt64(),
                    reader.ReadInt64());
                if (Path.GetFileName(entry.FileName) != entry.FileName)
                    throw new InvalidDataException("Notebook catalog contains an invalid file name.");
                if (!entries.TryAdd(entry.FileName, entry))
                    throw new InvalidDataException("Notebook catalog contains duplicate file names.");
            }

            if (stream.Position != stream.Length)
                throw new InvalidDataException("Notebook catalog contains unexpected trailing data.");

            cacheValid = true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or FormatException or ArgumentException)
        {
            entries.Clear();
            errors.Add($"notebooks.bin: {ex.Message}");
        }

        return entries;
    }

    /// @brief Writes notebook metadata to the binary cache and reports any failure.
    /// @param notebooks Metadata entries to serialize.
    /// @param error Set to the failure message when writing fails.
    /// @return True when the cache was written successfully; otherwise, false.
    private static bool TryWriteNotebookCatalogCache(List<NotebookData> notebooks, out string? error)
    {
        try
        {
            Directory.CreateDirectory(Setting.NotebooksDir);
            using var stream = new FileStream(NotebookCatalogPath, FileMode.Create, FileAccess.Write, FileShare.None);
            using var writer = new BinaryWriter(stream, Encoding.UTF8);
            writer.Write(NotebookCatalogMagic);
            writer.Write(NotebookCatalogVersion);
            writer.Write(notebooks.Count);

            foreach (var notebook in notebooks)
            {
                writer.Write(GetNotebookFileName(notebook));
                writer.Write(notebook.Id ?? string.Empty);
                writer.Write(notebook.Name ?? string.Empty);
                writer.Write(notebook.Icon ?? "note");
                writer.Write(notebook.ColorHex ?? "#2563EB");
                writer.Write(notebook.Order);
                writer.Write(notebook.FileLength);
                writer.Write(notebook.LastWriteUtcTicks);
            }

            error = null;
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException or ArgumentException)
        {
            error = ex.Message;
            return false;
        }
    }

    /// @brief Compares all catalog metadata and file-stamp fields of two notebooks.
    /// @param cached Existing catalog entry.
    /// @param loaded Notebook data loaded from disk.
    /// @return True when every compared metadata field is equal.
    private static bool MetadataMatches(NotebookData cached, NotebookData loaded)
    {
        return cached.Id == loaded.Id &&
               cached.Name == loaded.Name &&
               cached.Icon == loaded.Icon &&
               cached.ColorHex == loaded.ColorHex &&
               cached.Order == loaded.Order &&
               cached.FileName == loaded.FileName &&
               cached.FileLength == loaded.FileLength &&
               cached.LastWriteUtcTicks == loaded.LastWriteUtcTicks;
    }

    /// @brief Copies catalog metadata and file-stamp fields from one notebook to another.
    /// @param source Notebook containing the metadata to copy.
    /// @param target Notebook whose metadata is replaced.
    public static void CopyMetadata(NotebookData source, NotebookData target)
    {
        target.Id = source.Id;
        target.Name = source.Name;
        target.Icon = source.Icon;
        target.ColorHex = source.ColorHex;
        target.Order = source.Order;
        target.FileName = source.FileName;
        target.FileLength = source.FileLength;
        target.LastWriteUtcTicks = source.LastWriteUtcTicks;
    }

    /// @brief Gets a safe notebook file name, using its identifier when none is stored.
    /// @param notebook Notebook metadata to inspect.
    /// @return File name without directory components.
    private static string GetNotebookFileName(NotebookData notebook)
    {
        return string.IsNullOrWhiteSpace(notebook.FileName)
            ? $"{notebook.Id}.json"
            : Path.GetFileName(notebook.FileName);
    }

    /// @brief Refreshes notebook file name, length, and last-write timestamp from disk.
    /// @param notebook Notebook metadata to update.
    /// @param path Notebook file path.
    private static void SetFileStamp(NotebookData notebook, string path)
    {
        var fileInfo = new FileInfo(path);
        fileInfo.Refresh();
        notebook.FileName = fileInfo.Name;
        notebook.FileLength = fileInfo.Length;
        notebook.LastWriteUtcTicks = fileInfo.LastWriteTimeUtc.Ticks;
    }
}
