using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Maps;
using ZumbiBlocks.Mods;
using ZumbiBlocks.UI;

namespace ZumbiBlocks.Tests
{
    /// <summary>Own maps in a match, and the editor that makes them.</summary>
    public class MapPlayTests : MatchTest
    {
        static GameSession Session => GameSession.Instance;
        static MapEditorController Editor => UnityEngine.Object.FindAnyObjectByType<MapEditorController>();

        [TearDown]
        public void CloseDocument() => MapDocument.Open = null;

        static IEnumerator OpenEditor(MapData map)
        {
            yield return LeaveToMenu();
            MapEditorController.Open(map, null);
            yield return Until(() => Editor != null && Editor.Workspace != null, 20, "the editor");
            yield return null;
        }

        static MapWorkspace Workspace => Editor.Workspace;

        static MouseState MouseAt(Vector3 point)
        {
            var camera = Workspace.Camera.Camera;
            var position = (Vector2)camera.WorldToScreenPoint(point);
            return new MouseState(position, camera.ScreenPointToRay(position), false);
        }

        static void AssertClose(Vector3 expected, Vector3 value) => Assert.Less((expected - value).magnitude, .001f, $"{expected} and {value}");

        // ---------------------------------------------------------------- match

        [UnityTest]
        public IEnumerator OwnMapIsPlayed()
        {
            yield return LeaveToMenu();
            var map = MapDocument.NewMap("Field");
            map.hour = 0;
            map.hourStays = true;
            map.objects.Add(new MapObject { kind = MapObjectKind.Block, shape = BlockShape.Box, position = new Vector3(20, 1, 0), size = new Vector3(2, 2, 2), surface = SurfaceKind.Metal });
            MapLibrary.Create(map);
            MapLibrary.Reload();
            var info = MapLibrary.Find("field");
            Assert.IsTrue(info.CanChange && info.IsPlayable);

            Assert.IsTrue(Session.StartSolo(info));
            Assert.IsEmpty(ModLibrary.Required, "The map is sent to the others, nobody has to install it");
            yield return Until(() => Player != null && Player.IsAlive, 20, "the player");
            Assert.AreEqual(GameSession.MapScene, SceneManager.GetActiveScene().name);
            Assert.AreEqual(0, DayNightCycle.Instance.TimeOfDay, .001f);
            yield return Until(() => Player.Motor.IsGrounded, 3, "the player to land");
            Assert.AreEqual(0, Player.transform.position.y, .1f);
            Assert.IsTrue(Physics.Raycast(new Vector3(20, 5, 0), Vector3.down, out var hit, 10, GameLayers.WorldMask));
            Assert.AreEqual(SurfaceKind.Metal, Surface.KindOf(hit));

            // Zombies find their way on the new ground.
            ZombieAgent zombie = null;
            yield return SpawnZombie(new Vector3(0, 0, 15), result => zombie = result);
            zombie.transform.rotation = Quaternion.LookRotation(Player.transform.position - zombie.transform.position);
            yield return Until(() => zombie.State == ZombieState.Chasing, 5, "the chase");
            var before = Vector3.Distance(zombie.transform.position, Player.transform.position);
            yield return Seconds(3);
            Assert.Less(Vector3.Distance(zombie.transform.position, Player.transform.position), before - 1);

            // Nobody falls forever.
            var life = Player.Health;
            Player.Motor.Teleport(new Vector3(120, 0, 0));
            yield return Until(() => Player.transform.position.y < -10, 5, "the fall");
            yield return Until(() => Player.transform.position.y > -5, 10, "the way back");
            yield return Seconds(.2f);
            Assert.LessOrEqual(Player.Health, life);

            yield return LeaveToMenu();
            Assert.IsNull(Session.Map);
        }

        // ---------------------------------------------------------------- editor

