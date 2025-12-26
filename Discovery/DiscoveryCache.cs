using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using RestCtl.Core;
using RestCtl.Discovery.Models;
using Newtonsoft.Json;

namespace RestCtl.Discovery;

/// <summary>
/// Cache for discovered API endpoints with optional file persistence
/// </summary>
public class DiscoveryCache
{
    private readonly ConcurrentDictionary<string, CacheEntry> _cache = new();
    private readonly ILogger<DiscoveryCache> _logger;
    private readonly string _cacheDirectory;
    private readonly TimeSpan _defaultExpiry = TimeSpan.FromHours(1);
    
    public DiscoveryCache(ILogger<DiscoveryCache> logger)
    {
        _logger = logger;
        _cacheDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            Constants.ConfigDirectoryName);
    }
    
    /// <summary>
    /// Gets cached endpoints for a base URL
    /// </summary>
    public List<ApiEndpoint>? Get(string baseUrl)
    {
        // Try memory cache first
        if (_cache.TryGetValue(baseUrl, out var entry))
        {
            if (!entry.IsExpired)
            {
                return entry.Endpoints;
            }
            _cache.TryRemove(baseUrl, out _);
        }
        
        // Try file cache
        var fileEntry = LoadFromFile(baseUrl);
        if (fileEntry != null && !fileEntry.IsExpired)
        {
            _cache[baseUrl] = fileEntry;
            return fileEntry.Endpoints;
        }
        
        return null;
    }
    
    /// <summary>
    /// Sets cached endpoints for a base URL
    /// </summary>
    public void Set(string baseUrl, List<ApiEndpoint> endpoints, TimeSpan? expiry = null)
    {
        var entry = new CacheEntry
        {
            BaseUrl = baseUrl,
            Endpoints = endpoints,
            Timestamp = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.Add(expiry ?? _defaultExpiry)
        };
        
        _cache[baseUrl] = entry;
        SaveToFile(entry);
    }
    
    /// <summary>
    /// Removes cached entry for a base URL
    /// </summary>
    public void Remove(string baseUrl)
    {
        _cache.TryRemove(baseUrl, out _);
        DeleteFile(baseUrl);
    }
    
    /// <summary>
    /// Clears all cached entries
    /// </summary>
    public void Clear()
    {
        _cache.Clear();
        try
        {
            if (Directory.Exists(_cacheDirectory))
            {
                var cacheFiles = Directory.GetFiles(_cacheDirectory, "cache_*.json");
                foreach (var file in cacheFiles)
                {
                    File.Delete(file);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to clear cache files");
        }
    }
    
    /// <summary>
    /// Gets the timestamp of cached entry
    /// </summary>
    public DateTime? GetTimestamp(string baseUrl)
    {
        if (_cache.TryGetValue(baseUrl, out var entry))
        {
            return entry.Timestamp;
        }
        
        var fileEntry = LoadFromFile(baseUrl);
        return fileEntry?.Timestamp;
    }
    
    private string GetCacheFilePath(string baseUrl)
    {
        var safeFileName = Convert.ToBase64String(
            System.Text.Encoding.UTF8.GetBytes(baseUrl))
            .Replace("/", "_")
            .Replace("+", "-");
        return Path.Combine(_cacheDirectory, $"cache_{safeFileName}.json");
    }
    
    private void SaveToFile(CacheEntry entry)
    {
        try
        {
            Directory.CreateDirectory(_cacheDirectory);
            var filePath = GetCacheFilePath(entry.BaseUrl);
            var json = JsonConvert.SerializeObject(entry, Formatting.Indented);
            File.WriteAllText(filePath, json);
            _logger.LogDebug("Saved discovery cache to {FilePath}", filePath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to save discovery cache to file");
        }
    }
    
    private CacheEntry? LoadFromFile(string baseUrl)
    {
        try
        {
            var filePath = GetCacheFilePath(baseUrl);
            if (!File.Exists(filePath))
            {
                return null;
            }
            
            var json = File.ReadAllText(filePath);
            return JsonConvert.DeserializeObject<CacheEntry>(json);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to load discovery cache from file");
            return null;
        }
    }
    
    private void DeleteFile(string baseUrl)
    {
        try
        {
            var filePath = GetCacheFilePath(baseUrl);
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to delete cache file");
        }
    }
    
    private class CacheEntry
    {
        public string BaseUrl { get; set; } = "";
        public List<ApiEndpoint> Endpoints { get; set; } = new();
        public DateTime Timestamp { get; set; }
        public DateTime ExpiresAt { get; set; }
        
        [JsonIgnore]
        public bool IsExpired => DateTime.UtcNow > ExpiresAt;
    }
}
