using System;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.UI
{
    /// <summary>Buttons shown over the match: resume, options and disconnect. The match does not stop.</summary>
    class PauseWindow : HudPanel
    {
        readonly VisualElement window;
        bool open;

        /// <summary>Tells whether another window uses the pause key in this frame.</summary>
        public Func<bool> IsKeyTaken { get; set; }

        public PauseWindow(VisualElement root) => window = root.Q("pause");

        public override void Dispose() => GameInput.Unblock(this);

        public override void Update(PlayerAvatar player)
        {
            if (!GameInput.PausePressed || IsKeyTaken()) return;
            if (open) Close();
            else Open();
        }

        void Open()
        {
            open = true;
            GameInput.Block(this, true);
            window.SetVisible(true);
            ShowMain();
        }

        void Close()
        {
            ProfileStore.Save();
            open = false;
            window.Clear();
            window.SetVisible(false);
            GameInput.Unblock(this);
        }

        void ShowMain()
        {
            window.Clear();
            var code = GameSession.Instance.JoinCode;
            if (code.Length > 0) window.Add(UiKit.Text(Texts.Get("pause.code", code), "pause-code"));
            AddButton(window, "pause.resume", Close);
            AddButton(window, "menu.options", () => OptionsPages.ShowMain(window, ShowMain));
            if (GameSession.Instance.IsTest) AddButton(window, "pause.editor", GameSession.Instance.Leave);
            else AddButton(window, "pause.leave", ShowQuestion);
        }

        void ShowQuestion()
        {
            window.Clear();
            window.Add(UiKit.Text(Texts.Get("pause.question"), "pause-title"));
            var answers = new VisualElement().With("pause-answers").AddTo(window);
            AddButton(answers, "common.yes", GameSession.Instance.Leave);
            AddButton(answers, "common.no", ShowMain);
        }

        static void AddButton(VisualElement parent, string key, Action clicked) =>
            parent.Add(new Button(clicked) { text = Texts.Get(key) }.With("pause-button"));
    }
}
