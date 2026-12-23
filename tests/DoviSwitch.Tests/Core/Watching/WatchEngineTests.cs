using Microsoft.Extensions.Logging;

namespace DoviSwitch.Tests.Core.Watching;

internal sealed class WatchEngineTests
{
    private const uint Player = 100;
    private const uint OtherPlayer = 200;

    private static readonly MonitorInfo Left = new("left", "PG32UCDM", HdrFlavor.Hdr10);
    private static readonly MonitorInfo Right = new("right", "LG OLED", HdrFlavor.Hdr10);
    private static readonly MonitorInfo Office = new("office", "Office SDR", Flavor: null);

    private readonly FakeDisplay display = new(Left, Right, Office);

    private readonly MockLogger<WatchEngine> logger = Mock.Logger<WatchEngine>();

    [Test]
    public async Task Activate_switches_every_capable_monitor_until_the_playback_monitor_is_known()
    {
        var engine = CreateEngine();

        engine.Activate(Player);

        await Assert.That(display.FlavorOf(Left.Key)).IsEqualTo(HdrFlavor.DolbyVision);
        await Assert.That(display.FlavorOf(Right.Key)).IsEqualTo(HdrFlavor.DolbyVision);
        await Assert.That(display.FlavorOf(Office.Key)).IsNull();
        logger.VerifyLog(LogLevel.Information, "PG32UCDM: DolbyVision", Times.Once);
    }

    [Test]
    public async Task Activate_switches_only_the_reported_monitor_whatever_the_case_of_its_key()
    {
        var engine = CreateEngine();

        engine.Move(Player, Left.Key.ToUpperInvariant());
        engine.Activate(Player);

        await Assert.That(display.Requests).IsEquivalentTo([(Left.Key, HdrFlavor.DolbyVision)]);
    }

    [Test]
    public async Task A_repeated_activation_neither_switches_nor_queries_the_display_again()
    {
        var engine = CreateEngine();
        engine.Move(Player, Left.Key);
        engine.Activate(Player);
        var queriesAfterFirstActivation = display.MonitorQueries;

        engine.Activate(Player);

        await Assert.That(display.Requests).Count().IsEqualTo(1);
        await Assert.That(display.MonitorQueries).IsEqualTo(queriesAfterFirstActivation);
    }

    [Test]
    public async Task A_monitor_the_user_already_put_in_dolby_vision_is_neither_switched_nor_restored()
    {
        var userChoice = new FakeDisplay(Left with { Flavor = HdrFlavor.DolbyVision });
        var engine = CreateEngine(userChoice);

        engine.Activate(Player);
        engine.Deactivate(Player);

        await Assert.That(userChoice.Requests).IsEmpty();
    }

    [Test]
    public async Task Configured_monitor_patterns_limit_the_switch()
    {
        var engine = CreateEngine(config: new AppConfig { Monitors = ["oled"] });

        engine.Activate(Player);

        await Assert.That(display.Requests).IsEquivalentTo([(Right.Key, HdrFlavor.DolbyVision)]);
    }

    [Test]
    public async Task Moving_a_dolby_vision_playback_moves_the_switch()
    {
        var engine = CreateEngine();
        engine.Move(Player, Left.Key);
        engine.Activate(Player);

        engine.Move(Player, Right.Key);

        await Assert.That(display.Requests).IsEquivalentTo(
            [(Left.Key, HdrFlavor.DolbyVision), (Left.Key, HdrFlavor.Hdr10), (Right.Key, HdrFlavor.DolbyVision)],
            CollectionOrdering.Matching);
    }

    [Test]
    public async Task The_same_monitor_reported_again_in_any_case_does_not_query_the_display_again()
    {
        var engine = CreateEngine();
        engine.Move(Player, Left.Key);
        engine.Activate(Player);
        var queriesWhilePlaying = display.MonitorQueries;

        engine.Move(Player, Left.Key.ToUpperInvariant());

        await Assert.That(display.MonitorQueries).IsEqualTo(queriesWhilePlaying);
    }

    [Test]
    public async Task Moving_a_playback_that_is_not_dolby_vision_does_not_query_the_display()
    {
        var engine = CreateEngine();

        engine.Move(OtherPlayer, Right.Key);
        engine.Move(OtherPlayer, Left.Key);

        await Assert.That(display.MonitorQueries).IsEqualTo(0);
    }

    [Test]
    public async Task Deactivate_restores_hdr10()
    {
        var engine = CreateEngine();
        engine.Move(Player, Left.Key);
        engine.Activate(Player);

        engine.Deactivate(Player);

        await Assert.That(display.Requests).IsEquivalentTo(
            [(Left.Key, HdrFlavor.DolbyVision), (Left.Key, HdrFlavor.Hdr10)],
            CollectionOrdering.Matching);
    }

    [Test]
    public async Task Deactivate_or_close_of_a_playback_that_is_not_dolby_vision_does_nothing()
    {
        var engine = CreateEngine();
        engine.Move(Player, Left.Key);

        engine.Deactivate(Player);
        engine.Deactivate(OtherPlayer);
        engine.Close(Player);
        engine.Close(OtherPlayer);

        await Assert.That(display.Requests).IsEmpty();
    }