        [UnityTest]
        public IEnumerator ObjectsArePlacedAndTried()
        {
            yield return OpenEditor(MapDocument.NewMap("Yard"));
            var document = Workspace.Document;
            var count = document.Objects.Count;

            Workspace.Place(new MapObject { piece = "House_Garage" });
            Workspace.Tool.Press(MouseAt(new Vector3(8.1f, 0, 6.2f)));
            Workspace.Tool.Release(MouseAt(new Vector3(8.1f, 0, 6.2f)));
            Assert.AreEqual(count + 1, document.Objects.Count);
            var house = document.Objects[Workspace.Selection.Ids.Single()];
            // It moved to the grid and its foundation went into the ground.
            AssertClose(new Vector3(8, -.15f, 6), house.position);

            Workspace.Place(new MapObject { kind = MapObjectKind.Block, size = new Vector3(1, 3, 1) });
            Workspace.Tool.Press(MouseAt(new Vector3(-10, 0, 0)));
            Workspace.Tool.Drag(MouseAt(new Vector3(-4, 0, 2)));
            Workspace.Tool.Release(MouseAt(new Vector3(-4, 0, 2)));
            var block = document.Objects[Workspace.Selection.Ids.Single()];
            AssertClose(new Vector3(6, 3, 2), block.size);
            AssertClose(new Vector3(-7, 1.5f, 1), block.position);

            Workspace.Select();
            Workspace.Tool.Press(MouseAt(new Vector3(-9.5f, 3, 1.5f)));
            Workspace.Tool.Drag(MouseAt(new Vector3(-9.5f, 3, 5.5f)));
            Workspace.Tool.Release(MouseAt(new Vector3(-9.5f, 3, 5.5f)));
            AssertClose(new Vector3(-7, 1.5f, 5), document.Objects[Workspace.Selection.Ids.Single()].position);
            Workspace.Undo();
            Assert.AreEqual(1, document.Objects[Workspace.Selection.Ids.Single()].position.z);

            // The match uses the map as it is in the editor, which waits for the end of it.
            Editor.Play();
            yield return Until(() => Player != null && Player.IsAlive, 20, "the player");
            Assert.IsTrue(Session.IsTest);
            Assert.IsTrue(Physics.Raycast(new Vector3(-7, 9, 1), Vector3.down, out var top, 10, GameLayers.WorldMask));
            Assert.AreEqual(3, top.point.y, .01f);
            Session.Leave();
            yield return Until(() => Session.State == SessionState.Menu && Editor != null && Editor.Workspace != null, 20, "the editor");
            Assert.AreSame(document, Workspace.Document);
            Assert.IsTrue(document.CanUndo);
            Assert.AreEqual(count + 2, document.Objects.Count);
        }

        [UnityTest]
        public IEnumerator KeysWorkWithoutAFocusedButton()
        {
            yield return OpenEditor(MapDocument.NewMap("Keys"));
            var start = Workspace.Camera.Pose.position;
            Hold(Key.W);
            yield return Seconds(.5f);
            Hold(Key.A);
            yield return Seconds(.3f);
            Hold();
            yield return null;
            Assert.Greater((Workspace.Camera.Pose.position - start).magnitude, .1f);
            Hold(Key.LeftCtrl, Key.A);
            yield return null;
            yield return null;
            Hold();
            yield return null;
            Assert.AreEqual(Workspace.Document.Objects.Count, Workspace.Selection.Ids.Count());
            yield return Tap(Key.Delete);
            Assert.IsEmpty(Workspace.Document.Objects);
            Hold(Key.LeftCtrl, Key.Z);
            yield return null;
            yield return null;
            Hold();
            yield return null;
            Assert.IsNotEmpty(Workspace.Document.Objects);
        }

        [UnityTest]
        public IEnumerator InterfaceCanBeLoadedAgain()
        {
            ReloadInterface(UnityEngine.Object.FindAnyObjectByType<HudController>());
            yield return Seconds(.2f);
            yield return Tap(Key.I);
            yield return Seconds(.1f);
            Assert.IsTrue(IsShown(Texts.Get("hud.inventory")), "The match does not show its windows");

            yield return LeaveToMenu();
            yield return Press("menu.back");
            ReloadInterface(UnityEngine.Object.FindAnyObjectByType<MenuController>());
            yield return Press("menu.options");
            yield return Press("menu.back");

            yield return OpenEditor(MapDocument.NewMap("Again"));
            Workspace.SelectAll();
            Workspace.Delete();
            ReloadInterface(Editor);
            yield return Seconds(.1f);
            Hold(Key.LeftCtrl, Key.Z);
            yield return null;
            yield return null;
            Hold();
            yield return null;
            Assert.IsNotEmpty(Workspace.Document.Objects);
            Assert.IsTrue(IsShown(Workspace.Document.Name));
            yield return Tap(Key.F1);
            Assert.IsTrue(IsShown(Texts.Get("editor.do.undo")), "The editor does not show its windows");
        }

        [UnityTest]
        public IEnumerator PiecesOfARowMeet()
        {
            yield return OpenEditor(MapDocument.NewMap("Fences"));
            Workspace.Place(new MapObject { piece = "Fence_Low" });
            Workspace.Tool.Press(MouseAt(new Vector3(-6, 0, 5)));
            var first = Workspace.Selected.Single();
            var length = Workspace.View.BoxOf(first).size.x;
            Workspace.Tool.Press(MouseAt(first.position + new Vector3(length - .6f, 0, .4f)));
            var second = Workspace.Selected.Single();
            Assert.AreEqual(length, second.position.x - first.position.x, .01f);
            Assert.AreEqual(first.position.z, second.position.z, .01f);
        }

