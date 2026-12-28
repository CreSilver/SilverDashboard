using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace SilverDashboard.Models;

/// @brief Stores the identity, launch data, icon, and pin position of a quick-launch app.
public class QuickAppItem
{
    public const int MaxPinnedApps = 8;

    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string Arguments { get; set; } = string.Empty;
    public byte[]? IconData { get; set; }
    public int? PinnedSlot { get; set; } // 0..7 if pinned to LaunchDash
}

/// <summary>One pinned audio source: either a file or a folder scanned for supported tracks.</summary>
public class MusicPinItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Path { get; set; } = string.Empty;
    public bool IsFolder { get; set; }
    public bool IsPinned { get; set; }
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;
}

/// @brief Represents a task and its placement in the to-do dashboard.
public class TodoItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Title { get; set; } = string.Empty;
    public bool IsCompleted { get; set; }
    public bool IsMain { get; set; } = true; // true = right side (main), false = secondary
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

/// @brief Identifies the content kind stored in a notebook block.
public enum NotebookBlockType
{
    Text,
    Table,
    Progress,
    Graph
}

/// @brief Selects the visualization type of a notebook graph block.
public enum NotebookGraphType
{
    Scatter,
    Bar,
    Pie
}

/// @brief Selects the visual form of a notebook progress indicator.
public enum NotebookProgressDisplayType
{
    Bar,
    Circle
}

/// @brief Selects how notebook progress updates change a value.
public enum NotebookProgressInputMode
{
    SetValue,
    AddPoints
}

/// @brief Stores the content and table or progress data for one notebook block.
public class NotebookBlock
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public NotebookBlockType Type { get; set; } = NotebookBlockType.Text;
    public string Text { get; set; } = string.Empty;
    public List<List<string>> TableRows { get; set; } = new();
    public List<double> TableColumnWidths { get; set; } = new();
    public List<NotebookTableCellStyle> TableCellStyles { get; set; } = new();
    public List<NotebookTableMerge> TableMerges { get; set; } = new();
    public List<NotebookProgressItem> ProgressItems { get; set; } = new() { new() };
    public NotebookProgressInputMode ProgressInputMode { get; set; }
    public NotebookGraphType GraphType { get; set; } = NotebookGraphType.Bar;
    public string GraphTitle { get; set; } = string.Empty;
    public double GraphMinValue { get; set; }
    public List<NotebookGraphPoint> GraphPoints { get; set; } = new();
}

/// @brief Stores a single data entry for a notebook graph block.
public class NotebookGraphPoint
{
    public string Label { get; set; } = string.Empty;
    public double X { get; set; }
    public double Y { get; set; }
}

/// @brief Stores one labeled value and display configuration for notebook progress.
public class NotebookProgressItem
{
    public string Label { get; set; } = string.Empty;
    public int Value { get; set; }
    public int Maximum { get; set; } = 100;
    public NotebookProgressDisplayType DisplayType { get; set; }
}

/// @brief Stores formatting information for an individual notebook table cell.
public class NotebookTableCellStyle
{
    public int Row { get; set; }
    public int Column { get; set; }
    public string? BackgroundColor { get; set; }
    public bool IsHighlighted { get; set; }
    public string HorizontalAlignment { get; set; } = "Left";
    public List<NotebookTableTextRange> BoldRanges { get; set; } = new();
    public List<NotebookTableTextRange> ItalicRanges { get; set; } = new();
}

/// @brief Defines a character range with text emphasis in a table cell.
public class NotebookTableTextRange
{
    public int Start { get; set; }
    public int Length { get; set; }
}

/// @brief Defines a merged rectangle of cells in a notebook table.
public class NotebookTableMerge
{
    public int Row { get; set; }
    public int Column { get; set; }
    public int RowSpan { get; set; } = 1;
    public int ColumnSpan { get; set; } = 1;
}

/// @brief Stores notebook identity, appearance, content blocks, and persistence metadata.
public class NotebookData
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string Name { get; set; } = "Notebook";
    public string ColorHex { get; set; } = "#2563EB";
    public string Icon { get; set; } = "note";
    public int Order { get; set; }
    public List<NotebookBlock> Blocks { get; set; } = new();
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    [JsonIgnore]
    public string FileName { get; set; } = string.Empty;

    [JsonIgnore]
    public long FileLength { get; set; }

    [JsonIgnore]
    public long LastWriteUtcTicks { get; set; }
}
