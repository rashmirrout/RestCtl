using Newtonsoft.Json.Linq;
using Spectre.Console;

namespace RestCtl.Rendering;

/// <summary>
/// Renders JSON data as colored tables using Spectre.Console
/// </summary>
public class TableRenderer
{
    private readonly bool _useColors;
    
    public TableRenderer(bool useColors = true)
    {
        _useColors = useColors;
    }
    
    /// <summary>
    /// Renders JSON data as a table
    /// </summary>
    /// <param name="json">JSON data to render</param>
    /// <param name="title">Optional table title</param>
    /// <param name="summary">When true, collapse arrays to "[N items]" instead of expanding</param>
    public void Render(JToken json, string? title = null, bool summary = false)
    {
        var tableType = TableDetector.GetTableType(json);
        
        switch (tableType)
        {
            case TableType.ArrayOfObjects:
                RenderArrayOfObjects((JArray)json, title, summary);
                break;
                
            case TableType.SingleObject:
                // Check if this object contains a primary array that should be rendered
                if (json is JObject obj && TableDetector.TryExtractPrimaryArray(obj, out var primaryArray, out var arrayPropertyName))
                {
                    // Always render the summary table first (uniform approach)
                    RenderSingleObject(obj, title, summary: true);
                    
                    // In non-summary mode, also render the expanded array table
                    if (!summary)
                    {
                        AnsiConsole.WriteLine(); // Add spacing between tables
                        RenderArrayOfObjects(primaryArray!, arrayPropertyName, summary);
                    }
                }
                else
                {
                    RenderSingleObject((JObject)json, title, summary);
                }
                break;
                
            case TableType.SimpleArray:
                RenderSimpleArray((JArray)json, title);
                break;
                
            default:
                // Fallback to JSON output
                AnsiConsole.WriteLine(json.ToString());
                break;
        }
    }
    
    private void RenderArrayOfObjects(JArray array, string? title, bool summary = false)
    {
        if (array.Count == 0)
        {
            AnsiConsole.MarkupLine("[grey]No results[/]");
            return;
        }
        
        var columns = TableDetector.ExtractColumns(array);
        var table = CreateTable(title);
        
        // Add columns
        foreach (var col in columns)
        {
            var header = FormatColumnHeader(col);
            table.AddColumn(new TableColumn(header));
        }
        
        // Add rows
        foreach (var item in array.OfType<JObject>())
        {
            var row = new List<string>();
            foreach (var col in columns)
            {
                var value = GetCellValue(item, col, summary);
                var formattedValue = FormatCellValue(value, col);
                row.Add(formattedValue);
            }
            table.AddRow(row.ToArray());
        }
        
        AnsiConsole.Write(table);
    }
    
    private void RenderSingleObject(JObject obj, string? title, bool summary = false)
    {
        var table = CreateTable(title);
        table.AddColumn("Property");
        table.AddColumn("Value");
        
        var flattened = TableDetector.FlattenObject(obj, summary);
        
        foreach (var kvp in flattened)
        {
            var propName = FormatColumnHeader(kvp.Key);
            var value = FormatCellValue(kvp.Value, kvp.Key);
            table.AddRow(propName, value);
        }
        
        AnsiConsole.Write(table);
    }
    
    private void RenderSimpleArray(JArray array, string? title)
    {
        var table = CreateTable(title);
        table.AddColumn("#");
        table.AddColumn("Value");
        
        var index = 1;
        foreach (var item in array)
        {
            var value = item.ToString();
            var formattedValue = FormatCellValue(value, "value");
            table.AddRow(index.ToString(), formattedValue);
            index++;
        }
        
        AnsiConsole.Write(table);
    }
    
    private Table CreateTable(string? title)
    {
        var table = new Table();
        table.Border(TableBorder.Rounded);
        
        if (!string.IsNullOrEmpty(title))
        {
            table.Title(title);
        }
        
        return table;
    }
    
    private static string FormatColumnHeader(string columnName)
    {
        // Convert camelCase/snake_case to Title Case
        var result = System.Text.RegularExpressions.Regex.Replace(
            columnName, 
            "([a-z])([A-Z])", 
            "$1 $2");
        result = result.Replace("_", " ").Replace(".", " › ");
        
        // Capitalize first letter of each word
        return System.Globalization.CultureInfo.CurrentCulture.TextInfo
            .ToTitleCase(result.ToLower());
    }
    
    private string GetCellValue(JObject obj, string column, bool summary = false)
    {
        var token = obj[column];
        if (token == null)
        {
            return "";
        }
        
        if (token is JArray arr)
        {
            // In summary mode, always collapse arrays to "[N items]"
            if (summary)
            {
                return $"[{arr.Count} items]";
            }
            // In normal mode, expand small arrays of simple values
            if (arr.Count <= 3 && arr.All(i => i is JValue))
            {
                return string.Join(", ", arr.Select(i => i.ToString()));
            }
            return $"[{arr.Count} items]";
        }
        
        if (token is JObject)
        {
            return "[object]";
        }
        
        return token.ToString();
    }
    
    private string FormatCellValue(string value, string columnName)
    {
        if (string.IsNullOrEmpty(value))
        {
            return "[grey]-[/]";
        }
        
        if (!_useColors)
        {
            return Markup.Escape(value);
        }
        
        // Check if this is a status column or status value
        if (ColorProvider.IsStatusColumn(columnName) || ColorProvider.IsStatusValue(value))
        {
            return ColorProvider.ColorizeByStatus(value, value);
        }
        
        // Check for boolean values
        if (value.Equals("true", StringComparison.OrdinalIgnoreCase))
        {
            return "[green]✓[/]";
        }
        if (value.Equals("false", StringComparison.OrdinalIgnoreCase))
        {
            return "[red]✗[/]";
        }
        
        return Markup.Escape(value);
    }
    
    /// <summary>
    /// Renders a summary line showing counts
    /// </summary>
    /// <param name="total">Total count</param>
    /// <param name="passed">Passed count</param>
    /// <param name="failed">Failed count</param>
    public void RenderSummary(int total, int passed, int failed)
    {
        var warnings = total - passed - failed;
        
        AnsiConsole.WriteLine();
        AnsiConsole.Markup($"[bold]Summary:[/] ");
        AnsiConsole.Markup($"[green]{passed} passed[/] ");
        if (failed > 0)
        {
            AnsiConsole.Markup($"[red]{failed} failed[/] ");
        }
        if (warnings > 0)
        {
            AnsiConsole.Markup($"[yellow]{warnings} warnings[/] ");
        }
        AnsiConsole.MarkupLine($"[grey]({total} total)[/]");
    }
}
