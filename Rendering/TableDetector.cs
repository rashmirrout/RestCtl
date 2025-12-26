using Newtonsoft.Json.Linq;

namespace RestCtl.Rendering;

/// <summary>
/// Detects whether JSON data should be rendered as a table
/// </summary>
public static class TableDetector
{
    /// <summary>
    /// Common property names that typically contain the primary data array
    /// </summary>
    private static readonly string[] PrimaryArrayPropertyNames = 
    {
        "hosts", "results", "items", "data", "tasks", "tests", "modules", 
        "endpoints", "targets", "entries", "records", "values", "list"
    };
    
    /// <summary>
    /// Determines if JSON data can be rendered as a table
    /// </summary>
    /// <param name="json">JSON data</param>
    /// <returns>True if suitable for table rendering</returns>
    public static bool CanRenderAsTable(JToken? json)
    {
        if (json == null)
        {
            return false;
        }
        
        // Array of objects is ideal for table rendering
        if (json is JArray array && array.Count > 0)
        {
            return array.All(item => item is JObject);
        }
        
        // Single object can be rendered as a key-value table
        if (json is JObject)
        {
            return true;
        }
        
        return false;
    }
    
    /// <summary>
    /// Extracts the primary array from a wrapped response object
    /// Example: {"status":"ok","count":15,"hosts":[...]} -> extracts "hosts" array
    /// </summary>
    /// <param name="obj">JSON object to check</param>
    /// <param name="primaryArray">Output: The extracted array</param>
    /// <param name="arrayPropertyName">Output: The name of the array property</param>
    /// <returns>True if a primary array was found and extracted</returns>
    public static bool TryExtractPrimaryArray(JObject obj, out JArray? primaryArray, out string? arrayPropertyName)
    {
        primaryArray = null;
        arrayPropertyName = null;
        
        // Look for common array property names first
        foreach (var name in PrimaryArrayPropertyNames)
        {
            var prop = obj.Property(name, StringComparison.OrdinalIgnoreCase);
            if (prop?.Value is JArray arr && arr.Count > 0 && arr.All(item => item is JObject))
            {
                primaryArray = arr;
                arrayPropertyName = prop.Name;
                return true;
            }
        }
        
        // If not found, look for any array property that contains objects
        foreach (var prop in obj.Properties())
        {
            if (prop.Value is JArray arr && arr.Count > 0 && arr.All(item => item is JObject))
            {
                // Skip arrays that are likely metadata (small arrays of simple values)
                if (arr.Count > 3 || !arr.All(item => item is JValue))
                {
                    primaryArray = arr;
                    arrayPropertyName = prop.Name;
                    return true;
                }
            }
        }
        
        return false;
    }
    
    /// <summary>
    /// Gets metadata properties (non-array properties) from a response object
    /// </summary>
    /// <param name="obj">JSON object</param>
    /// <param name="excludeProperty">Property name to exclude (the primary array)</param>
    /// <returns>Dictionary of metadata</returns>
    public static Dictionary<string, string> GetMetadataProperties(JObject obj, string? excludeProperty = null)
    {
        var result = new Dictionary<string, string>();
        
        foreach (var prop in obj.Properties())
        {
            if (excludeProperty != null && prop.Name.Equals(excludeProperty, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            
            if (prop.Value is JArray)
            {
                continue; // Skip arrays for metadata
            }
            
            if (prop.Value is JObject)
            {
                continue; // Skip nested objects for simple metadata
            }
            
            result[prop.Name] = prop.Value?.ToString() ?? "";
        }
        
        return result;
    }
    
    /// <summary>
    /// Determines the type of table to render
    /// </summary>
    /// <param name="json">JSON data</param>
    /// <returns>Table type</returns>
    public static TableType GetTableType(JToken? json)
    {
        if (json == null)
        {
            return TableType.None;
        }
        
        if (json is JArray array && array.Count > 0 && array.All(item => item is JObject))
        {
            return TableType.ArrayOfObjects;
        }
        
        if (json is JObject)
        {
            return TableType.SingleObject;
        }
        
        if (json is JArray)
        {
            return TableType.SimpleArray;
        }
        
        return TableType.None;
    }
    
    /// <summary>
    /// Extracts column names from an array of objects
    /// </summary>
    /// <param name="array">JSON array</param>
    /// <returns>List of column names</returns>
    public static List<string> ExtractColumns(JArray array)
    {
        var columns = new HashSet<string>();
        
        foreach (var item in array.OfType<JObject>())
        {
            foreach (var prop in item.Properties())
            {
                columns.Add(prop.Name);
            }
        }
        
        // Sort columns, putting common ones first
        var priorityColumns = new[] { "name", "id", "status", "result", "message", "description" };
        var sortedColumns = columns
            .OrderBy(c => 
            {
                var index = Array.FindIndex(priorityColumns, p => 
                    c.Equals(p, StringComparison.OrdinalIgnoreCase));
                return index >= 0 ? index : priorityColumns.Length + columns.ToList().IndexOf(c);
            })
            .ToList();
        
        return sortedColumns;
    }
    
    /// <summary>
    /// Flattens nested objects for table rendering
    /// </summary>
    /// <param name="obj">JSON object</param>
    /// <param name="summary">When true, always collapse arrays to "[N items]"</param>
    /// <param name="prefix">Property prefix for recursion</param>
    /// <returns>Flattened dictionary</returns>
    public static Dictionary<string, string> FlattenObject(JObject obj, bool summary = false, string prefix = "")
    {
        var result = new Dictionary<string, string>();
        
        foreach (var prop in obj.Properties())
        {
            var key = string.IsNullOrEmpty(prefix) ? prop.Name : $"{prefix}.{prop.Name}";
            
            if (prop.Value is JObject nestedObj)
            {
                // Recursively flatten nested objects (limit depth)
                if (prefix.Split('.').Length < 2)
                {
                    foreach (var nested in FlattenObject(nestedObj, summary, key))
                    {
                        result[nested.Key] = nested.Value;
                    }
                }
                else
                {
                    result[key] = prop.Value.ToString();
                }
            }
            else if (prop.Value is JArray arr)
            {
                // In summary mode, always collapse arrays to "[N items]"
                if (summary)
                {
                    result[key] = $"[{arr.Count} items]";
                }
                // In normal mode, expand small arrays of simple values
                else if (arr.Count <= 3 && arr.All(i => i is JValue))
                {
                    result[key] = string.Join(", ", arr.Select(i => i.ToString()));
                }
                else
                {
                    result[key] = $"[{arr.Count} items]";
                }
            }
            else
            {
                result[key] = prop.Value?.ToString() ?? "";
            }
        }
        
        return result;
    }
}

/// <summary>
/// Types of tables that can be rendered
/// </summary>
public enum TableType
{
    None,
    ArrayOfObjects,
    SingleObject,
    SimpleArray
}
