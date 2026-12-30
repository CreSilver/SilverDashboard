using System.Collections.Generic;
using System.Text.Json.Serialization;
using SilverDashboard.Services;

namespace SilverDashboard.Models;

/// @brief Source-generated JSON serialization context for NativeAOT and trimming compatibility.
[JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true)]
[JsonSerializable(typeof(List<QuickAppItem>))]
[JsonSerializable(typeof(List<MusicPinItem>))]
[JsonSerializable(typeof(List<TodoItem>))]
[JsonSerializable(typeof(NotebookData))]
[JsonSerializable(typeof(NotebookBackupData))]
[JsonSerializable(typeof(List<NotebookBlock>))]
internal partial class SilverDashboardJsonContext : JsonSerializerContext
{
}
