using System.Data.Common;
using System.Globalization;
using System.Text;
using Microsoft.Data.SqlClient;

namespace CoursePlatform.Running;

/// <summary>
/// Collects what a SQL script gives back (result tables, messages, row counts and errors) in the order it
/// arrives, and turns it into plain text lines, close to SQL Server Management Studio's "Results to Text":
///
/// <code>
/// ProductId  Name      Price
/// ---------  --------  ------
/// 1          Notebook  60.00
///
/// (1 row affected)
/// Msg 547, Level 16, State 0, Line 3
/// The INSERT statement conflicted with the CHECK constraint "CK_Products_Price". ...
/// </code>
///
/// The lessons store these same lines as an example's output, the checker compares them, and the website
/// draws each table as a grid: a header line followed by a line of dashes starts a table, and the dashes
/// show where each column begins.
/// </summary>
public sealed class SqlOutput(int maxRowsShown = 200)
{
    private abstract record Item;
    private sealed record Text(string Line) : Item;
    private sealed record Error(string Header, string Message) : Item;
    private sealed record Heading(string Line) : Item;

    private sealed record Table(string[] Columns) : Item
    {
        public List<string[]> Rows { get; } = [];
        public int Hidden { get; set; }
        public bool CountUsed { get; set; }
    }

    private readonly List<Item> _items = [];

    /// <summary>Script lines with errors, for underlining them in the editor.</summary>
    public List<SqlMarker> Markers { get; } = [];

    public bool IsEmpty => _items.Count == 0;
    public bool HasErrors => _items.Any(i => i is Error);
    public int TableCount => _items.Count(i => i is Table);

    /// <summary>Starts a result table and returns a function that adds one row from the reader.</summary>
    public Action<SqlDataReader> StartTable(SqlDataReader reader)
    {
        var schema = reader.GetColumnSchema();
        var columns = Enumerable.Range(0, reader.FieldCount)
            .Select(i => string.IsNullOrEmpty(reader.GetName(i)) ? "(No column name)" : Clean(reader.GetName(i)))
            .ToArray();
        var table = new Table(columns);
        _items.Add(table);
        return r =>
        {
            if (table.Rows.Count >= maxRowsShown)
            {
                table.Hidden++;
                return;
            }
            table.Rows.Add(Enumerable.Range(0, r.FieldCount).Select(i => Cell(r, i, schema[i])).ToArray());
        };
    }

    /// <summary>
    /// A statement finished. SSMS shows "(N rows affected)" for INSERT, UPDATE and DELETE; for a SELECT the
    /// table already shows its rows, so a count that belongs to the table just before it is left out.
    /// </summary>
    public void RowCount(int count)
    {
        // A SELECT's own row count isn't shown: its table already shows the rows. A message, such as
        // "Warning: Null value is eliminated by an aggregate", can arrive between the table and its count.
        for (var i = _items.Count - 1; i >= 0; i--)
        {
            if (_items[i] is Table { CountUsed: false } t && t.Rows.Count + t.Hidden == count)
            {
                t.CountUsed = true;
                return;
            }
            if (_items[i] is not Text) break;
        }
        _items.Add(new Text(count == 1 ? "(1 row affected)" : $"({count} rows affected)"));
    }

    /// <summary>A message or an error from SQL Server. <paramref name="firstLine"/> is where its batch starts in the script.</summary>
    public void Add(SqlError e, int firstLine, bool markLines)
    {
        var message = e.Message.ReplaceLineEndings("\n");
        if (e.Class <= 10)
        {
            // PRINT, "The statement has been terminated.", and other information: shown as plain text.
            foreach (var text in message.Split('\n')) _items.Add(new Text(Clean(text, keepSpaces: true)));
            return;
        }
        var inProcedure = !string.IsNullOrEmpty(e.Procedure);
        var line = inProcedure ? e.LineNumber : firstLine + Math.Max(e.LineNumber, 1) - 1;
        var where = inProcedure ? $", Procedure {e.Procedure}, Line {line}" : $", Line {line}";
        _items.Add(new Error($"Msg {e.Number}, Level {e.Class}, State {e.State}{where}", Clean(message)));
        if (markLines && !inProcedure) Markers.Add(new SqlMarker(line, Clean(message)));
    }

    /// <summary>A problem found by the runner itself (a time limit, a lost connection).</summary>
    public void AddProblem(string message) => _items.Add(new Error("Stopped", message));

    public void AddText(string line) => _items.Add(new Text(line));

    public void AddHeading(string line) => _items.Add(new Heading(line));

