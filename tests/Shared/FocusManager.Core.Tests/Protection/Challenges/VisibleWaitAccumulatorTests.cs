using FocusManager.Core.Protection.Challenges;
using FocusManager.Core.Protection.Levels;
using FocusManager.Core.Tests.Time;
using FocusManager.Core.Time;
using Xunit;

namespace FocusManager.Core.Tests.Protection.Challenges;

/// <summary>T096: accumulator and challenge behavior that needs the clock to misbehave or needs direct access.</summary>
public sealed class VisibleWaitAccumulatorTests
{
    private static FakeProtectedClock NewClock() => new("boot-1", TimeSpan.FromHours(1), new DateTimeOffset(2026, 12, 14, 8, 0, 0, TimeSpan.Zero));

    [Fact]
    public void BootChangeWithoutRestart_CreditsNothingAndMarksTimeUnverified()
    {
        var clock = NewClock();
        var wait = new VisibleWaitAccumulator(clock, TimeSpan.FromSeconds(30));
        wait.Report(WaitScreenState.Visible);
        clock.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(TimeSpan.FromSeconds(3), wait.Evaluate().Credited);

        clock.Reboot(TimeSpan.FromHours(5), TimeSpan.FromSeconds(1));
        var afterBoot = wait.Evaluate();

        Assert.Equal(TimeSpan.FromSeconds(3), afterBoot.Credited);
        Assert.True(wait.TimeUnverified);
        clock.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(TimeSpan.FromSeconds(3), wait.Evaluate().Credited);
    }

    [Fact]
    public void ClockWithoutMonotonicSource_NeverCredits()
    {
        var clock = new WallOnlyClock();
        var wait = new VisibleWaitAccumulator(clock, TimeSpan.FromSeconds(10));

        wait.Report(WaitScreenState.Visible);
        clock.Wall += TimeSpan.FromHours(1);
        wait.Report(WaitScreenState.Visible);

        Assert.Equal(TimeSpan.Zero, wait.Evaluate().Credited);
        Assert.True(wait.TimeUnverified);
    }

    [Fact]
    public void CreditIsCappedAtTheRequiredAmount_AndNeverDecreases()
    {
        var clock = NewClock();
        var wait = new VisibleWaitAccumulator(clock, TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(60));
        wait.Report(WaitScreenState.Visible);
        clock.Advance(TimeSpan.FromSeconds(30));

        var done = wait.Evaluate();
        wait.Report(WaitScreenState.Hidden);
        clock.Advance(TimeSpan.FromSeconds(30));

        Assert.True(done.IsComplete);
        Assert.Equal(TimeSpan.FromSeconds(4), done.Credited);
        Assert.Equal(TimeSpan.Zero, done.Remaining);
        Assert.Equal(TimeSpan.FromSeconds(4), wait.Evaluate().Credited);
    }

    [Fact]
    public void Restore_ClampsToRequiredAndReportsCorruption()
    {
        var clock = NewClock();

        var tooMuch = VisibleWaitAccumulator.Restore(clock, TimeSpan.FromSeconds(10), new VisibleWaitSnapshot(TimeSpan.FromHours(1)));
        var corrupt = VisibleWaitAccumulator.Restore(clock, TimeSpan.FromSeconds(10), new VisibleWaitSnapshot(TimeSpan.FromSeconds(-5)));
        var missing = VisibleWaitAccumulator.Restore(clock, TimeSpan.FromSeconds(10), null);

        Assert.Equal(TimeSpan.FromSeconds(10), tooMuch.Evaluate().Credited);
        Assert.False(tooMuch.StateLost);
        Assert.Equal(TimeSpan.Zero, corrupt.Evaluate().Credited);
        Assert.True(corrupt.StateLost);
        Assert.Equal(TimeSpan.Zero, missing.Evaluate().Credited);
        Assert.False(missing.StateLost);
    }

    [Fact]
    public void RestoredWait_CreditsNothingUntilAFreshVisibleReport()
    {
        var clock = NewClock();
        var restored = VisibleWaitAccumulator.Restore(clock, TimeSpan.FromSeconds(30), new VisibleWaitSnapshot(TimeSpan.FromSeconds(12)));

        clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(TimeSpan.FromSeconds(12), restored.Evaluate().Credited);

        restored.Report(WaitScreenState.Visible);
        clock.Advance(TimeSpan.FromSeconds(2));
        Assert.Equal(TimeSpan.FromSeconds(14), restored.Evaluate().Credited);
    }

