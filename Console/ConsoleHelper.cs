namespace RestCtl.Console;

/// <summary>
/// Helper utilities for console operations
/// </summary>
public static class ConsoleHelper
{
    /// <summary>
    /// Gets the console width, with fallback
    /// </summary>
    /// <returns>Console width in characters</returns>
    public static int GetConsoleWidth()
    {
        try
        {
            var width = System.Console.WindowWidth;
            return width > 0 ? width : 80;
        }
        catch
        {
            return 80;
        }
    }
    
    /// <summary>
    /// Gets the console height, with fallback
    /// </summary>
    /// <returns>Console height in lines</returns>
    public static int GetConsoleHeight()
    {
        try
        {
            var height = System.Console.WindowHeight;
            return height > 0 ? height : 24;
        }
        catch
        {
            return 24;
        }
    }
    
    /// <summary>
    /// Truncates a string to fit console width
    /// </summary>
    /// <param name="text">Text to truncate</param>
    /// <param name="maxLength">Maximum length (defaults to console width - 1)</param>
    /// <param name="ellipsis">Ellipsis string to append</param>
    /// <returns>Truncated string</returns>
    public static string Truncate(string text, int? maxLength = null, string ellipsis = "...")
    {
        var max = maxLength ?? GetConsoleWidth() - 1;
        if (string.IsNullOrEmpty(text) || text.Length <= max)
        {
            return text;
        }
        
        return text.Substring(0, max - ellipsis.Length) + ellipsis;
    }
    
    /// <summary>
    /// Writes a line with specified color
    /// </summary>
    /// <param name="message">Message to write</param>
    /// <param name="color">Console color</param>
    public static void WriteLineColored(string message, ConsoleColor color)
    {
        var originalColor = System.Console.ForegroundColor;
        System.Console.ForegroundColor = color;
        System.Console.WriteLine(message);
        System.Console.ForegroundColor = originalColor;
    }
    
    /// <summary>
    /// Writes text with specified color (no newline)
    /// </summary>
    /// <param name="message">Message to write</param>
    /// <param name="color">Console color</param>
    public static void WriteColored(string message, ConsoleColor color)
    {
        var originalColor = System.Console.ForegroundColor;
        System.Console.ForegroundColor = color;
        System.Console.Write(message);
        System.Console.ForegroundColor = originalColor;
    }
    
    /// <summary>
    /// Writes a success message (green)
    /// </summary>
    /// <param name="message">Message to write</param>
    public static void WriteSuccess(string message)
    {
        WriteLineColored($"✓ {message}", ConsoleColor.Green);
    }
    
    /// <summary>
    /// Writes an error message (red)
    /// </summary>
    /// <param name="message">Message to write</param>
    public static void WriteError(string message)
    {
        WriteLineColored($"✗ {message}", ConsoleColor.Red);
    }
    
    /// <summary>
    /// Writes a warning message (yellow)
    /// </summary>
    /// <param name="message">Message to write</param>
    public static void WriteWarning(string message)
    {
        WriteLineColored($"⚠ {message}", ConsoleColor.Yellow);
    }
    
    /// <summary>
    /// Writes an info message (cyan)
    /// </summary>
    /// <param name="message">Message to write</param>
    public static void WriteInfo(string message)
    {
        WriteLineColored($"ℹ {message}", ConsoleColor.Cyan);
    }
    
    /// <summary>
    /// Checks if stdout is redirected (piped)
    /// </summary>
    /// <returns>True if redirected</returns>
    public static bool IsOutputRedirected()
    {
        try
        {
            return System.Console.IsOutputRedirected;
        }
        catch
        {
            return false;
        }
    }
    
    /// <summary>
    /// Checks if the console supports ANSI colors
    /// </summary>
    /// <returns>True if ANSI colors are supported</returns>
    public static bool SupportsAnsiColors()
    {
        // Windows 10+ supports ANSI colors in conhost
        // Also check if not redirected
        if (IsOutputRedirected())
        {
            return false;
        }
        
        var term = Environment.GetEnvironmentVariable("TERM");
        if (!string.IsNullOrEmpty(term) && term.Contains("color", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        
        // Windows Terminal and modern consoles support ANSI
        var wtSession = Environment.GetEnvironmentVariable("WT_SESSION");
        if (!string.IsNullOrEmpty(wtSession))
        {
            return true;
        }
        
        // Default to true on Windows 10+
        return Environment.OSVersion.Platform == PlatformID.Win32NT &&
               Environment.OSVersion.Version.Major >= 10;
    }
}