    /// <summary>Adds everything another output collected (a step of a multi-window example).</summary>
    public void Append(SqlOutput other)
    {
        if (other.IsEmpty) _items.Add(new Text(SqlRunner.NothingToShow));
        else _items.AddRange(other._items);
    }

    public List<string> ToLines()
    {
        var lines = new List<string>();
        foreach (var item in _items)
        {
            switch (item)
            {
                case Heading h:
                    if (lines.Count > 0 && lines[^1] != "") lines.Add("");
                    lines.Add(h.Line);
                    break;
                case Text t:
                    lines.Add(t.Line);
                    break;
                case Error e:
                    lines.Add(e.Header);
                    lines.Add(e.Message);
                    break;
                case Table t:
                    if (lines.Count > 0 && lines[^1] != "" && !lines[^1].StartsWith(SqlRunner.StepMark, StringComparison.Ordinal)) lines.Add("");
                    var widths = t.Columns.Select((c, i) => Math.Max(c.Length, t.Rows.Count == 0 ? 0 : t.Rows.Max(r => r[i].Length))).ToArray();
                    lines.Add(Row(t.Columns, widths));
                    lines.Add(string.Join("  ", widths.Select(w => new string('-', Math.Max(w, 1)))));
                    lines.AddRange(t.Rows.Select(r => Row(r, widths)));
                    if (t.Hidden > 0) lines.Add($"(and {t.Hidden} more {(t.Hidden == 1 ? "row" : "rows")}, not shown)");
                    lines.Add("");
                    break;
            }
        }
        while (lines.Count > 0 && lines[^1] == "") lines.RemoveAt(lines.Count - 1);
        return lines.Count == 0 ? [SqlRunner.NothingToShow] : lines;
    }

    private static string Row(string[] cells, int[] widths)
    {
        var sb = new StringBuilder();
        for (var i = 0; i < cells.Length; i++)
        {
            if (i > 0) sb.Append("  ");
            sb.Append(cells[i].PadRight(widths[i]));
        }
        return sb.ToString().TrimEnd();
    }

    /// <summary>One value, written the way SSMS shows it.</summary>
    private static string Cell(SqlDataReader r, int i, DbColumn column)
    {
        if (r.IsDBNull(i)) return "NULL";
        var type = r.GetDataTypeName(i).ToLowerInvariant();
        var scale = column.NumericScale ?? 7;
        var inv = CultureInfo.InvariantCulture;
        return type switch
        {
            "bit" => r.GetBoolean(i) ? "1" : "0",
            "decimal" or "numeric" => r.GetSqlDecimal(i).ToString(),
            "money" or "smallmoney" => r.GetDecimal(i).ToString("0.0000", inv),
            "date" => r.GetDateTime(i).ToString("yyyy-MM-dd", inv),
            "datetime" => r.GetDateTime(i).ToString("yyyy-MM-dd HH:mm:ss.fff", inv),
            "smalldatetime" => r.GetDateTime(i).ToString("yyyy-MM-dd HH:mm:ss", inv),
            "datetime2" => r.GetDateTime(i).ToString("yyyy-MM-dd HH:mm:ss" + Fraction(scale), inv),
            "datetimeoffset" => r.GetDateTimeOffset(i).ToString("yyyy-MM-dd HH:mm:ss" + Fraction(scale) + " zzz", inv),
            "time" => DateTime.MinValue.Add(r.GetTimeSpan(i)).ToString("HH:mm:ss" + Fraction(scale), inv),
            "float" => r.GetDouble(i).ToString("R", inv),
            "real" => r.GetFloat(i).ToString("R", inv),
            "uniqueidentifier" => r.GetGuid(i).ToString().ToUpperInvariant(),
            "binary" or "varbinary" or "timestamp" or "rowversion" or "image" => "0x" + Convert.ToHexString((byte[])r.GetValue(i)),
            _ => Flat(Convert.ToString(r.GetValue(i), inv) ?? ""),
        };
    }

    private static string Fraction(int scale) => scale <= 0 ? "" : "." + new string('f', Math.Min(scale, 7));

    /// <summary>Keeps a value on one line, so the table stays a table. Spaces are kept (TRIM examples need them).</summary>
    private static string Flat(string text) =>
        text.Replace("\r\n", " ").Replace('\n', ' ').Replace('\r', ' ').Replace('\t', ' ');

    private static string Clean(string text, bool keepSpaces = false) => keepSpaces ? Flat(text).TrimEnd() : Flat(text).Trim();
}
