using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.UI
{
    /// <summary>Time of the match, announcements and instructions in the middle of the screen.</summary>
    class MatchPanel : HudPanel
    {
        const float BigMessageTime = 4;
        const float BigMessageFade = .6f;
        const float MessageFade = .5f;

        readonly Label clock, big, notice, pickup;
        float bigAlpha, pickupAlpha;
        int shownSecond = -1;

        public MatchPanel(VisualElement root)
        {
            clock = root.Q<Label>("clock");
            big = root.Q<Label>("big-message");
            notice = root.Q<Label>("notice");
            pickup = root.Q<Label>("pickup");
            MatchController.BigMessage += ShowBig;
        }

        public override void Dispose() => MatchController.BigMessage -= ShowBig;
        public override void Attach(PlayerAvatar player) => player.Message += ShowMessage;
        public override void Detach(PlayerAvatar player) => player.Message -= ShowMessage;

        void ShowBig(string text)
        {
            big.text = text;
            bigAlpha = BigMessageTime;
        }

        void ShowMessage(string text, Color color)
        {
            pickup.text = text;
            pickup.style.color = color;
            pickupAlpha = 1;
        }

        public override void Update(PlayerAvatar player)
        {
            bigAlpha = Mathf.Max(0, bigAlpha - BigMessageFade * Time.deltaTime);
            pickupAlpha = Mathf.Max(0, pickupAlpha - MessageFade * Time.deltaTime);
            big.style.opacity = Mathf.Min(1, bigAlpha);
            pickup.style.opacity = pickupAlpha;

            var match = MatchController.Instance;
            if (match == null || !match.IsSpawned) return;
            ShowClock(match.Seconds);
            if (GameInput.StartMatchPressed && match.IsServer) match.Begin();
            notice.SetVisible(!GameInput.Scoreboard);
            notice.text = Notice(player, match);
            var alive = player != null && player.Life == LifeState.Alive;
            var reviving = alive && player.Arms.ReviveProgress >= 0;
            notice.EnableInClassList("notice--revive", reviving);
            notice.EnableInClassList("notice--start", alive && !reviving);
        }

        void ShowClock(int second)
        {
            if (second == shownSecond) return;
            shownSecond = second;
            clock.text = $"{second / 60}:{second % 60:00}";
        }

        static string Notice(PlayerAvatar player, MatchController match)
        {
            var session = PlayerSession.Local;
            if (match.HasEnded) return Texts.Get("result.everyone");
            if (player == null || player.Life == LifeState.Dead)
            {
                if (session == null) return "";
                if (!session.IsDead) return session.SpawnTimeLeft > 0 ? Texts.Get("hud.spawning", Mathf.CeilToInt(session.SpawnTimeLeft)) : "";
                var watched = GameCamera.Instance != null ? GameCamera.Instance.Spectated : null;
                return watched != null && watched.Session != null
                    ? $"{Texts.Get("hud.dead")}\n{Texts.Get("hud.spectating", watched.Session.DisplayName)}"
                    : Texts.Get("hud.dead");
            }
            if (player.Life == LifeState.Downed)
                return player.IsBeingRevived ? Texts.Get("hud.revived") : Texts.Get("hud.dying", Mathf.CeilToInt(player.DownedTimeLeft));
            if (player.Arms.ReviveProgress >= 0) return Texts.Get("hud.reviving");
            if (!match.HasStarted && GameInput.Enabled) return Texts.Get(match.IsServer ? "hud.press" : "hud.waithost");
            return "";
        }
    }
}
