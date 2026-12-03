using System.Text.Json;
using System.Text.Json.Serialization;

namespace ExoInvestigate.Kql;

public sealed record KqlColumn(string Name, string Type);

/// <summary>A query result: its columns, and its rows as the store returned them.</summary>
/// <param name="Partial">Why the store returned only part of the result, such as a size limit; null for a whole result.</param>
public sealed record KqlTable(IReadOnlyList<KqlColumn> Columns, IReadOnlyList<JsonElement[]> Rows, string? Partial = null)
{
    public static readonly KqlTable Empty = new([], []);

    public int IndexOf(string column) =>
        Columns.Select((c, i) => (c, i)).FirstOrDefault(x => string.Equals(x.c.Name, column, StringComparison.OrdinalIgnoreCase), (null!, -1)).Item2;

    /// <summary>The row with its column names, as the agent reads it.</summary>
    public IReadOnlyDictionary<string, JsonElement> Named(JsonElement[] row)
    {
        var named = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        for (var i = 0; i < Columns.Count && i < row.Length; i++)
        {
            named.TryAdd(Columns[i].Name, row[i]);
        }

        return named;
    }

    public KqlTable Take(int count) => this with { Rows = [.. Rows.Take(count)] };

    /// <summary>The text of a cell, without quotes; empty for null.</summary>
    public static string Text(JsonElement cell) => cell.ValueKind switch
    {
        JsonValueKind.String => cell.GetString() ?? "",
        JsonValueKind.Null or JsonValueKind.Undefined => "",
        _ => cell.GetRawText(),
    };

    /// <summary>The time in a cell, when it holds one.</summary>
    public static DateTimeOffset? Time(JsonElement cell) =>
        cell.ValueKind == JsonValueKind.String
        && DateTimeOffset.TryParse(cell.GetString(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AssumeUniversal | System.Globalization.DateTimeStyles.AdjustToUniversal, out var time)
            ? time
            : null;

    public static double? Number(JsonElement cell) => cell.ValueKind switch
    {
        JsonValueKind.Number => cell.GetDouble(),
        JsonValueKind.String when double.TryParse(cell.GetString(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value) => value,
        _ => null,
    };

    /// <summary>The first column of type datetime, preferring the usual time columns.</summary>
    public int TimeColumn()
    {
        foreach (var name in (string[])["TimeGenerated", "timestamp", "OccurredAt", "at"])
        {
            if (IndexOf(name) is >= 0 and var index && IsTime(Columns[index]))
            {
                return index;
            }
        }

        return Columns.Select((c, i) => (c, i)).FirstOrDefault(x => IsTime(x.c), (null!, -1)).Item2;
    }

    private static bool IsTime(KqlColumn column) => column.Type.Equals("datetime", StringComparison.OrdinalIgnoreCase) || column.Type.Equals("DateTime", StringComparison.Ordinal);
}

/// <summary>Reads and writes a result file: <c>{"columns": [...], "rows": [[...]]}</c>.</summary>
public static class KqlTableFile
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web) { WriteIndented = false };

    public static void Write(string path, KqlTable table)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        AtomicFile.Write(path, JsonSerializer.Serialize(new FileShape(table.Columns, table.Rows), Options));
    }

    public static KqlTable Read(string path)
    {
        if (!File.Exists(path))
        {
            return KqlTable.Empty;
        }

        var shape = JsonSerializer.Deserialize<FileShape>(File.ReadAllText(path), Options);
        return shape is null ? KqlTable.Empty : new KqlTable(shape.Columns, shape.Rows);
    }

    private sealed record FileShape(
        [property: JsonPropertyName("columns")] IReadOnlyList<KqlColumn> Columns,
        [property: JsonPropertyName("rows")] IReadOnlyList<JsonElement[]> Rows);
}
