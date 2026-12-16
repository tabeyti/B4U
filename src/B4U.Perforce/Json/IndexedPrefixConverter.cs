using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Reflection;
using System.Text.RegularExpressions;

namespace B4U.Perforce.Json;

/// Marks a list property whose items are spread across xxxN keys
[AttributeUsage(AttributeTargets.Property)]
public class IndexedPrefixAttribute : Attribute
{
    public string Prefix { get; }
    public IndexedPrefixAttribute(string prefix) => Prefix = prefix;
}

/// Marks a list/array property that must be synthesised from many xxxN buckets
[AttributeUsage(AttributeTargets.Property)]
public sealed class IndexedCompositeAttribute : Attribute { }

/// Marks a list property whose items are spread across xxxN,M keys.
[AttributeUsage(AttributeTargets.Property)]
public sealed class IndexedNestedCompositeAttribute : Attribute { }

/// Factory that creates a converter for any T with at least one [IndexedPrefix] prop
public class IndexedListConverterFactory : JsonConverterFactory
{
    private static readonly Regex Indexed = 
        new(@"^([A-Za-z_][A-Za-z0-9_]*?)(\d+)$", RegexOptions.Compiled);
    private static readonly Regex NestedIndexed =
        new(@"^([A-Za-z_][A-Za-z0-9_]*?)(\d+),(\d+)$", RegexOptions.Compiled);


    public override bool CanConvert(Type t)
    {
        var props = t.GetProperties();
        return props.Any(p => p.IsDefined(typeof(IndexedPrefixAttribute)))
            || props.Any(p => p.IsDefined(typeof(IndexedCompositeAttribute)))
            || props.Any(p => p.IsDefined(typeof(IndexedNestedCompositeAttribute)));
    }

    public override JsonConverter CreateConverter(Type t, JsonSerializerOptions o)
        => (JsonConverter)Activator.CreateInstance(typeof(IndexedListConverter<>).MakeGenericType(t))!;

    //public override bool CanConvert(Type typeToConvert) =>
    //    typeToConvert.GetProperties().Any(p => p.IsDefined(typeof(IndexedPrefixAttribute)));

    //public override JsonConverter CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    //{
    //    // build a closed generic: IndexedListConverter<T>
    //    var convType = typeof(IndexedListConverter<>).MakeGenericType(typeToConvert);
    //    return (JsonConverter)Activator.CreateInstance(convType)!;
    //}

    private sealed class IndexedListConverter<T> : JsonConverter<T> where T : new()
    {
        //private readonly Dictionary<string,(PropertyInfo Prop, string Prefix)> _propMap;
        //private readonly Dictionary<string,PropertyInfo> _scalarProps;

        // simple lists
        private readonly Dictionary<string, PropertyInfo> _prefixProps = new();
        // composites
        private readonly PropertyInfo? _compositeProp;
        private readonly Dictionary<string, (PropertyInfo Prop, int Slot)> _srcMap = new(StringComparer.OrdinalIgnoreCase);
        private readonly PropertyInfo? _nestedCompositeProp;
        private readonly Dictionary<string, (PropertyInfo Prop, int Slot)> _nestedSrcMap = new(StringComparer.OrdinalIgnoreCase);
        private readonly PropertyInfo? _nestedRevisionIndexProp;
        private readonly PropertyInfo? _nestedIntegrationIndexProp;

        // scalars
        private readonly Dictionary<string, PropertyInfo> _scalar = new(StringComparer.OrdinalIgnoreCase);

        public IndexedListConverter()
        {
            // find simple [IndexedPrefix] props + scalars
            foreach (var p in typeof(T).GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                var ip = p.GetCustomAttribute<IndexedPrefixAttribute>();
                if (ip != null) { _prefixProps[ip.Prefix] = p; continue; }
                if (!p.IsDefined(typeof(IndexedCompositeAttribute)) && !p.IsDefined(typeof(IndexedNestedCompositeAttribute)))
                    _scalar[p.Name] = p;
            }

            // detect FIRST [IndexedComposite] prop (optional)
            foreach (var p in typeof(T).GetProperties().Where(x => x.IsDefined(typeof(IndexedCompositeAttribute))))
            {
                _compositeProp = p;
                var elemT = GetElementType(p.PropertyType) ?? throw new InvalidOperationException("Composite must be list/array");
                var marked = elemT.GetProperties()
                                  .Select((pr, i) => (pr, attr: pr.GetCustomAttribute<IndexedPrefixAttribute>(), idx: i))
                                  .Where(x => x.attr != null)
                                  .ToArray();
                if (marked.Length == 0)
                    throw new InvalidOperationException("Composite element type has no [IndexedSource] members");

                foreach (var (pr, attr, idx) in marked) _srcMap[attr!.Prefix] = (pr, idx);
                break; // only one composite supported
            }

            foreach (var p in typeof(T).GetProperties().Where(x => x.IsDefined(typeof(IndexedNestedCompositeAttribute))))
            {
                _nestedCompositeProp = p;
                var elemT = GetElementType(p.PropertyType) ?? throw new InvalidOperationException("Nested composite must be list/array");
                _nestedRevisionIndexProp = elemT.GetProperty("RevisionIndex");
                _nestedIntegrationIndexProp = elemT.GetProperty("IntegrationIndex");
                var marked = elemT.GetProperties()
                                  .Select((pr, i) => (pr, attr: pr.GetCustomAttribute<IndexedPrefixAttribute>(), idx: i))
                                  .Where(x => x.attr != null)
                                  .ToArray();
                if (marked.Length == 0)
                    throw new InvalidOperationException("Nested composite element type has no [IndexedPrefix] members");

                for (int i = 0; i < marked.Length; i++)
                {
                    _nestedSrcMap[marked[i].attr!.Prefix] = (marked[i].pr, i);
                }
                break;
            }
        }

