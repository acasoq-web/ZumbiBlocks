using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.ModMenu
{
    /// <summary>The window with the pages of the menu. The match goes on while it is open.</summary>
    class ModWindow
    {
        const float RefreshInterval = .2f;

        readonly ModMenuRoot owner;
        readonly VisualElement window = new(), content = new();
        readonly List<(ModPage page, Button tab)> pages = new();
        ModPage current;
        float refreshTime;

        public bool IsOpen { get; private set; }
        public IEnumerable<ModPage> Pages => pages.Select(entry => entry.page);

        public ModWindow(ModMenuRoot owner, VisualElement root)
        {
            this.owner = owner;
            window.AddToClassList("mod-window");
            content.AddToClassList("mod-content");
            window.style.display = DisplayStyle.None;
            root.Add(window);
            Build();
        }

        /// <summary>Creates the pages in the selected language and shows the same page as before.</summary>
        public void Build()
        {
            var index = pages.FindIndex(entry => entry.page == current);
            pages.Clear();
            window.Clear();
            var side = new VisualElement();
            side.AddToClassList("mod-side");
            var name = new Label("MOD MENU");
            name.AddToClassList("mod-name");
            side.Add(name);
            foreach (var page in ModPages.Create(owner))
            {
                var tab = new Button(() => Show(page)) { text = page.Title };
                tab.AddToClassList("mod-tab");
                side.Add(tab);
                pages.Add((page, tab));
            }
            var hint = new Label(ModTexts.Get("window.close"));
            hint.AddToClassList("mod-hint");
            side.Add(hint);
            window.Add(side);
            window.Add(content);
            Show(pages[Mathf.Max(0, index)].page);
        }

        public void Show(ModPage page)
        {
            current = page;
            content.Clear();
            content.Add(page.Root);
            foreach (var (other, tab) in pages) tab.EnableInClassList("mod-on", other == page);
            page.Refresh();
        }

        public void Toggle()
        {
            IsOpen = !IsOpen;
            window.style.display = IsOpen ? DisplayStyle.Flex : DisplayStyle.None;
            if (IsOpen)
            {
                GameInput.Block(owner, true);
                current.Refresh();
            }
            else GameInput.Unblock(owner);
        }

        public void Update()
        {
            if (!IsOpen || (refreshTime += Time.unscaledDeltaTime) < RefreshInterval) return;
            refreshTime = 0;
            current.Refresh();
        }
    }
}
