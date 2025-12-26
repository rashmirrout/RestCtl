using RestCtl.Core;

namespace RestCtl.Console;

/// <summary>
/// Renders an animated spinner with dynamic message updates
/// </summary>
public class SpinnerRenderer : IDisposable
{
    private int _currentFrame = 0;
    private Timer? _spinnerTimer;
    private string _currentMessage = "";
    private bool _isActive = false;
    private readonly object _lock = new();
    private bool _disposed = false;
    
    /// <summary>
    /// Gets whether the spinner is currently active
    /// </summary>
    public bool IsActive => _isActive;
    
    /// <summary>
    /// Starts the spinner animation
    /// </summary>
    /// <param name="initialMessage">Initial message to display</param>
    public void Start(string initialMessage = "Working...")
    {
        lock (_lock)
        {
            if (_isActive || _disposed) return;
            
            _isActive = true;
            _currentMessage = initialMessage;
            _currentFrame = 0;
            
            try
            {
                System.Console.CursorVisible = false;
            }
            catch
            {
                // Ignore if console doesn't support cursor visibility
            }
            
            _spinnerTimer = new Timer(
                _ => UpdateSpinner(),
                null,
                0,
                Constants.SpinnerRefreshMs);
        }
    }
    
    /// <summary>
    /// Updates the spinner message
    /// </summary>
    /// <param name="message">New message to display</param>
    public void UpdateMessage(string message)
    {
        lock (_lock)
        {
            _currentMessage = message;
        }
    }
    
    /// <summary>
    /// Stops the spinner animation
    /// </summary>
    /// <param name="clearLine">Whether to clear the spinner line</param>
    public void Stop(bool clearLine = true)
    {
        lock (_lock)
        {
            if (!_isActive) return;
            
            _isActive = false;
            _spinnerTimer?.Dispose();
            _spinnerTimer = null;
            
            if (clearLine)
            {
                ClearCurrentLine();
            }
            
            try
            {
                System.Console.CursorVisible = true;
            }
            catch
            {
                // Ignore if console doesn't support cursor visibility
            }
        }
    }
    
    /// <summary>
    /// Stops spinner, writes a completion message, and shows result
    /// </summary>
    /// <param name="message">Completion message</param>
    /// <param name="success">Whether operation was successful</param>
    public void Complete(string message, bool success = true)
    {
        Stop(clearLine: true);
        
        var symbol = success ? "✓" : "✗";
        var color = success ? ConsoleColor.Green : ConsoleColor.Red;
        
        var originalColor = System.Console.ForegroundColor;
        System.Console.ForegroundColor = color;
        System.Console.Write(symbol);
        System.Console.ForegroundColor = originalColor;
        System.Console.WriteLine($" {message}");
    }
    
    private void UpdateSpinner()
    {
        lock (_lock)
        {
            if (!_isActive) return;
            
            try
            {
                var consoleWidth = GetConsoleWidth();
                var frame = Constants.SpinnerFrames[_currentFrame];
                var displayMessage = $"{frame} {_currentMessage}";
                
                // Truncate if too long
                if (displayMessage.Length > consoleWidth - 1)
                {
                    displayMessage = displayMessage.Substring(0, consoleWidth - 4) + "...";
                }
                
                // Pad to clear previous content
                var paddedMessage = displayMessage.PadRight(consoleWidth - 1);
                
                System.Console.Write($"\r{paddedMessage}");
                
                _currentFrame = (_currentFrame + 1) % Constants.SpinnerFrames.Length;
            }
            catch
            {
                // Ignore console write errors
            }
        }
    }
    
    private void ClearCurrentLine()
    {
        try
        {
            var consoleWidth = GetConsoleWidth();
            System.Console.Write("\r" + new string(' ', consoleWidth - 1) + "\r");
        }
        catch
        {
            System.Console.WriteLine();
        }
    }
    
    private static int GetConsoleWidth()
    {
        try
        {
            return System.Console.WindowWidth > 0 ? System.Console.WindowWidth : 80;
        }
        catch
        {
            return 80;
        }
    }
    
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Stop();
        GC.SuppressFinalize(this);
    }
}
