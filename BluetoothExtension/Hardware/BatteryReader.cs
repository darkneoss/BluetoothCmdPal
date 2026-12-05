using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.Devices.Bluetooth;
using Windows.Devices.Bluetooth.GenericAttributeProfile;
using Windows.Devices.Enumeration;
using Windows.Storage.Streams;

namespace BluetoothExtension;

internal sealed partial class BatteryReader : IBatteryReader
{
    private const string BatteryProperty = "{104EA319-6EE2-4701-BD47-8DDBF425BBE5} 2";
    private const string InstanceProperty = "System.Devices.DeviceInstanceId";
    private static readonly PropertyKey BatteryKey = new()
    {
        Format = new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"),
        Id = 2,
    };

    public async Task<int?> ReadAsync(Device device, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        int? minimum = null;
        foreach (var container in device.Endpoints.Select(e => e.ContainerId.GetValueOrDefault())
            .Where(id => id != Guid.Empty).Distinct())
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                var nodes = await DeviceInformation.FindAllAsync(
                    $"System.Devices.ContainerId:=\"{container:B}\"",
                    new[] { "System.Devices.ContainerId", InstanceProperty, BatteryProperty },
                    DeviceInformationKind.Device).AsTask(ct).ConfigureAwait(false);
                foreach (var node in nodes)
                {
                    ct.ThrowIfCancellationRequested();
                    int? value = node.Properties.TryGetValue(BatteryProperty, out var property) && property is byte percent
                        ? percent : ReadNativeBattery(node);
                    minimum = Include(minimum, value);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A missing property or inaccessible container must not prevent fallback.
            }
        }
        ct.ThrowIfCancellationRequested();
        if (minimum.HasValue) return minimum;

        foreach (var endpoint in device.Endpoints.Where(e => e.Transport == Transport.LowEnergy && e.IsConnected))
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                minimum = Include(minimum, await ReadGattAsync(endpoint.Id, ct).ConfigureAwait(false));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Unsupported GATT, access denied, and disappearing devices mean unknown.
            }
        }
        ct.ThrowIfCancellationRequested();
        return minimum;
    }

    private static int? Include(int? minimum, int? value) => value is >= 0 and <= 100
        ? minimum.HasValue ? Math.Min(minimum.Value, value.Value) : value : minimum;

    private static async Task<int?> ReadGattAsync(string endpointId, CancellationToken ct)
    {
        using var device = await BluetoothLEDevice.FromIdAsync(endpointId).AsTask(ct).ConfigureAwait(false);
        if (device is null) return null;
        var result = await device.GetGattServicesForUuidAsync(GattServiceUuids.Battery, BluetoothCacheMode.Cached)
            .AsTask(ct).ConfigureAwait(false);
        try
        {
            if (result.Status != GattCommunicationStatus.Success) return null;
            int? minimum = null;
            foreach (var service in result.Services)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var characteristics = await service.GetCharacteristicsForUuidAsync(
                        GattCharacteristicUuids.BatteryLevel, BluetoothCacheMode.Cached).AsTask(ct).ConfigureAwait(false);
                    if (characteristics.Status != GattCommunicationStatus.Success) continue;
                    foreach (var characteristic in characteristics.Characteristics)
                    {
                        ct.ThrowIfCancellationRequested();
                        var read = await characteristic.ReadValueAsync(BluetoothCacheMode.Cached)
                            .AsTask(ct).ConfigureAwait(false);
                        if (read.Status != GattCommunicationStatus.Success || read.Value.Length == 0) continue;
                        using var reader = DataReader.FromBuffer(read.Value);
                        minimum = Include(minimum, reader.ReadByte());
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    // Another battery service may still supply a valid value.
                }
            }
            ct.ThrowIfCancellationRequested();
            return minimum;
        }
        finally
        {
            foreach (var service in result.Services) service.Dispose();
        }
    }

    private static unsafe int? ReadNativeBattery(DeviceInformation node)
    {
        var instanceId = node.Properties.TryGetValue(InstanceProperty, out var property)
            && property is string id && !string.IsNullOrWhiteSpace(id) ? id : node.Id;
        if (string.IsNullOrWhiteSpace(instanceId)) return null;
        // PHANTOM also locates devnodes retained for paired devices.
        if (LocateDevNode(out var instance, instanceId, 1) != 0) return null;
        byte percent = 0;
        uint size = 1;
        var status = GetDevNodeProperty(instance, in BatteryKey, out var type, &percent, ref size, 0);
        // DEVPROP_TYPE_BYTE = 0x3; reject unexpected types/sizes and sentinel 255.
        return status == 0 && type == 3 && size == 1 && percent <= 100 ? percent : null;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey
    {
        internal Guid Format;
        internal uint Id;
    }

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Locate_DevNodeW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint LocateDevNode(out uint instance, string instanceId, uint flags);

    [LibraryImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_PropertyW")]
    private static unsafe partial uint GetDevNodeProperty(uint instance, in PropertyKey key, out uint type,
        byte* buffer, ref uint size, uint flags);
}
