using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using System.Text.Json;

namespace BluetoothExtension;

public sealed class BatteryAlerts
{
    public const int RearmMargin = 5;
    private readonly object _gate = new();
    private readonly Dictionary<string, bool> _armed;
    private readonly Action<IReadOnlyDictionary<string, bool>> _save;
    public BatteryAlerts(IReadOnlyDictionary<string, bool>? armed, Action<IReadOnlyDictionary<string, bool>> save)
    {
        _armed = armed is null ? new(StringComparer.Ordinal) : new(armed, StringComparer.Ordinal);
        _save = save;
    }
    public IReadOnlyList<Device> Evaluate(IEnumerable<Device> devices, int threshold)
    {
        lock (_gate)
        {
            var notify = new List<Device>();
            var changed = false;
            foreach (var device in devices)
            {
                if (device.Battery is not { } battery) continue;
                var armed = !_armed.TryGetValue(device.Key, out var previous) || previous;
                if (battery.Percent > threshold + RearmMargin && !armed)
                {
                    _armed[device.Key] = true; changed = true;
                }
                else if (device.IsConnected && battery.Percent <= threshold && armed)
                {
                    _armed[device.Key] = false; changed = true; notify.Add(device);
                }
            }
            // Serialize state changes and saves so concurrent callers cannot persist an older snapshot last.
            if (changed) _save(new ReadOnlyDictionary<string, bool>(new Dictionary<string, bool>(_armed, StringComparer.Ordinal)));
            return notify.ToArray();
        }
    }
    public static string ToJson(IReadOnlyDictionary<string, bool> armed)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream))
        {
            writer.WriteStartObject();
            foreach (var pair in armed) writer.WriteBoolean(pair.Key, pair.Value);
            writer.WriteEndObject();
        }
        return Encoding.UTF8.GetString(stream.ToArray());
    }
    public static IReadOnlyDictionary<string, bool> FromJson(string json)
    {
        var result = new Dictionary<string, bool>(StringComparer.Ordinal);
        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.ValueKind != JsonValueKind.Object) return result;
            foreach (var property in document.RootElement.EnumerateObject())
            {
                if (property.Value.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    return new Dictionary<string, bool>(StringComparer.Ordinal);
                result[property.Name] = property.Value.GetBoolean();
            }
        }
        catch (JsonException) { result.Clear(); }
        return result;
    }
}
