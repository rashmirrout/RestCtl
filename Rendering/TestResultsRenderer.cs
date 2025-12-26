using Newtonsoft.Json.Linq;
using Spectre.Console;

namespace RestCtl.Rendering;

/// <summary>
/// Specialized renderer for test results responses
/// </summary>
public class TestResultsRenderer
{
    private readonly bool _useColors;
    
    public TestResultsRenderer(bool useColors = true)
    {
        _useColors = useColors;
    }
    
    /// <summary>
    /// Checks if the JSON object is a test results response
    /// </summary>
    public bool IsTestResultsResponse(JObject obj)
    {
        // Check for test results structure indicators
        return obj.ContainsKey("results") && 
               obj["results"] is JArray &&
               (obj.ContainsKey("totalTests") || obj.ContainsKey("passedTests") || obj.ContainsKey("testName"));
    }
    
    /// <summary>
    /// Renders test results with summary and detailed table
    /// </summary>
    public void Render(JObject obj)
    {
        // Render summary header
        RenderSummaryHeader(obj);
        
        // Render results table
        var results = obj["results"] as JArray;
        if (results != null && results.Count > 0)
        {
            AnsiConsole.WriteLine();
            RenderResultsTable(results);
        }
        
        // Render module statistics if available
        var moduleStats = obj["moduleStatistics"] as JObject;
        if (moduleStats != null)
        {
            AnsiConsole.WriteLine();
            RenderModuleStatistics(moduleStats);
        }
    }
    
    private void RenderSummaryHeader(JObject obj)
    {
        var table = new Table();
        table.Border(TableBorder.Rounded);
        table.Title("[bold]Test Execution Summary[/]");
        table.AddColumn("Property");
        table.AddColumn("Value");
        
        // Key metadata fields to show
        AddRowIfExists(table, obj, "taskId", "Task ID");
        AddRowIfExists(table, obj, "testName", "Test Name");
        AddRowIfExists(table, obj, "status", "Status");
        
        // Task metadata if available
        var taskMetadata = obj["taskMetadata"] as JObject;
        if (taskMetadata != null)
        {
            AddRowIfExists(table, taskMetadata, "friendlyName", "Friendly Name");
            AddRowIfExists(table, taskMetadata, "testStatus", "Test Status");
        }
        
        AddRowIfExists(table, obj, "enqueuedAt", "Enqueued At");
        AddRowIfExists(table, obj, "startedAt", "Started At");
        AddRowIfExists(table, obj, "completedAt", "Completed At");
        AddRowIfExists(table, obj, "duration", "Duration");
        
        // Test statistics
        var totalTests = obj["totalTests"]?.Value<int>() ?? 0;
        var passedTests = obj["passedTests"]?.Value<int>() ?? 0;
        var failedTests = obj["failedTests"]?.Value<int>() ?? 0;
        var successRate = obj["successRate"]?.Value<double>() ?? 0;
        
        if (totalTests > 0)
        {
            table.AddRow("Total Tests", totalTests.ToString());
            table.AddRow("Passed", _useColors ? $"[green]{passedTests}[/]" : passedTests.ToString());
            table.AddRow("Failed", _useColors ? (failedTests > 0 ? $"[red]{failedTests}[/]" : "0") : failedTests.ToString());
            table.AddRow("Success Rate", $"{successRate:F1}%");
        }
        
        AnsiConsole.Write(table);
    }
    
    private void AddRowIfExists(Table table, JObject obj, string key, string displayName)
    {
        var value = obj[key];
        if (value != null && value.Type != JTokenType.Null)
        {
            table.AddRow(displayName, Markup.Escape(value.ToString()));
        }
    }
    
    private void RenderResultsTable(JArray results)
    {
        var table = new Table();
        table.Border(TableBorder.Rounded);
        table.Title("[bold]Individual Test Results[/]");
        
        // Add columns for test results
        table.AddColumn(new TableColumn("#").Centered());
        table.AddColumn(new TableColumn("Status").Centered());
        table.AddColumn("Test Name");
        table.AddColumn("Message");
        table.AddColumn(new TableColumn("Duration").RightAligned());
        
        var index = 1;
        foreach (var result in results.OfType<JObject>())
        {
            var testName = result["testName"]?.ToString() ?? "Unknown";
            var isSuccess = result["isSuccess"]?.Value<bool>() ?? false;
            var message = result["message"]?.ToString() ?? "";
            var durationMs = result["durationMs"]?.Value<int>() ?? 0;
            
            // Format status with color
            string status;
            if (_useColors)
            {
                status = isSuccess ? "[green]✓ PASS[/]" : "[red]✗ FAIL[/]";
            }
            else
            {
                status = isSuccess ? "PASS" : "FAIL";
            }
            
            // Truncate long messages
            if (message.Length > 60)
            {
                message = message.Substring(0, 57) + "...";
            }
            
            // Format duration
            var duration = FormatDuration(durationMs);
            
            table.AddRow(
                index.ToString(),
                status,
                Markup.Escape(testName),
                Markup.Escape(message),
                duration
            );
            index++;
        }
        
        AnsiConsole.Write(table);
    }
    
    private void RenderModuleStatistics(JObject moduleStats)
    {
        var table = new Table();
        table.Border(TableBorder.Rounded);
        table.Title("[bold]Module Statistics[/]");
        
        table.AddColumn("Module");
        table.AddColumn(new TableColumn("Total").Centered());
        table.AddColumn(new TableColumn("Passed").Centered());
        table.AddColumn(new TableColumn("Failed").Centered());
        table.AddColumn(new TableColumn("Success %").Centered());
        table.AddColumn(new TableColumn("Avg Duration").RightAligned());
        
        foreach (var prop in moduleStats.Properties())
        {
            var stats = prop.Value as JObject;
            if (stats == null) continue;
            
            var moduleName = stats["moduleName"]?.ToString() ?? prop.Name;
            var total = stats["totalTests"]?.Value<int>() ?? 0;
            var passed = stats["passedTests"]?.Value<int>() ?? 0;
            var failed = stats["failedTests"]?.Value<int>() ?? 0;
            var successRate = stats["successRate"]?.Value<double>() ?? 0;
            var avgDuration = stats["averageDurationMs"]?.Value<double>() ?? 0;
            
            string passedStr = _useColors ? $"[green]{passed}[/]" : passed.ToString();
            string failedStr = _useColors ? (failed > 0 ? $"[red]{failed}[/]" : "0") : failed.ToString();
            
            table.AddRow(
                Markup.Escape(moduleName),
                total.ToString(),
                passedStr,
                failedStr,
                $"{successRate:F1}%",
                FormatDuration((int)avgDuration)
            );
        }
        
        AnsiConsole.Write(table);
    }
    
    private static string FormatDuration(int milliseconds)
    {
        if (milliseconds < 1000)
        {
            return $"{milliseconds}ms";
        }
        else if (milliseconds < 60000)
        {
            return $"{milliseconds / 1000.0:F1}s";
        }
        else
        {
            var minutes = milliseconds / 60000;
            var seconds = (milliseconds % 60000) / 1000.0;
            return $"{minutes}m {seconds:F0}s";
        }
    }
}
