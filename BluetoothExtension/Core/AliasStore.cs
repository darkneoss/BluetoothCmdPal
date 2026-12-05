using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace BluetoothExtension;

public sealed class AliasStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, string> _aliases;
    private readonly Action<IReadOnlyDictionary<string, string>> _save;
    public AliasStore(IReadOnlyDictionary<string, string>? saved, Action<IReadOnlyDictionary<string, string>> save)
    {
        _aliases = saved is null ? new(StringComparer.Ordinal) : new(saved, StringComparer.Ordinal);
        _save = save;
    }
    public static string AliasKey(Device d) =>
        d.Endpoints.FirstOrDefault(e => e.Transport == Transport.Classic && !string.IsNullOrEmpty(e.Address))?.Address ??
        d.Endpoints.FirstOrDefault(e => e.Transport == Transport.LowEnergy && !string.IsNullOrEmpty(e.Address))?.Address ?? d.Key;
    public IReadOnlyDictionary<string, string> Snapshot { get { lock (_gate) return Copy(); } }
    private ReadOnlyDictionary<string, string> Copy() => new(new Dictionary<string, string>(_aliases, StringComparer.Ordinal));
    public bool Set(string key, string? alias)
    {
        alias = alias?.Trim();
        if (alias?.Length > 64) alias = alias[..64];
        lock (_gate)
        {
            var next = new Dictionary<string, string>(_aliases, StringComparer.Ordinal);
            if (string.IsNullOrEmpty(alias)) { if (!next.Remove(key)) return false; }
            else
            {
                if (next.TryGetValue(key, out var old) && old == alias) return false;
                next[key] = alias;
            }
            // Persist first: a failed save leaves the visible alias unchanged and can be retried.
            _save(new ReadOnlyDictionary<string, string>(next));
            _aliases.Clear();
            foreach (var pair in next) _aliases.Add(pair.Key, pair.Value);
            return true;
        }
    }
    public static string ToJson(IReadOnlyDictionary<string, string> aliases)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var pair in aliases) writer.WriteString(pair.Key, pair.Value);
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }
    public static IReadOnlyDictionary<string, string> FromJson(string json)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return result;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind != JsonValueKind.String) return new Dictionary<string, string>(StringComparer.Ordinal);
                var value = property.Value.GetString()!.Trim();
                if (value.Length > 0) result[property.Name] = value.Length > 64 ? value[..64] : value;
            }
        }
        catch (JsonException) { result.Clear(); }
        return result;
    }
}
