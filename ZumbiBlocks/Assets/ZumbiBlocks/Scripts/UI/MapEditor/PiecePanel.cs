using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Maps;
using Object = UnityEngine.Object;

namespace ZumbiBlocks.UI
{
    /// <summary>Names of everything that a map is made of.</summary>
    static class PieceNames
    {
        public static string Of(MapPiece piece) => piece.DisplayName.Length > 0 ? piece.DisplayName : Texts.Get("piece." + piece.Key);

        public static string Of(MapObject source, MapPieceCatalog catalog) => source.kind switch
        {
            MapObjectKind.Piece => Of(catalog.Find(source.piece)),
            MapObjectKind.Block => Texts.Get("block." + source.shape),
            MapObjectKind.Light => Texts.Get("lamp." + source.light),
            _ => Texts.Get("area." + source.area)
        };
    }

    /// <summary>Everything that can be put on the map, in groups with pictures, at the left side of the screen.</summary>
    sealed class PiecePanel : IDisposable
    {
        const int PictureWidth = 156, PictureHeight = 112, PicturesPerFrame = 2;
        const string BlockGroup = "Blocks", AreaGroup = "Areas";

        static readonly Quaternion view = Quaternion.Euler(24, 215, 0);
        /// <summary>The front of a piece starts turned to the place where the editor opens.</summary>
        static readonly Vector3 towardsView = new(0, 180, 0);
        /// <summary>Direction of a new cone of light.</summary>
        public static readonly Vector3 Downwards = new(90, 0, 0);

        sealed class Tile
        {
            public MapObject template;
            public string name, group;
            public Button button;
            public VisualElement picture;
            public Texture2D drawing;
        }

        readonly MapWorkspace workspace;
        readonly VisualElement tabs, list;
        readonly List<Tile> tiles = new();
        readonly Dictionary<string, Button> tabButtons = new();
        PhotoStudio studio;
        string group = BlockGroup, filter = "";
        /// <summary>The next block looks like the last one.</summary>
        MapObject lastBlock;

        public PiecePanel(VisualElement root, MapWorkspace workspace)
        {
            this.workspace = workspace;
            foreach (var shape in (BlockShape[])Enum.GetValues(typeof(BlockShape))) Add(BlockGroup, NewBlock(shape));
            foreach (var area in (AreaKind[])Enum.GetValues(typeof(AreaKind))) Add(AreaGroup, NewArea(area), IconOf(area), MapView.ColorOf(area));
            foreach (var light in (LampShape[])Enum.GetValues(typeof(LampShape))) Add(AreaGroup, NewLamp(light), light == LampShape.Cone ? "Spotlight" : "Lamp", new Color(1, .84f, .6f));
            foreach (var piece in workspace.Catalog.Pieces.Where(piece => !piece.IsHidden).OrderBy(PieceNames.Of, StringComparer.CurrentCultureIgnoreCase))
                Add(piece.Group.ToString(), new MapObject { piece = piece.Key, rotation = towardsView });

            var search = new TextField { maxLength = 30 }.With("ed-search").AddTo(root);
            search.textEdition.placeholder = Texts.Get("editor.search");
            search.RegisterValueChangedCallback(change =>
            {
                filter = change.newValue.Trim();
                Refresh();
            });
            tabs = new VisualElement().With("ed-tabs").AddTo(root);
            foreach (var name in tiles.Select(tile => tile.group).Distinct())
            {
                var tab = EditorKit.Text("pieces." + name, () =>
                {
                    group = name;
                    search.value = "";
                    Refresh();
                }).With("ed-tab").AddTo(tabs);
                tabButtons[name] = tab;
            }
            var scroll = new ScrollView { mouseWheelScrollSize = 90 }.With("ed-scroll").AddTo(root);
            list = new VisualElement().With("ed-tiles").AddTo(scroll);
            workspace.ToolChanged += MarkActive;
            workspace.Document.Changed += RememberBlock;
            Refresh();
        }

        public void Dispose()
        {
            workspace.ToolChanged -= MarkActive;
            workspace.Document.Changed -= RememberBlock;
            studio?.Dispose();
            foreach (var tile in tiles)
                if (tile.drawing != null) Object.Destroy(tile.drawing);
        }

        static MapObject NewBlock(BlockShape shape) => new()
        {
            kind = MapObjectKind.Block, shape = shape, color = new Color32(168, 168, 168, 255),
            size = shape switch
            {
                BlockShape.Stairs => new Vector3(2, 2, 3),
                BlockShape.Cylinder => new Vector3(1, 3, 1),
                _ => new Vector3(2, 1, 2)
            }
        };