    [Test]
    public async Task A_monitor_stays_in_dolby_vision_until_its_last_playback_closes()
    {
        var engine = CreateEngine();
        engine.Move(Player, Left.Key);
        engine.Move(OtherPlayer, Left.Key);
        engine.Activate(Player);
        engine.Activate(OtherPlayer);

        engine.Close(Player);
        var flavorWhileOtherPlays = display.FlavorOf(Left.Key);
        engine.Close(OtherPlayer);

        await Assert.That(flavorWhileOtherPlays).IsEqualTo(HdrFlavor.DolbyVision);
        await Assert.That(display.FlavorOf(Left.Key)).IsEqualTo(HdrFlavor.Hdr10);
    }

    [Test]
    public async Task A_failed_switch_is_logged_and_not_restored_later()
    {
        var engine = CreateEngine();
        engine.Move(Player, Left.Key);
        display.FailWith = new InvalidOperationException("Windows said no");

        engine.Activate(Player);
        display.FailWith = null;
        engine.Deactivate(Player);

        await Assert.That(display.Requests).IsEmpty();
        logger.VerifyLog(LogLevel.Warning, "PG32UCDM: could not set DolbyVision: Windows said no", Times.Once);
    }

    [Test]
    public async Task A_switch_that_windows_does_not_apply_is_logged_and_not_restored_later()
    {
        var engine = CreateEngine();
        engine.Move(Player, Left.Key);
        display.IgnoreRequests = true;

        engine.Activate(Player);
        engine.Deactivate(Player);

        await Assert.That(display.Requests).IsEquivalentTo([(Left.Key, HdrFlavor.DolbyVision)]);
        logger.VerifyLog(LogLevel.Warning, "PG32UCDM: requested DolbyVision but Windows reports Hdr10", Times.Once);
    }

    [Test]
    public async Task A_restore_on_a_monitor_whose_hdr_was_turned_off_is_logged()
    {
        var engine = CreateEngine();
        engine.Move(Player, Left.Key);
        engine.Activate(Player);
        display.TurnOffHdr(Left.Key);
        // With HDR off, Windows leaves the flavor unset whatever is requested.
        display.IgnoreRequests = true;

        engine.Deactivate(Player);

        await Assert.That(display.Requests).IsEquivalentTo(
            [(Left.Key, HdrFlavor.DolbyVision), (Left.Key, HdrFlavor.Hdr10)],
            CollectionOrdering.Matching);
        logger.VerifyLog(LogLevel.Warning, "PG32UCDM: requested Hdr10 but Windows reports nothing", Times.Once);
    }

    [Test]
    public async Task CloseAll_restores_every_switched_monitor()
    {
        var engine = CreateEngine();
        engine.Activate(Player);
        var flavorsWhilePlaying = (display.FlavorOf(Left.Key), display.FlavorOf(Right.Key));

        engine.CloseAll();

        await Assert.That(flavorsWhilePlaying).IsEqualTo((HdrFlavor.DolbyVision, HdrFlavor.DolbyVision));
        await Assert.That(display.FlavorOf(Left.Key)).IsEqualTo(HdrFlavor.Hdr10);
        await Assert.That(display.FlavorOf(Right.Key)).IsEqualTo(HdrFlavor.Hdr10);
    }

    [Test]
    public async Task CloseAll_reports_a_switched_monitor_that_was_unplugged()
    {
        var engine = CreateEngine();
        engine.Move(Player, Left.Key);
        engine.Activate(Player);
        display.Unplug(Left.Key);

        engine.CloseAll();

        await Assert.That(display.Requests).IsEquivalentTo([(Left.Key, HdrFlavor.DolbyVision)]);
        logger.VerifyLog(LogLevel.Warning, "Cannot restore 'PG32UCDM': monitor not present", Times.Once);
    }

    [Test]
    public async Task CloseAll_without_switched_monitors_touches_nothing()
    {
        var engine = CreateEngine();
        engine.Move(Player, Left.Key);

        engine.CloseAll();

        await Assert.That(display.Requests).IsEmpty();
    }

    [Test]
    public async Task ResetDolbyVisionMonitors_puts_the_selected_monitors_left_in_dolby_vision_back_to_hdr10()
    {
        var leftByKilledRun = new FakeDisplay(
            Left with { Flavor = HdrFlavor.DolbyVision },
            Right with { Flavor = HdrFlavor.DolbyVision },
            new MonitorInfo("tv", "Living room PG27", HdrFlavor.Hdr10),
            Office);
        var engine = CreateEngine(leftByKilledRun, new AppConfig { Monitors = ["PG"] });

        engine.ResetDolbyVisionMonitors();

        await Assert.That(leftByKilledRun.Requests).IsEquivalentTo([(Left.Key, HdrFlavor.Hdr10)]);
        await Assert.That(leftByKilledRun.FlavorOf(Right.Key)).IsEqualTo(HdrFlavor.DolbyVision);
        logger.VerifyLog(LogLevel.Information, "Restoring HDR10 on monitors left in Dolby Vision", Times.Once);
    }

    [Test]
    public async Task ResetDolbyVisionMonitors_touches_nothing_when_no_monitor_is_left_in_dolby_vision()
    {
        CreateEngine().ResetDolbyVisionMonitors();

        await Assert.That(display.Requests).IsEmpty();
        logger.VerifyNoLogs();
    }

    private WatchEngine CreateEngine(FakeDisplay? displayOverride = null, AppConfig? config = null)
    {
        return new WatchEngine(displayOverride ?? display, config ?? new AppConfig(), logger);
    }
}
