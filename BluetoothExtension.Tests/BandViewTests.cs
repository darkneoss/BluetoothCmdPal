using System.Linq;
using BluetoothExtension;
using Xunit;

namespace BluetoothExtension.Tests;

public sealed class BandViewTests
{
    [Fact] public void Entries_OnlyConnectedWithBattery()
    {
        var result = BandView.Entries(new[] { TestDevices.Device("yes", 82), TestDevices.Device("no", 10, false), TestDevices.Device("unknown") }, 15);
        Assert.Equal("yes", Assert.Single(result).Device.Key);
    }
    [Fact] public void Entries_LowestFirst_CapsAtFour()
    {
        var result = BandView.Entries(new[] { TestDevices.Device("f", 60), TestDevices.Device("d", 40),
            TestDevices.Device("a", 10), TestDevices.Device("c", 30), TestDevices.Device("e", 50), TestDevices.Device("b", 20) }, 15);
        Assert.Equal(4, result.Count);
        Assert.Equal(new[] { 10, 20, 30, 40 }, result.Select(x => x.Device.Battery!.Percent));
    }
    [Fact] public void Entries_TitleAndLowFlag()
    {
        var result = BandView.Entries(new[] { TestDevices.Device("a", 82), TestDevices.Device("b", 15) }, 15);
        Assert.Equal("15%", result[0].Title);
        Assert.True(result[0].Low);
        Assert.Equal("82%", result[1].Title);
        Assert.False(result[1].Low);
    }
}
