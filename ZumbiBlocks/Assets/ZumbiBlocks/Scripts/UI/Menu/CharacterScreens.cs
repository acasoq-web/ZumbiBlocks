using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.UI
{
    class CharacterScreen : MenuScreen
    {
        public override void Build(VisualElement content)
        {
            var column = Column(content);
            column.Add(UiKit.WideButton("character.shop", () => Menu.Open(new ShopScreen())));
            column.Add(UiKit.WideButton("character.skills", null, false));
            column.Add(UiKit.WideButton("character.look", () => Menu.Open(new AppearanceScreen())));
            column.Add(UiKit.WideButton("character.organize", () => Menu.Open(new EquipmentScreen())));
            column.Add(UiKit.WideButton("character.reset", () => Menu.Open(new ResetScreen())));
            AddBack(column);
        }
    }

    class AppearanceScreen : MenuScreen
    {
        public override void Build(VisualElement content)
        {
            var palette = GameContent.Active.Appearance;
            var column = Column(content);
            column.Add(UiKit.Field("look.name", Profile.playerName, PlayerProfile.MaxNameLength, text =>
            {
                Profile.playerName = text;
                Menu.Side.ShowTitle(Profile.DisplayName);
            }));
            column.Add(UiKit.Picker(() => Texts.Get("look.skin", Profile.appearance.skin + 1), step =>
            {
                Profile.appearance.skin = (byte)UiKit.Wrap(Profile.appearance.skin + step, palette.Skins.Length);
                Menu.Stage.RefreshCharacter();
            }));
            column.Add(UiKit.Picker(() => Profile.appearance.beard < 0 ? Texts.Get("look.nobeard") : Texts.Get("look.beard", Profile.appearance.beard + 1), step =>
            {
                // The position before the first beard is a shaved face.
                Profile.appearance.beard = (sbyte)(UiKit.Wrap(Profile.appearance.beard + 1 + step, palette.Beards.Length + 1) - 1);
                Menu.Stage.RefreshCharacter();
            }));
            column.Add(UiKit.Picker(() => $"{Texts.Get("look.beardcolor")} #{Profile.appearance.beardColor + 1}", step =>
            {
                Profile.appearance.beardColor = (byte)UiKit.Wrap(Profile.appearance.beardColor + step, palette.Hairs.Length);
                Menu.Stage.RefreshCharacter();
            }));
            column.Add(UiKit.Picker(() => $"{Texts.Get("look.shirt")} #{Profile.appearance.shirt + 1}", step =>
            {
                Profile.appearance.shirt = (byte)UiKit.Wrap(Profile.appearance.shirt + step, palette.Shirts.Length);
                Menu.Stage.RefreshCharacter();
            }));
            AddBack(column);
        }

        public override void Closed() => ProfileStore.Save();
    }

    /// <summary>Order of the items carried into a match.</summary>
    class EquipmentScreen : MenuScreen
    {
        public static ItemDefinition ItemAt(int slot) => GameContent.Active.Items.Find(Profile.loadout[slot]);

        /// <summary>The slot holds an item of a mod that is not in use. It comes back together with the mod.</summary>
        public static bool IsUnknown(int slot) => !string.IsNullOrEmpty(Profile.loadout[slot]) && ItemAt(slot) == null;

        public static void Swap(int from, int to)
        {
            (Profile.loadout[from], Profile.loadout[to]) = (Profile.loadout[to], Profile.loadout[from]);
            ProfileStore.Save();
        }

        public override void Build(VisualElement content)
        {
            var column = Column(content);
            column.Add(UiKit.Text(Texts.Get("character.organize"), "title"));
            var grid = new SlotGrid(ItemAt, null, IsUnknown).AddTo(column);
            var name = UiKit.Text("", "item-name").AddTo(column);
            grid.Moved += Swap;
            grid.Hovered += slot => name.text = slot < 0 ? "" : IsUnknown(slot) ? Texts.Get("shop.unknown") : ItemAt(slot) is { } item ? item.DisplayName : "";
            AddBack(column);
        }
    }

    class ResetScreen : MenuScreen
    {
        public override void Build(VisualElement content)
        {
            var column = Column(content);
            column.Add(UiKit.Text(Texts.Get("character.reset"), "title"));
            column.Add(UiKit.Text(Texts.Get("reset.question"), "note"));
            column.Add(UiKit.WideButton("common.yes", () =>
            {
                Profile.ResetProgress(ProfileStore.StartingItems);
                Profile.appearance = AppearanceData.Default;
                ProfileStore.Save();
                Menu.Home();
            }));
            AddBack(column);
        }
    }
}