    [Fact]
    public void ParallelReportsAtOneInstant_CreditNothing()
    {
        var clock = NewClock();
        var wait = new VisibleWaitAccumulator(clock, TimeSpan.FromSeconds(30));

        Parallel.For(0, 2000, _ => wait.Report(WaitScreenState.Visible));

        Assert.Equal(TimeSpan.Zero, wait.Evaluate().Credited);
        clock.Advance(TimeSpan.FromSeconds(1));
        Parallel.For(0, 2000, _ => wait.Report(WaitScreenState.Visible));
        Assert.Equal(TimeSpan.FromSeconds(1), wait.Evaluate().Credited);
    }

    [Fact]
    public void Arguments_AreValidated()
    {
        var clock = NewClock();

        Assert.Throws<ArgumentNullException>(() => new VisibleWaitAccumulator(null!, TimeSpan.FromSeconds(1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new VisibleWaitAccumulator(clock, TimeSpan.FromSeconds(-1)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new VisibleWaitAccumulator(clock, TimeSpan.FromSeconds(1), TimeSpan.Zero));
        Assert.Throws<ArgumentOutOfRangeException>(() => new VisibleWaitAccumulator(clock, TimeSpan.FromSeconds(1)).Report((WaitScreenState)99));
    }

    [Fact]
    public void FrictionChallenge_RejectsInvalidConfigurationWithoutEchoingThePhrase()
    {
        var clock = NewClock();

        var tooShort = Assert.Throws<ArgumentException>(() => ExitChallenge.CreateFriction(new FrictionConfig(4), clock));
        var blank = Assert.Throws<ArgumentException>(() => ExitChallenge.CreateFriction(new FrictionConfig(30, "  "), clock));
        var longPhrase = new string('p', 201);
        var overlong = Assert.Throws<ArgumentException>(() => ExitChallenge.CreateFriction(new FrictionConfig(0, longPhrase), clock));

        Assert.Contains(nameof(ProtectionConfigIssue.FrictionWaitOutOfRange), tooShort.Message);
        Assert.Contains(nameof(ProtectionConfigIssue.FrictionPhraseInvalid), blank.Message);
        Assert.DoesNotContain(longPhrase, overlong.Message);
    }

    [Fact]
    public void RecoveryChallenge_ValidatesPhraseAndWait()
    {
        var clock = NewClock();

        var password = new PasswordProtectionConfig("fixture", "pbkdf2-sha256", "fixture");
        Assert.Throws<ArgumentOutOfRangeException>(() => ExitChallenge.CreateRecovery(clock, password, (RecoveryLanguage)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => ExitChallenge.CreateRecovery(
            clock, password with { RecoveryWaitMinutes = 0 }, RecoveryLanguage.Russian));
        var ok = ExitChallenge.CreateRecovery(clock, password, RecoveryLanguage.English);

        Assert.Equal(ExitChallengeKind.Recovery, ok.Kind);
        Assert.Equal(TimeSpan.FromMinutes(5), ok.GetStatus().Wait.Required);
    }

    [Fact]
    public void Challenge_IsNotCompleteBeforeWait_EvenWhenPhraseWasPreviouslyRejected()
    {
        var clock = NewClock();
        var challenge = ExitChallenge.CreateFriction(new FrictionConfig(10, "go"), clock);

        Assert.Equal(PhraseResult.WaitNotComplete, challenge.SubmitPhrase("go", PhraseInputMethod.Typed));
        challenge.ReportScreen(WaitScreenState.Visible);
        for (var i = 0; i < 10; i++)
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            challenge.ReportScreen(WaitScreenState.Visible);
        }

        Assert.False(challenge.GetStatus().IsComplete);
        Assert.Equal(PhraseResult.Accepted, challenge.SubmitPhrase("go", PhraseInputMethod.Typed));
        Assert.True(challenge.GetStatus().IsComplete);
    }

    [Fact]
    public void SubmitPhrase_RejectsUndefinedInputMethod_WithoutAcceptingOrChangingState()
    {
        var clock = NewClock();
        var challenge = ExitChallenge.CreateFriction(new FrictionConfig(0, "go"), clock);

        Assert.Throws<ArgumentOutOfRangeException>(() => challenge.SubmitPhrase("go", (PhraseInputMethod)99));
        Assert.Throws<ArgumentOutOfRangeException>(() => challenge.SubmitPhrase("go", (PhraseInputMethod)(-1)));

        Assert.False(challenge.GetStatus().PhraseAccepted);
        Assert.Equal(PhraseResult.Accepted, challenge.SubmitPhrase("go", PhraseInputMethod.Typed));
    }

    private sealed class WallOnlyClock : IProtectedClock
    {
        public DateTimeOffset Wall { get; set; } = DateTimeOffset.UnixEpoch;

        public ProtectedTimeReading Read() => new(ProtectedTimeSources.WallClock, null, TimeSpan.Zero, Wall);
    }
}
