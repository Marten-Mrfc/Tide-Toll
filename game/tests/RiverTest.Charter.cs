using System;
using System.Threading.Tasks;
using Godot;

namespace TideToll.Game.Tests;

/// <summary>
/// Review of n7 step 3 (code review item 2): the charter's banner ("Ring in the next age when you are ready") outlived
/// the ring-in and could come back after the age's page. Here the age is rung in while one charter banner shows and a
/// second waits behind it: the one showing leaves by the banners' eased motion (no frame steps its opacity more than the
/// message bounds allow), the waiting one is dropped, and none shows again in the 20 s after the age's page closes.
/// </summary>
public partial class RiverTest
{
    private int _ringFrame = -1;
    private bool _charterAgain;
    private float _charterStep;

    /// <summary>Before the ring: one charter banner showing, one waiting.</summary>
    private async Task CharterBannersUp()
    {
        var h = Main.Hud;
        h.Large(TownHud.CharterBannerHead, "The town is granted its charter. Ring in the next age when you are ready.", TownHud.PrioMoment, TownHud.BannerLongStay, "");
        await Until(() => h.LargeQueue.Now == MessageQueue.Phase.Hold && h.BannerText.StartsWith(TownHud.CharterBannerHead), 900, "the charter's banner showing");
        // A second one waiting behind it (the queue never holds the same text twice, so its words differ a little).
        h.Large(TownHud.CharterBannerHead, "The town is granted its charter: ring in the next age when you are ready.", TownHud.PrioMoment, TownHud.BannerLongStay, "");
        Check(h.LargeQueue.Waiting >= 1, "a second charter banner waits");
    }

    /// <summary>Every frame from the ring until the charter's banner is gone: its opacity steps (the leave is eased).</summary>
    public override void _Process(double delta)
    {
        if (_ringFrame < 0 || Main?.Hud == null) return;
        var q = Main.Hud.LargeQueue;
        bool charter = q.Showing && q.Current.Head == TownHud.CharterBannerHead;
        float a = charter ? q.Alpha : 0f;
        if (_charterLast >= 0f) _charterStep = Math.Max(_charterStep, Math.Abs(a - _charterLast));
        _charterLast = charter ? a : -1f;
    }
    private float _charterLast = -1f;

    /// <summary>Right after the ring: the waiting charter banner is gone; the one showing is leaving (sampled each frame).</summary>
    private void CharterBannerAtRing()
    {
        var h = Main.Hud;
        bool waiting = false;
        for (int i = 0; i < h.LargeQueue.Waiting; i++) if (h.LargeQueue.Waiter(i).Head == TownHud.CharterBannerHead) waiting = true;
        Check(!waiting, "the waiting charter banner is dropped at the ring");
        _ringFrame = (int)Engine.GetProcessFrames();
        _charterLast = h.LargeQueue.Showing ? h.LargeQueue.Alpha : -1f;
    }

    /// <summary>After the age's page: no charter banner for 20 s.</summary>
    private async Task NoCharterBannerAgain()
    {
        var h = Main.Hud;
        for (int k = 0; k < 60 * 20; k++)
        {
            await Frames(1);
            if (h.BannerText.StartsWith(TownHud.CharterBannerHead)) _charterAgain = true;
        }
        Check(!_charterAgain, "the charter's banner does not come back after the ring");
        Check(_charterStep <= 0.34f, $"the charter's banner left eased (largest opacity step in a frame {_charterStep:0.00})");
        _ringFrame = -1;
    }
}
