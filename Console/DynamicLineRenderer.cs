namespace RestCtl.Console;

/// <summary>
/// Renders dynamic single-line updates that can be overwritten
/// </summary>
public class DynamicLineRenderer
{
    private readonly object _lock = new();
    private int _lastLineLength = 0;
    
    /// <summary>
    /// Writes a line that can be overwritten by subsequent calls
    /// </summary>
    /// <param name="message">Message to display</param>
    /// <param name="truncate">Whether to truncate to console width</param>
    public void Write(string message, bool truncate = true)
    {
        lock (_lock)
        {
            try
            {
                var consoleWidth = ConsoleHelper.GetConsoleWidth();
                var displayMessage = message;
                
                if (truncate && displayMessage.Length > consoleWidth - 1)
                {
                    displayMessage = displayMessage.Substring(0, consoleWidth - 4) + "...";
                }
                
                // Clear previous content and write new
                var padding = Math.Max(0, _lastLineLength - displayMessage.Length);
                System.Console.Write($"\r{displayMessage}{new string(' ', padding)}");
                
                _lastLineLength = displayMessage.Length;
            }
            catch
            {
                // Ignore console errors
            }
        }
    }
    
    /// <summary>
    /// Writes a line with color
    /// </summary>
    /// <param name="message">Message to display</param>
    /// <param name="color">Console color</param>
    /// <param name="truncate">Whether to truncate to console width</param>
    public void WriteColored(string message, ConsoleColor color, bool truncate = true)
    {
        lock (_lock)
        {
            var originalColor = System.Console.ForegroundColor;
            System.Console.ForegroundColor = color;
            Write(message, truncate);
            System.Console.ForegroundColor = originalColor;
        }
    }
    
    /// <summary>
    /// Clears the current dynamic line
    /// </summary>
    public void Clear()
    {
        lock (_lock)
        {
            try
            {
                var consoleWidth = ConsoleHelper.GetConsoleWidth();
                System.Console.Write("\r" + new string(' ', consoleWidth - 1) + "\r");
                _lastLineLength = 0;
            }
            catch
            {
                System.Console.WriteLine();
            }
        }
    }
    
    /// <summary>
    /// Finishes the current line and moves cursor to next line
    /// </summary>
    public void FinishLine()
    {
        lock (_lock)
        {
            System.Console.WriteLine();
            _lastLineLength = 0;
        }
    }
    
    /// <summary>
    /// Writes a completion message and moves to next line
    /// </summary>
    /// <param name="message">Completion message</param>
    public void Complete(string message)
    {
        Clear();
        System.Console.WriteLine(message);
    }
}
