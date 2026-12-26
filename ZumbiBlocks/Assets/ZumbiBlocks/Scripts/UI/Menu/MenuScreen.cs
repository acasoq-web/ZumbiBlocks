using UnityEngine.UIElements;
using ZumbiBlocks.Core;

namespace ZumbiBlocks.UI
{
    /// <summary>One page of the menu. It is built again each time it is shown or the language changes.</summary>
    abstract class MenuScreen
    {
        public MenuController Menu { get; set; }

        protected static PlayerProfile Profile => ProfileStore.Current;

        public abstract void Build(VisualElement content);

        /// <summary>Called when another page takes the place of this one.</summary>
        public virtual void Closed() { }

        public virtual void Update() { }

        protected static VisualElement Column(VisualElement content) => new VisualElement { pickingMode = PickingMode.Ignore }.With("column").AddTo(content);

        protected void AddBack(VisualElement parent) => parent.Add(UiKit.WideButton("menu.back", Menu.Back));
    }
}
