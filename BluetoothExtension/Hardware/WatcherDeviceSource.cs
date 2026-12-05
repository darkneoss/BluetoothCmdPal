using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Windows.Devices.Bluetooth;
using Windows.Devices.Enumeration;

namespace BluetoothExtension;

internal sealed class WatcherDeviceSource : IDeviceSource
{
    private readonly object _gate = new();
    private Session? _session;
    private static readonly string[] Properties = new[]
    {
        "System.Devices.Aep.IsConnected", "System.Devices.Aep.ContainerId",
        "System.Devices.Aep.Bluetooth.Cod.Major", "System.Devices.Aep.Bluetooth.Cod.Minor",
        "System.Devices.Aep.Bluetooth.Le.Appearance", "System.ItemNameDisplay",
        "System.Devices.Aep.ProtocolId", "System.Devices.Aep.DeviceAddress",
    };
    private static readonly Guid ClassicProtocol = new("e0cbf06c-cd8b-4647-bb8a-263b43f0f974");
    private static readonly Guid LeProtocol = new("bb7bb05e-5972-42b5-94fc-76eaa7084d49");

    public void Start(int generation, IDeviceSink sink)
    {
        Stop();
        var selector = $"({BluetoothDevice.GetDeviceSelectorFromPairingState(true)}) OR ({BluetoothLEDevice.GetDeviceSelectorFromPairingState(true)})";
        var watcher = DeviceInformation.CreateWatcher(selector, Properties, DeviceInformationKind.AssociationEndpoint);
        var session = new Session(this, watcher, generation, sink);
        lock (_gate)
        {
            _session = session;
            session.Attach();
            try { watcher.Start(); }
            catch { session.Detach(); _session = null; throw; }
        }
    }
    public void Stop()
    {
        Session? session;
        lock (_gate)
        {
            session = _session;
            if (session is null) return;
            _session = null;
            session.Detach();
        }
        // Stop is asynchronous; never wait for Stopped on the caller's UI thread.
        try
        {
            if (session.Watcher.Status is DeviceWatcherStatus.Started or DeviceWatcherStatus.EnumerationCompleted)
                session.Watcher.Stop();
        }
        catch (Exception) { }
    }
    private sealed class Session(WatcherDeviceSource owner, DeviceWatcher watcher, int generation, IDeviceSink sink)
    {
        internal DeviceWatcher Watcher { get; } = watcher;
        private readonly Dictionary<string, DeviceInformation> _devices = new(StringComparer.Ordinal);
        internal void Attach()
        {
            Watcher.Added += Added; Watcher.Updated += Updated; Watcher.Removed += Removed;
            Watcher.EnumerationCompleted += Enumerated; Watcher.Stopped += Stopped;
        }
        internal void Detach()
        {
            Watcher.Added -= Added; Watcher.Updated -= Updated; Watcher.Removed -= Removed;
            Watcher.EnumerationCompleted -= Enumerated; Watcher.Stopped -= Stopped;
        }
        private void Added(DeviceWatcher sender, DeviceInformation info) => Apply(info, null);
        private void Updated(DeviceWatcher sender, DeviceInformationUpdate update) => Apply(null, update);
        private void Apply(DeviceInformation? added, DeviceInformationUpdate? update)
        {
            try
            {
                EndpointState? endpoint;
                lock (owner._gate)
                {
                    if (!ReferenceEquals(owner._session, this)) return;
                    DeviceInformation info;
                    if (added is not null) { info = added; _devices[info.Id] = info; }
                    else
                    {
                        if (!_devices.TryGetValue(update!.Id, out var existing)) return;
                        info = existing; info.Update(update);
                    }
                    endpoint = ToEndpoint(info);
                }
                if (endpoint is not null) sink.Upsert(generation, endpoint);
            }
            catch (Exception) { /* Malformed hardware properties must not escape WinRT event delivery. */ }
        }
        private void Removed(DeviceWatcher sender, DeviceInformationUpdate update)
        {
            lock (owner._gate)
            {
                if (!ReferenceEquals(owner._session, this)) return;
                _devices.Remove(update.Id);
            }
            sink.Remove(generation, update.Id);
        }
        private void Enumerated(DeviceWatcher sender, object args)
        {
            lock (owner._gate) { if (!ReferenceEquals(owner._session, this)) return; }
            sink.EnumerationCompleted(generation);
        }
        private void Stopped(DeviceWatcher sender, object args)
        {
            lock (owner._gate)
            {
                if (!ReferenceEquals(owner._session, this)) return;
                owner._session = null; Detach();
            }
            sink.Stopped(generation, unexpected: true);
        }
    }
    private static EndpointState? ToEndpoint(DeviceInformation info)
    {
        object? Get(string name) => info.Properties.TryGetValue(name, out var value) ? value : null;
        var protocolValue = Get("System.Devices.Aep.ProtocolId");
        if (!Guid.TryParse(Convert.ToString(protocolValue, CultureInfo.InvariantCulture), out var protocol)) return null;
        if (protocol != ClassicProtocol && protocol != LeProtocol) return null;
        var containerValue = Get("System.Devices.Aep.ContainerId");
        Guid? container = Guid.TryParse(Convert.ToString(containerValue, CultureInfo.InvariantCulture), out var id) ? id : null;
        ushort? Number(string name) => Get(name) is { } value ? Convert.ToUInt16(value, CultureInfo.InvariantCulture) : null;
        var address = NormalizeAddress(Get("System.Devices.Aep.DeviceAddress") as string);
        return new EndpointState(info.Id, protocol == ClassicProtocol ? Transport.Classic : Transport.LowEnergy,
            Get("System.ItemNameDisplay") as string is { Length: > 0 } name ? name : info.Name, container,
            Get("System.Devices.Aep.IsConnected") is true, Number("System.Devices.Aep.Bluetooth.Cod.Major"),
            Number("System.Devices.Aep.Bluetooth.Cod.Minor"), Number("System.Devices.Aep.Bluetooth.Le.Appearance"), address);
    }
    private static string? NormalizeAddress(string? address)
    {
        if (address is null) return null;
        var digits = new string(address.Where(c => c != ':' && c != '-' && !char.IsWhiteSpace(c)).ToArray());
        return digits.Length == 12 && digits.All(Uri.IsHexDigit) ? digits.ToUpperInvariant() : null;
    }
}
