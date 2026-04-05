using System;
using System.Text.Json;

namespace B4U.Core.Extensions;

public static class JsonElementExtensions
{
    /// <summary>
    /// Attempts to deserialize a string into a type. 
    /// </summary>
    /// <typeparam name="T"></typeparam>
    /// <param name="json"></param>
    /// <param name="value"></param>
    /// <returns></returns>
    public static bool TryDeserialize<T>(this JsonElement json, out T? value)
    {
        try
        {
            value = JsonSerializer.Deserialize<T>(json);
            return true;
        }
        catch
        {
            value = default!;
            return false;
        }
    }

    public static bool TryDeserialize<T>(this JsonElement json, JsonSerializerOptions options, out T? value)
    {
        try
        {
            value = JsonSerializer.Deserialize<T>(json, options);
            return true;
        }
        catch
        {
            value = default!;
            return false;
        }
    }
}
