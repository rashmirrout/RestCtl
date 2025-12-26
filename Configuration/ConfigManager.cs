using Microsoft.Extensions.Logging;
using RestCtl.Core;
using Newtonsoft.Json;

namespace RestCtl.Configuration;

/// <summary>
/// Manages RestCtl configuration with file persistence
/// </summary>
public class ConfigManager : IConfigManager
{
    private readonly ILogger<ConfigManager> _logger;
    private ConfigModel _config;
    
    public ConfigModel Config => _config;
    public string ConfigFilePath { get; }
    
    public ConfigManager(ILogger<ConfigManager> logger)
    {
        _logger = logger;
        
        var configDir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Constants.ConfigDirectoryName);
        
        ConfigFilePath = Path.Combine(configDir, Constants.ConfigFileName);
        _config = Load();
    }
    
    public ConfigModel Load()
    {
        try
        {
            if (File.Exists(ConfigFilePath))
            {
                var json = File.ReadAllText(ConfigFilePath);
                var config = JsonConvert.DeserializeObject<ConfigModel>(json);
                if (config != null)
                {
                    _config = config;
                    _logger.LogDebug("Loaded configuration from {Path}", ConfigFilePath);
                    return _config;
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load configuration from {Path}", ConfigFilePath);
        }
        
        _config = new ConfigModel();
        return _config;
    }
    
    public void Save()
    {
        try
        {
            var directory = Path.GetDirectoryName(ConfigFilePath);
            if (!string.IsNullOrEmpty(directory))
            {
                Directory.CreateDirectory(directory);
            }
            
            var json = JsonConvert.SerializeObject(_config, Formatting.Indented);
            File.WriteAllText(ConfigFilePath, json);
            _logger.LogDebug("Saved configuration to {Path}", ConfigFilePath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save configuration to {Path}", ConfigFilePath);
            throw;
        }
    }
    
    public string? GetEffectiveBaseUrl(string? commandLineBaseUrl = null)
    {
        // Priority: Command line > Environment variable > Active profile > Config
        if (!string.IsNullOrEmpty(commandLineBaseUrl))
        {
            return commandLineBaseUrl;
        }
        
        var envUrl = Environment.GetEnvironmentVariable(Constants.EnvVars.BaseUrl);
        if (!string.IsNullOrEmpty(envUrl))
        {
            return envUrl;
        }
        
        if (!string.IsNullOrEmpty(_config.ActiveProfile) && 
            _config.Profiles.TryGetValue(_config.ActiveProfile, out var profile))
        {
            return profile.BaseUrl;
        }
        
        return _config.BaseUrl;
    }
    
    public string? GetEffectiveApiKey(string? commandLineApiKey = null)
    {
        // Priority: Command line > Environment variable > Active profile > Config
        if (!string.IsNullOrEmpty(commandLineApiKey))
        {
            return commandLineApiKey;
        }
        
        var envKey = Environment.GetEnvironmentVariable(Constants.EnvVars.ApiKey);
        if (!string.IsNullOrEmpty(envKey))
        {
            return envKey;
        }
        
        if (!string.IsNullOrEmpty(_config.ActiveProfile) && 
            _config.Profiles.TryGetValue(_config.ActiveProfile, out var profile))
        {
            return profile.ApiKey;
        }
        
        return _config.ApiKey;
    }
    
    public void SetValue(string key, string value)
    {
        switch (key.ToLowerInvariant())
        {
            case "baseurl":
            case "base-url":
            case "url":
                _config.BaseUrl = value;
                break;
                
            case "apikey":
            case "api-key":
            case "key":
                _config.ApiKey = value;
                break;
                
            case "format":
            case "output":
                if (Enum.TryParse<OutputFormat>(value, true, out var format))
                {
                    _config.DefaultFormat = format;
                }
                break;
                
            case "colors":
            case "use-colors":
                _config.UseColors = bool.TryParse(value, out var useColors) && useColors;
                break;
                
            case "poll-interval":
            case "pollinterval":
                if (int.TryParse(value, out var pollInterval))
                {
                    _config.PollIntervalSeconds = pollInterval;
                }
                break;
                
            case "poll-timeout":
            case "polltimeout":
                if (int.TryParse(value, out var pollTimeout))
                {
                    _config.PollTimeoutSeconds = pollTimeout;
                }
                break;
                
            case "timeout":
            case "request-timeout":
                if (int.TryParse(value, out var timeout))
                {
                    _config.RequestTimeoutSeconds = timeout;
                }
                break;
                
            case "verbose":
            case "debug":
                _config.Verbose = bool.TryParse(value, out var verbose) && verbose;
                break;
                
            case "cache-expiry":
            case "cacheexpiry":
                if (int.TryParse(value, out var cacheExpiry))
                {
                    _config.CacheExpiryHours = cacheExpiry;
                }
                break;
                
            default:
                _logger.LogWarning("Unknown configuration key: {Key}", key);
                break;
        }
        
        Save();
    }
    
    public string? GetValue(string key)
    {
        return key.ToLowerInvariant() switch
        {
            "baseurl" or "base-url" or "url" => _config.BaseUrl,
            "apikey" or "api-key" or "key" => _config.ApiKey,
            "format" or "output" => _config.DefaultFormat.ToString(),
            "colors" or "use-colors" => _config.UseColors.ToString(),
            "poll-interval" or "pollinterval" => _config.PollIntervalSeconds.ToString(),
            "poll-timeout" or "polltimeout" => _config.PollTimeoutSeconds.ToString(),
            "timeout" or "request-timeout" => _config.RequestTimeoutSeconds.ToString(),
            "verbose" or "debug" => _config.Verbose.ToString(),
            "cache-expiry" or "cacheexpiry" => _config.CacheExpiryHours.ToString(),
            "active-profile" or "profile" => _config.ActiveProfile,
            _ => null
        };
    }
    
    public void SetProfile(ServerProfile profile)
    {
        _config.Profiles[profile.Name] = profile;
        Save();
    }
    
    public ServerProfile? GetProfile(string name)
    {
        return _config.Profiles.TryGetValue(name, out var profile) ? profile : null;
    }
    
    public bool RemoveProfile(string name)
    {
        if (_config.Profiles.Remove(name))
        {
            if (_config.ActiveProfile == name)
            {
                _config.ActiveProfile = null;
            }
            Save();
            return true;
        }
        return false;
    }
    
    public bool SetActiveProfile(string name)
    {
        if (_config.Profiles.ContainsKey(name))
        {
            _config.ActiveProfile = name;
            Save();
            return true;
        }
        return false;
    }
}