        static MapObject NewArea(AreaKind area) => new() { kind = MapObjectKind.Area, area = area, size = area == AreaKind.Ladder ? new Vector3(1, 4.5f, .2f) : new Vector3(4, 1, 4) };

        static MapObject NewLamp(LampShape light)
        {
            var lamp = new MapObject { kind = MapObjectKind.Light, light = light, color = new Color32(255, 214, 150, 255), nightOnly = true };
            if (light == LampShape.Cone) (lamp.rotation, lamp.range, lamp.strength) = (Downwards, 15, 3);
            return lamp;
        }

        static string IconOf(AreaKind area) => area switch
        {
            AreaKind.Players => "Stand",
            AreaKind.Zombies => "Zombie",
            AreaKind.Items => "Backpack",
            AreaKind.Supplies => "Chest",
            _ => "Ladder"
        };

        void Add(string group, MapObject template, string icon = null, Color color = default)
        {
            var tile = new Tile { template = template, group = group, name = PieceNames.Of(template, workspace.Catalog) };
            tile.button = new Button(() => Use(tile)) { focusable = false }.With("ed-tile");
            tile.picture = new VisualElement { pickingMode = PickingMode.Ignore }.With("ed-tile-picture").AddTo(tile.button);
            tile.button.Add(UiKit.Text(tile.name, "ed-tile-name"));
            if (icon != null)
            {
                tile.picture.style.backgroundImage = UiIcons.Load(icon);
                tile.picture.style.unityBackgroundImageTintColor = color;
                tile.picture.AddToClassList("ed-tile-icon");
            }
            tiles.Add(tile);
        }

        void Use(Tile tile)
        {
            if (workspace.Placing is { } placing && IsFor(tile, placing.Template))
            {
                workspace.Select();
                return;
            }
            var template = tile.template.Copy();
            if (template.kind == MapObjectKind.Block && lastBlock != null) (template.color, template.surface) = (lastBlock.color, lastBlock.surface);
            workspace.Place(template);
        }

        static bool IsFor(Tile tile, MapObject other) =>
            tile.template.kind == other.kind && tile.template.piece == other.piece && tile.template.shape == other.shape && tile.template.area == other.area &&
            tile.template.light == other.light;

        void RememberBlock(IReadOnlyList<MapDocument.Change> changes)
        {
            foreach (var change in changes)
                if (change.after is { kind: MapObjectKind.Block } block && changes.Count == 1) lastBlock = block;
        }

        void MarkActive()
        {
            var placed = workspace.Placing?.Template;
            foreach (var tile in tiles) tile.button.Mark(placed != null && IsFor(tile, placed));
        }

        void Refresh()
        {
            list.Clear();
            foreach (var tile in tiles)
                if (filter.Length > 0 ? tile.name.Contains(filter, StringComparison.CurrentCultureIgnoreCase) : tile.group == group) list.Add(tile.button);
            foreach (var (name, tab) in tabButtons) tab.Mark(filter.Length == 0 && name == group);
        }

        /// <summary>Draws the pictures that are visible for the first time, a few in every frame.</summary>
        public void Update()
        {
            if (!PhotoStudio.IsAvailable) return;
            var left = PicturesPerFrame;
            foreach (var tile in tiles)
            {
                if (left == 0) return;
                if (tile.drawing != null || tile.button.parent == null || tile.template.kind is MapObjectKind.Area or MapObjectKind.Light) continue;
                Draw(tile);
                left--;
            }
        }

        void Draw(Tile tile)
        {
            studio ??= new PhotoStudio(PictureWidth, PictureHeight);
            tile.drawing = new Texture2D(PictureWidth, PictureHeight, TextureFormat.RGBA32, false) { hideFlags = HideFlags.DontSave };
            var isPiece = tile.template.kind == MapObjectKind.Piece;
            var source = isPiece ? workspace.Catalog.Find(tile.template.piece).Prefab : workspace.View.CreateGhost(tile.template);
            studio.Shoot(source, _ => view, 1.06f, tile.drawing);
            if (!isPiece)
            {
                source.SetActive(false);
                Object.Destroy(source);
            }
            tile.drawing.Apply(false, true);
            tile.picture.style.backgroundImage = tile.drawing;
        }
    }
}
