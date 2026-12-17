using FocusManager.Core.Tests.Time;
using FocusManager.Core.Triggers.Abstractions;
using FocusManager.Core.Triggers.Network;
using Xunit;

namespace FocusManager.Core.Tests.Triggers.Network;

public sealed class WifiSourceTests
{
    private static FakeProtectedClock NewClock() => new("boot-1", TimeSpan.FromSeconds(100), DateTimeOffset.UnixEpoch);

    [Fact]
    public void BeforeTheFirstObservation_TheSourceIsUnavailable()
    {
        var source = new WifiActivationSource("wifi", "p1", new WifiTriggerConfig("UniWiFi"), NewClock());

        var report = source.Evaluate();

        Assert.Equal(ActivationState.Unavailable, report.State);
        Assert.Equal(TriggerKind.NetworkOrLocation, report.Kind);
        Assert.Null(report.OccurrenceId);
    }

    [Fact]
    public void GraceAdvancesWithTheProtectedClock_NotTheWallClock()
    {
        var clock = NewClock();
        var source = new WifiActivationSource("wifi", "p1", new WifiTriggerConfig("UniWiFi"), clock);
        source.Observe(new WifiObservation.Connected("UniWiFi"));
        source.Observe(new WifiObservation.NotConnected());

        clock.SetWallClock(TimeSpan.FromDays(3));
        Assert.Equal(TimeSpan.FromSeconds(60), source.Evaluate().ProtectedRemaining);

        clock.Advance(TimeSpan.FromSeconds(59));
        var lastSecond = source.Evaluate();
        Assert.Equal(ActivationReasonCode.NetworkGraceHold, lastSecond.Reason);
        Assert.Equal(TimeSpan.FromSeconds(1), lastSecond.ProtectedRemaining);

        clock.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(ActivationState.Inactive, source.Evaluate().State);
    }

    [Fact]
    public void ReconnectAfterConfirmedDeparture_IsANewOccurrence()
    {
        var clock = NewClock();
        var source = new WifiActivationSource("wifi", "p1", new WifiTriggerConfig("UniWiFi"), clock);
        var first = source.Observe(new WifiObservation.Connected("UniWiFi"));
        source.Observe(new WifiObservation.NotConnected());
        clock.Advance(TimeSpan.FromSeconds(61));
        source.Evaluate();

        var second = source.Observe(new WifiObservation.Connected("UniWiFi"));

        Assert.NotEqual(first.OccurrenceId, second.OccurrenceId);
        Assert.Equal(ActivationState.Active, second.State);
    }

    [Fact]
    public void ConfigurationWithoutAName_NeverMatches()
    {
        foreach (var ssid in new string?[] { null, "" })
        {
            var result = WifiMatcher.Evaluate(new WifiTriggerConfig(ssid), WifiMatchState.Initial, new WifiObservation.Connected("Anything"), TimeSpan.Zero);

            Assert.Equal(ActivationState.Inactive, result.Activation);
        }
    }

    [Fact]
    public void ClockMovingBackward_DoesNotProduceNegativeElapsedTime()
    {
        var config = new WifiTriggerConfig("UniWiFi");
        var connected = WifiMatcher.Evaluate(config, WifiMatchState.Initial, new WifiObservation.Connected("UniWiFi"), TimeSpan.FromSeconds(100));
        var lost = WifiMatcher.Evaluate(config, connected.State, new WifiObservation.NotConnected(), TimeSpan.FromSeconds(100));

        var earlier = WifiMatcher.Evaluate(config, lost.State, new WifiObservation.NotConnected(), TimeSpan.FromSeconds(10));

        Assert.Equal(ActivationReasonCode.NetworkGraceHold, earlier.Reason);
        Assert.Equal(TimeSpan.FromSeconds(60), earlier.GraceRemaining);
    }
}