        //public IndexedListConverter()
        //{
        //    // cache reflection data once per T
        //    _propMap     = new();
        //    _scalarProps = new(StringComparer.OrdinalIgnoreCase);

        //    foreach (var prop in typeof(T).GetProperties(BindingFlags.Public|BindingFlags.Instance))
        //    {
        //        var attr = prop.GetCustomAttribute<IndexedPrefixAttribute>();
        //        if (attr != null)
        //        {
        //            _propMap[attr.Prefix] = (prop, attr.Prefix);
        //        }
        //        else
        //        {
        //            _scalarProps[prop.Name] = prop;
        //        }
        //    }
        //}

        //public override T Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        //{
        //    if (reader.TokenType != JsonTokenType.StartObject)
        //        throw new JsonException();

        //    var obj = new T();

        //    // temp storage for the lists
        //    var buckets = _propMap.Values.ToDictionary(k => k.Prefix, _ => new SortedDictionary<int,string>());

        //    while (reader.Read() && reader.TokenType != JsonTokenType.EndObject)
        //    {
        //        string name = reader.GetString()!;
        //        reader.Read();

        //        if (_scalarProps.TryGetValue(name, out var scalar))
        //        {
        //            var value = JsonSerializer.Deserialize(ref reader, scalar.PropertyType, options);
        //            scalar.SetValue(obj, value);
        //            continue;
        //        }

        //        var m = Indexed.Match(name);
        //        if (m.Success && buckets.TryGetValue(m.Groups[1].Value, out var bucket))
        //        {
        //            int index = int.Parse(m.Groups[2].Value);
        //            bucket[index] = reader.GetString()!;
        //        }
        //        else
        //        {
        //            reader.Skip();
        //        }
        //    }

        //    // copy buckets into final typed list properties
        //    foreach (var (prefix, bucket) in buckets)
        //    {
        //        var propInfo   = _propMap[prefix].Prop;
        //        var targetType = propInfo.PropertyType;

        //        // Figure out the element type T of IReadOnlyList<T>, List<T>, T[]
        //        var elemType = targetType.IsArray
        //            ? targetType.GetElementType()!
        //            : targetType.GetGenericArguments().First();

        //        // Create List<T> at runtime
        //        var listType = typeof(List<>).MakeGenericType(elemType);
        //        var list     = (IList)Activator.CreateInstance(listType)!;

        //        foreach (var raw in bucket.Values)      // raw is string right now
        //            list.Add(ConvertScalar(raw, elemType));  // convert per item

        //        // Convert to final list type
        //        object finalValue = targetType.IsArray ? list
        //            : typeof(Enumerable)
        //                .GetMethod(nameof(Enumerable.ToArray))!
        //                .MakeGenericMethod(elemType)
        //                .Invoke(null, new object[] { list })!;

        //        propInfo.SetValue(obj, finalValue);
        //    }

        //    return obj;
        //}

