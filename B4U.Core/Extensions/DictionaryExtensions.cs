using System.Collections.Generic;

namespace B4U.Extensions;

public static class DictionaryExtensions
{
    /// <summary>
    /// Get or add a value to a dictionary.
    /// </summary>
    public static TValue GetOrAdd<TKey, TValue>(this IDictionary<TKey, TValue> dict, TKey key) 
        where TValue : new()
    {
        if (!dict.TryGetValue(key, out var val))
        {
            val = new TValue();
            dict.Add(key, val);
        }

        return val;
    }
}