using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.UI
{
    /// <summary>The map that the player used last. Null stands for the city, which is always there.</summary>
    static class MapChoice
    {
        /// <summary>Maps that can be played.</summary>
        public static IEnumerable<MapInfo> All => MapLibrary.All.Where(map => map.IsPlayable);

        public static MapInfo Current
        {
            get => All.FirstOrDefault(map => map.Key == ProfileStore.Current.map);
            set => ProfileStore.Current.map = value?.Key ?? "";
        }

        public static string NameOf(MapInfo map) => map?.Name ?? Texts.Get("maps.city");

        /// <summary>Changes to the map before or after the current one.</summary>
        public static void Move(int step)
        {
            var maps = All.Prepend(null).ToList();
            Current = maps[UiKit.Wrap(maps.IndexOf(Current) + step, maps.Count)];
        }
    }

    /// <summary>Chooses the map of a match for one player.</summary>
    class MapChoiceScreen : ModListScreen
    {
        public override void Build(VisualElement content)
        {
            var column = Column(content);
            column.Add(UiKit.Text(Texts.Get("maps.choose"), "title"));
            var list = AddList(column);
            var description = UiKit.Text("", "note", "mod-description").AddTo(column);
            foreach (var map in MapChoice.All.OrderBy(map => map.Name, StringComparer.CurrentCultureIgnoreCase).Prepend(null))
            {
                var row = Row(map?.Picture, MapChoice.NameOf(map), MapsScreen.OriginOf(map)).AddTo(list);
                void Choose()
                {
                    MapChoice.Current = map;
                    foreach (var other in list.Children()) other.EnableInClassList("row--selected", other == row);
                    description.text = map?.Data.description ?? "";
                }
                row.RegisterCallback<PointerDownEvent>(press =>
                {
                    Choose();
                    if (press.clickCount == 2) Play();
                });
                if (map == MapChoice.Current) Choose();
            }
            var tools = new VisualElement().With("server-tools").AddTo(column);
            tools.Add(UiKit.SmallButton("maps.play", Play));
            tools.Add(UiKit.SmallButton("menu.back", Menu.Back));
        }

        static void Play()
        {
            ProfileStore.Save();
            Gameplay.GameSession.Instance.StartSolo(MapChoice.Current);
        }
    }

    /// <summary>All maps. The player's own can be changed in the editor, and every map can be the start of a new one.</summary>
    class MapsScreen : ModListScreen
    {
        string selected;
        Button edit, copy;

        public override void Build(VisualElement content)
        {
            var column = Column(content);
            column.Add(UiKit.Text(Texts.Get("menu.maps"), "title"));
            var list = AddList(column);
            var maps = MapLibrary.All.OrderBy(map => map.Name, StringComparer.CurrentCultureIgnoreCase).Prepend(null).ToArray();
            var tools = new VisualElement().With("server-tools").AddTo(column);
            tools.Add(UiKit.SmallButton("maps.new", () => MapEditorController.Open(MapDocument.NewMap(FreeName(Texts.Get("maps.newname"))), null)));
            tools.Add(edit = UiKit.SmallButton("maps.edit", Edit));
            tools.Add(copy = UiKit.SmallButton("maps.copy", Copy));
            var more = new VisualElement().With("server-tools").AddTo(column);
            more.Add(UiKit.SmallButton("mods.folder", () => OpenFolder(MapLibrary.Folder)));
            more.Add(UiKit.SmallButton("menu.back", Menu.Back));
            foreach (var map in maps)
            {
                var key = map?.Key ?? "";
                var row = Row(map?.Picture, MapChoice.NameOf(map), Describe(map)).AddTo(list);
                void Choose()
                {
                    selected = key;
                    foreach (var other in list.Children()) other.EnableInClassList("row--selected", other == row);
                    edit.SetEnabled(CanEdit(map));
                    copy.SetEnabled(map?.Problem == null);
                }
                row.RegisterCallback<PointerDownEvent>(press =>
                {
                    Choose();
                    if (press.clickCount == 2 && CanEdit(map)) Edit();
                });
                if (key == (selected ?? "")) Choose();
            }
        }

        static bool CanEdit(MapInfo map) => map is { CanChange: true, Problem: null };

        /// <summary>Where a map comes from.</summary>
        public static string OriginOf(MapInfo map) => map == null ? Texts.Get("maps.original") : map.Origin.Length > 0 ? map.Origin : Texts.Get("maps.own");

        static string Describe(MapInfo map)
        {
            if (map?.Problem != null) return map.Problem.Message;
            return OriginOf(map) + (map == null || map.IsPlayable ? "" : " - " + Texts.Get("maps.unfinished"));
        }

        void Edit()
        {
            if (MapLibrary.Find(selected) is { } map) MapEditorController.Open(map.Data, map.File);
        }

        void Copy()
        {
            var source = MapLibrary.Find(selected)?.Data ?? MapFile.ReadCity();
            source = new MapData
            {
                name = FreeName(Texts.Get("maps.copyname", MapChoice.NameOf(MapLibrary.Find(selected)))),
                description = source.description, hour = source.hour, hourStays = source.hourStays, objects = source.objects
            };
            MapEditorController.Open(source, null);
        }

        /// <summary>Adds a number when a map has the name already.</summary>
        static string FreeName(string name)
        {
            var result = name;
            for (var number = 2; MapLibrary.All.Any(map => map.Name == result); number++) result = $"{name} {number}";
            return result;
        }
    }
}