        public override T Read(ref Utf8JsonReader r, Type _, JsonSerializerOptions o)
        {
            if (r.TokenType != JsonTokenType.StartObject) throw new JsonException();
            var obj = new T();

            // temp buckets
            var simpleBuckets = _prefixProps.Keys.ToDictionary(k => k, _ => new SortedDictionary<int, string>());
            Dictionary<int, object[]>? compBuckets = _compositeProp != null ? new() : null;
            Dictionary<(int RevisionIndex, int IntegrationIndex), object[]>? nestedCompBuckets = _nestedCompositeProp != null ? new() : null;

            // read all props
            while (r.Read() && r.TokenType != JsonTokenType.EndObject)
            {
                string name = r.GetString()!;
                r.Read(); // -> value

                if (_scalar.TryGetValue(name, out var s))
                {
                    s.SetValue(obj, JsonSerializer.Deserialize(ref r, s.PropertyType, o));
                    continue;
                }

                var nestedMatch = NestedIndexed.Match(name);
                if (nestedMatch.Success && nestedCompBuckets != null)
                {
                    string nestedPrefix = nestedMatch.Groups[1].Value;
                    int revisionIndex = int.Parse(nestedMatch.Groups[2].Value, CultureInfo.InvariantCulture);
                    int integrationIndex = int.Parse(nestedMatch.Groups[3].Value, CultureInfo.InvariantCulture);
                    if (_nestedSrcMap.TryGetValue(nestedPrefix, out var nestedTarget))
                    {
                        var key = (revisionIndex, integrationIndex);
                        if (!nestedCompBuckets.TryGetValue(key, out var arr))
                            nestedCompBuckets[key] = arr = new object[_nestedSrcMap.Count];
                        arr[nestedTarget.Slot] = ConvertScalar(r.GetString()!, nestedTarget.Prop.PropertyType);
                        continue;
                    }
                }

                var m = Indexed.Match(name);
                if (!m.Success) { r.Skip(); continue; }

                string prefix = m.Groups[1].Value;
                int idx = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);

                if (simpleBuckets.TryGetValue(prefix, out var buck))
                {
                    buck[idx] = r.GetString()!;
                    continue;
                }

                if (compBuckets != null && _srcMap.TryGetValue(prefix, out var tgt))
                {
                    if (!compBuckets.TryGetValue(idx, out var arr))
                        compBuckets[idx] = arr = new object[_srcMap.Count];
                    arr[tgt.Slot] = ConvertScalar(r.GetString()!, tgt.Prop.PropertyType);
                    continue;
                }

                r.Skip();
            }

            // materialise simple lists
            foreach (var (pref, prop) in _prefixProps)
            {
                var elemT = GetElementType(prop.PropertyType)!;
                var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elemT))!;
                if (simpleBuckets.TryGetValue(pref, out var bucket))
                    foreach (var raw in bucket.Values) list.Add(ConvertScalar(raw, elemT));
                prop.SetValue(obj, Finalise(prop.PropertyType, list, elemT));
            }

            // materialise composite
            if (compBuckets != null)
            {
                var elemT = GetElementType(_compositeProp!.PropertyType)!;
                var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elemT))!;
                foreach (var kv in compBuckets.OrderBy(k => k.Key))
                {
                    var item = Activator.CreateInstance(elemT)!;
                    foreach (var (_, (p, slot)) in _srcMap)
                        if (kv.Value[slot] != null) p.SetValue(item, kv.Value[slot]);
                    list.Add(item);
                }
                _compositeProp.SetValue(obj, Finalise(_compositeProp.PropertyType, list, elemT));
            }

            if (nestedCompBuckets != null)
            {
                var elemT = GetElementType(_nestedCompositeProp!.PropertyType)!;
                var list = (IList)Activator.CreateInstance(typeof(List<>).MakeGenericType(elemT))!;
                foreach (var kv in nestedCompBuckets.OrderBy(k => k.Key.RevisionIndex).ThenBy(k => k.Key.IntegrationIndex))
                {
                    var item = Activator.CreateInstance(elemT)!;
                    _nestedRevisionIndexProp?.SetValue(item, kv.Key.RevisionIndex);
                    _nestedIntegrationIndexProp?.SetValue(item, kv.Key.IntegrationIndex);
                    foreach (var (_, (p, slot)) in _nestedSrcMap)
                        if (kv.Value[slot] != null) p.SetValue(item, kv.Value[slot]);
                    list.Add(item);
                }
                _nestedCompositeProp.SetValue(obj, Finalise(_nestedCompositeProp.PropertyType, list, elemT));
            }

            return obj;
        }

        public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
            throw new NotSupportedException("Write not implemented");
    }

    // helpers
    private static Type? GetElementType(Type t) =>
        t.IsArray ? t.GetElementType() :
        t.IsGenericType ? t.GetGenericArguments()[0] : null;

    private static object Finalise(Type target, IList list, Type elemT) =>
        target.IsArray
          ? typeof(Enumerable).GetMethod(nameof(Enumerable.ToArray))!.MakeGenericMethod(elemT).Invoke(null, new[] { list })!
          : list;

    private static object ConvertScalar(string raw, Type elemType)
    {
        //  common primitives -> fast path
        if (elemType == typeof(string)) return raw;
        if (elemType == typeof(int))    return int.Parse(raw, CultureInfo.InvariantCulture);
        if (elemType == typeof(long))   return long.Parse(raw, CultureInfo.InvariantCulture);
        if (elemType == typeof(double)) return double.Parse(raw, CultureInfo.InvariantCulture);
        if (elemType == typeof(bool))   return bool.Parse(raw);

        //  Anything else: let STJ handle it (enums, custom structs, etc.).
        return JsonSerializer.Deserialize(raw, elemType)!;
    }
}