        [UnityTest]
        public IEnumerator HandlesChangeOneSide()
        {
            yield return OpenEditor(new MapData { objects = { new MapObject { kind = MapObjectKind.Block, position = Vector3.up, size = Vector3.one * 2 } } });
            Workspace.SelectAll();
            Workspace.Camera.Focus(new Bounds(Vector3.up, Vector3.one * 8));
            Workspace.UseHandles(HandleMode.Size);
            Assert.IsTrue(Workspace.Handles.TryGrab(MouseAt(new Vector3(1, 1, 0)).position));
            var result = Workspace.Handles.Pull(MouseAt(new Vector3(3, 1, 0)).position).Single();
            Workspace.Handles.Drop();
            AssertClose(new Vector3(4, 2, 2), result.size);
            AssertClose(new Vector3(1, 1, 0), result.position);

            Workspace.UseHandles(HandleMode.Turn);
            Workspace.Turn(1);
            Assert.AreEqual(45, Workspace.Selected.Single().rotation.y, .01f);
        }

        [UnityTest]
        public IEnumerator LampsCanBeCones()
        {
            yield return OpenEditor(MapDocument.NewMap("Lamps"));
            var lamp = new MapObject { kind = MapObjectKind.Light, position = Vector3.up * 3, range = 20 };
            var id = Workspace.Document.Add(new[] { lamp }).Single();
            Workspace.Selection.Set(id);
            Workspace.UseHandles(HandleMode.Turn);
            Workspace.Turn(1);
            Assert.AreEqual(0, Workspace.Selected.Single().rotation.y);
            Assert.AreEqual(LightType.Point, Workspace.View.Find(id).GetComponent<Light>().type);

            Workspace.Document.Edit(new[] { id }, state => (state.light, state.cone, state.softness) = (LampShape.Cone, 50, .5f));
            Workspace.Turn(1);
            var light = Workspace.View.Find(id).GetComponent<Light>();
            Assert.AreEqual((LightType.Spot, 50f, 25f, 20f), (light.type, light.spotAngle, light.innerSpotAngle, light.range));
            Assert.AreEqual(45, light.transform.eulerAngles.y, .01f);

            Workspace.Document.Edit(new[] { id }, state => state.effect = LampEffect.Pulse);
            light = Workspace.View.Find(id).GetComponent<Light>();
            var (least, most) = (float.MaxValue, 0f);
            for (var time = 0f; time < 3; time += Time.deltaTime)
            {
                (least, most) = (Mathf.Min(least, light.intensity), Mathf.Max(most, light.intensity));
                yield return null;
            }
            Assert.Less(least, most / 3);
            Assert.AreEqual(MapObject.DefaultStrength, most, .05f);
        }

        [UnityTest]
        public IEnumerator OnlyWaterKeepsTheDepth()
        {
            var pipeline = (UniversalRenderPipelineAsset)GraphicsSettings.currentRenderPipeline;
            yield return OpenEditor(MapDocument.NewMap("Lake"));
            Assert.IsFalse(pipeline.supportsCameraDepthTexture);
            var water = new MapObject { kind = MapObjectKind.Piece, piece = "Water", position = new Vector3(0, .2f, 0), size = Vector3.one };
            Workspace.Document.Add(new[] { water });
            yield return null;
            Assert.IsTrue(pipeline.supportsCameraDepthTexture);
            Workspace.Document.Undo();
            yield return null;
            Assert.IsFalse(pipeline.supportsCameraDepthTexture);
        }

        [UnityTest]
        public IEnumerator CheckFindsMistakes()
        {
            var map = MapDocument.NewMap("Holes");
            // One area hangs over nothing, another one stands on an island.
            map.objects.Add(new MapObject { kind = MapObjectKind.Area, area = AreaKind.Zombies, position = new Vector3(150, 0, 0), size = new Vector3(4, 1, 4) });
            map.objects.Add(new MapObject { kind = MapObjectKind.Block, position = new Vector3(0, -.5f, 120), size = new Vector3(20, 1, 20) });
            map.objects.Add(new MapObject { kind = MapObjectKind.Area, area = AreaKind.Zombies, position = new Vector3(0, 0, 120), size = new Vector3(4, 1, 4) });
            map.objects.Add(new MapObject { kind = MapObjectKind.Area, area = AreaKind.Players, position = new Vector3(50, 0, 0), size = new Vector3(4, 1, 4) });
            map.objects.RemoveAll(entry => entry.kind == MapObjectKind.Area && entry.area == AreaKind.Supplies);
            yield return OpenEditor(map);
            MapNavigation.Build(Workspace.View.World.gameObject);
            var problems = MapCheck.Run(Workspace.Document);
            CollectionAssert.AreEquivalent(new[] { "check.nosupplies", "check.playerfall", "check.zombieground", "check.unreachable" }, problems.Select(problem => problem.Key));
            Assert.IsFalse(problems.Any(problem => problem.IsFatal));
        }
    }
}
