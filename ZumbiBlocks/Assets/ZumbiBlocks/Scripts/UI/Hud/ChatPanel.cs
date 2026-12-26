using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.UI
{
    /// <summary>Chat lines and the field where the player types.</summary>
    class ChatPanel : HudPanel
    {
        const int MostLines = 12;
        const float VisibleTime = 10;
        const float FadeTime = 2;

        static readonly Color[] colors =
        {
            Color.white, new(.986f, 1, 0), Color.red, new(0, .917f, 1), new(1, 0, .848f), new(.035f, 1, 0)
        };

        readonly VisualElement list;
        readonly TextField field;
        readonly Queue<(Label label, float time)> lines = new();
        bool open;
        int closedFrame = -1;

        public bool TakesPauseKey => open || closedFrame == Time.frameCount;

        public ChatPanel(VisualElement root)
        {
            list = root.Q("chat-lines");
            field = root.Q<TextField>("chat-input");
            field.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            MatchChat.Received += AddLine;
        }

        public override void Dispose()
        {
            MatchChat.Received -= AddLine;
            GameInput.Unblock(this);
        }

        void AddLine(string text, ChatColor color)
        {
            var label = UiKit.Text(text, "chat-line").AddTo(list);
            // Text typed by players is shown as it is.
            label.enableRichText = false;
            label.style.color = colors[(int)color];
            lines.Enqueue((label, Time.time));
            if (lines.Count > MostLines) lines.Dequeue().label.RemoveFromHierarchy();
        }

        void OnKey(KeyDownEvent press)
        {
            if (press.keyCode is KeyCode.Return or KeyCode.KeypadEnter)
            {
                MatchChat.Send(field.value);
                Close();
            }
            else if (press.keyCode == KeyCode.Escape) Close();
            else return;
            press.StopPropagation();
        }

        void Open()
        {
            open = true;
            GameInput.Block(this, true);
            field.value = "";
            field.SetVisible(true);
            // The key that opened the field would be typed into it, so the focus waits for the next update.
            field.schedule.Execute(() => field.Focus());
        }

        void Close()
        {
            open = false;
            closedFrame = Time.frameCount;
            field.Blur();
            field.SetVisible(false);
            GameInput.Unblock(this);
        }

        public override void Update(PlayerAvatar player)
        {
            if (!open && GameInput.ChatPressed) Open();
            foreach (var (label, time) in lines)
                label.style.opacity = open ? 1 : Mathf.Clamp01((VisibleTime + FadeTime - (Time.time - time)) / FadeTime);
        }
    }
}
