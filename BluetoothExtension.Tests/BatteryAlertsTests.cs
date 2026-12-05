using System.Collections.Generic;
using BluetoothExtension;
using Xunit;

namespace BluetoothExtension.Tests;

public sealed class BatteryAlertsTests
{
    private static BatteryAlerts Alerts() => new(null, _ => { });
    private static int Evaluate(BatteryAlerts alerts, int percent, bool connected = true, int threshold = 15) =>
        alerts.Evaluate(new[] { TestDevices.Device(percent: percent, connected: connected) }, threshold).Count;
    [Fact] public void NotifiesOnceWhenCrossing()
    {
        var alerts = Alerts();
        Assert.Equal(0, Evaluate(alerts, 20)); Assert.Equal(1, Evaluate(alerts, 14)); Assert.Equal(0, Evaluate(alerts, 13));
    }
    [Fact] public void HoveringDoesNotRenotify()
    {
        var alerts = Alerts();
        Assert.Equal(1, Evaluate(alerts, 14)); Assert.Equal(0, Evaluate(alerts, 16)); Assert.Equal(0, Evaluate(alerts, 14));
    }
    [Fact] public void RearmsAboveMargin()
    {
        var alerts = Alerts();
        Assert.Equal(1, Evaluate(alerts, 14)); Assert.Equal(0, Evaluate(alerts, 21)); Assert.Equal(1, Evaluate(alerts, 14));
    }
    [Fact] public void ReconnectStillLow_NoRenotify()
    {
        var alerts = Alerts();
        Assert.Equal(1, Evaluate(alerts, 14)); Assert.Equal(0, Evaluate(alerts, 14, false)); Assert.Equal(0, Evaluate(alerts, 14));
    }
    [Fact] public void DisconnectedNeverNotifies() => Assert.Equal(0, Evaluate(Alerts(), 14, false));
    [Fact] public void SavesOnlyOnChange()
    {
        var saves = 0; var alerts = new BatteryAlerts(null, _ => saves++);
        Evaluate(alerts, 20); Assert.Equal(0, saves);
        Evaluate(alerts, 14); Evaluate(alerts, 13); Assert.Equal(1, saves);
        Evaluate(alerts, 21); Assert.Equal(2, saves);
    }
    [Fact] public void JsonRoundTrip()
    {
        var restored = BatteryAlerts.FromJson(BatteryAlerts.ToJson(new Dictionary<string, bool> { ["a"] = false, ["b"] = true }));
        Assert.Equal(2, restored.Count); Assert.False(restored["a"]); Assert.True(restored["b"]);
    }
    [Fact] public void FromJson_Garbage_IsEmpty() => Assert.Empty(BatteryAlerts.FromJson("garbage"));
    [Fact] public void ThresholdChangeAppliesNextEvaluation()
    {
        var alerts = Alerts();
        Assert.Equal(0, Evaluate(alerts, 15, threshold: 10)); Assert.Equal(1, Evaluate(alerts, 15, threshold: 20));
    }
}
