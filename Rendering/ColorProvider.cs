using RestCtl.Core;
using Spectre.Console;

namespace RestCtl.Rendering;

/// <summary>
/// Provides color mappings for result status values
/// </summary>
public static class ColorProvider
{
    /// <summary>
    /// Gets the Spectre.Console color for a result status
    /// </summary>
    /// <param name="status">Status string (PASS, FAIL, WARN, etc.)</param>
    /// <returns>Appropriate color</returns>
    public static Color GetStatusColor(string? status)
    {
        if (string.IsNullOrEmpty(status))
        {
            return Color.Default;
        }
        
        return status.ToUpperInvariant() switch
        {
            Constants.ResultStatus.Pass or Constants.ResultStatus.Success => Color.Green,
            Constants.ResultStatus.Fail or Constants.ResultStatus.Error => Color.Red,
            Constants.ResultStatus.Warn or Constants.ResultStatus.Warning => Color.Yellow,
            "RUNNING" or "PENDING" or "IN_PROGRESS" => Color.Blue,
            "SKIPPED" or "SKIP" => Color.Grey,
            _ => Color.Default
        };
    }
    
    /// <summary>
    /// Gets the Console color for a result status
    /// </summary>
    /// <param name="status">Status string</param>
    /// <returns>Console color</returns>
    public static ConsoleColor GetConsoleColor(string? status)
    {
        if (string.IsNullOrEmpty(status))
        {
            return ConsoleColor.Gray;
        }
        
        return status.ToUpperInvariant() switch
        {
            Constants.ResultStatus.Pass or Constants.ResultStatus.Success => ConsoleColor.Green,
            Constants.ResultStatus.Fail or Constants.ResultStatus.Error => ConsoleColor.Red,
            Constants.ResultStatus.Warn or Constants.ResultStatus.Warning => ConsoleColor.Yellow,
            "RUNNING" or "PENDING" or "IN_PROGRESS" => ConsoleColor.Blue,
            "SKIPPED" or "SKIP" => ConsoleColor.Gray,
            _ => ConsoleColor.Gray
        };
    }
    
    /// <summary>
    /// Wraps text with Spectre.Console markup for color
    /// </summary>
    /// <param name="text">Text to color</param>
    /// <param name="status">Status to determine color</param>
    /// <returns>Markup string</returns>
    public static string ColorizeByStatus(string text, string? status)
    {
        var color = GetStatusColor(status);
        if (color == Color.Default)
        {
            return Markup.Escape(text);
        }
        
        return $"[{color.ToMarkup()}]{Markup.Escape(text)}[/]";
    }
    
    /// <summary>
    /// Checks if a value appears to be a status field
    /// </summary>
    /// <param name="value">Value to check</param>
    /// <returns>True if it looks like a status</returns>
    public static bool IsStatusValue(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return false;
        }
        
        var upper = value.ToUpperInvariant();
        return upper is Constants.ResultStatus.Pass 
            or Constants.ResultStatus.Fail 
            or Constants.ResultStatus.Warn
            or Constants.ResultStatus.Warning
            or Constants.ResultStatus.Success
            or Constants.ResultStatus.Error
            or "RUNNING" 
            or "PENDING" 
            or "IN_PROGRESS"
            or "SKIPPED"
            or "SKIP";
    }
    
    /// <summary>
    /// Checks if a column name likely contains status values
    /// </summary>
    /// <param name="columnName">Column name to check</param>
    /// <returns>True if likely a status column</returns>
    public static bool IsStatusColumn(string? columnName)
    {
        if (string.IsNullOrEmpty(columnName))
        {
            return false;
        }
        
        var lower = columnName.ToLowerInvariant();
        return lower.Contains("status") 
            || lower.Contains("result") 
            || lower.Contains("state")
            || lower == "pass"
            || lower == "passed";
    }
}
