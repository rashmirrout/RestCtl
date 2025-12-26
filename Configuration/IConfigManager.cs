namespace RestCtl.Configuration;

/// <summary>
/// Interface for managing RestCtl configuration
/// </summary>
public interface IConfigManager
{
    /// <summary>
    /// Gets the current configuration
    /// </summary>
    ConfigModel Config { get; }
    
    /// <summary>
    /// Loads configuration from file
    /// </summary>
    /// <returns>Loaded configuration</returns>
    ConfigModel Load();
    
    /// <summary>
    /// Saves current configuration to file
    /// </summary>
    void Save();
    
    /// <summary>
    /// Gets the effective base URL (from args, env, or config)
    /// </summary>
    /// <param name="commandLineBaseUrl">Base URL from command line</param>
    /// <returns>Effective base URL</returns>
    string? GetEffectiveBaseUrl(string? commandLineBaseUrl = null);
    
    /// <summary>
    /// Gets the effective API key (from args, env, or config)
    /// </summary>
    /// <param name="commandLineApiKey">API key from command line</param>
    /// <returns>Effective API key</returns>
    string? GetEffectiveApiKey(string? commandLineApiKey = null);
    
    /// <summary>
    /// Sets a configuration value
    /// </summary>
    /// <param name="key">Configuration key</param>
    /// <param name="value">Configuration value</param>
    void SetValue(string key, string value);
    
    /// <summary>
    /// Gets a configuration value
    /// </summary>
    /// <param name="key">Configuration key</param>
    /// <returns>Configuration value or null</returns>
    string? GetValue(string key);
    
    /// <summary>
    /// Adds or updates a server profile
    /// </summary>
    /// <param name="profile">Profile to add/update</param>
    void SetProfile(ServerProfile profile);
    
    /// <summary>
    /// Gets a server profile by name
    /// </summary>
    /// <param name="name">Profile name</param>
    /// <returns>Profile or null</returns>
    ServerProfile? GetProfile(string name);
    
    /// <summary>
    /// Removes a server profile
    /// </summary>
    /// <param name="name">Profile name to remove</param>
    /// <returns>True if removed</returns>
    bool RemoveProfile(string name);
    
    /// <summary>
    /// Sets the active profile
    /// </summary>
    /// <param name="name">Profile name</param>
    /// <returns>True if profile exists and was set</returns>
    bool SetActiveProfile(string name);
    
    /// <summary>
    /// Gets the configuration file path
    /// </summary>
    string ConfigFilePath { get; }
}
