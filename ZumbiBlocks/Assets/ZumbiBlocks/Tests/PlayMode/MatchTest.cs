using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Maps;
using ZumbiBlocks.Mods;
using MouseButton = UnityEngine.InputSystem.LowLevel.MouseButton;

namespace ZumbiBlocks.Tests
{
    /// <summary>Base of the tests that need a running match. Each test plays its own solo match with a temporary profile.</summary>
    public abstract class MatchTest
    {
        const float FrameTime = 1f / 60;

        string profile, maps, usedMaps;
        float volume;
        IOnlineService online;
        IModSource[] sources;
        Keyboard keyboard;
        Mouse mouse;

        protected static PlayerAvatar Player => PlayerAvatar.Local;
        protected static ItemCatalog Items => GameContent.Active.Items;

        [UnitySetUp]
        public IEnumerator StartMatch()
        {
            profile = Path.Combine(Application.temporaryCachePath, Guid.NewGuid() + ".json");
            ProfileStore.UseFile(profile);
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
#if UNITY_EDITOR
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
#endif
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            // Game time does not depend on the speed of the machine.
            Time.captureDeltaTime = FrameTime;
            // The mods and maps of this computer have no part in the tests.
            usedMaps = MapLibrary.Folder;
            MapLibrary.Folder = maps = Path.Combine(Application.temporaryCachePath, "Maps-" + Guid.NewGuid().ToString("N"));
            sources = ModLibrary.Sources.ToArray();
            ModLibrary.Sources.Clear();
            ModLibrary.Reload();
            // Tests never use the internet.
            online = GameSession.Online;
            GameSession.Online = null;
            GameSession.Instance.ResetBrowser();
            volume = AudioListener.volume;
            AudioListener.volume = 0;
            UnityEngine.Random.InitState(1);
            Assert.IsTrue(GameSession.Instance.StartSolo());
            yield return UntilLoaded(() => Player != null && Player.IsAlive, "the player to appear");
            yield return Seconds(.5f);
        }

        [UnityTearDown]
        public IEnumerator LeaveMatch()
        {
            GameSession.Instance.Leave();
            yield return UntilLoaded(() => GameSession.Instance.State == SessionState.Menu, "the menu");
            GameSession.Online = online;
            GameSession.Instance.ResetBrowser();
            Time.captureDeltaTime = 0;
            AudioListener.volume = volume;
            InputSystem.RemoveDevice(keyboard);
            InputSystem.RemoveDevice(mouse);
            ProfileStore.UseFile(null);
            File.Delete(profile);
            MapLibrary.Folder = usedMaps;
            if (Directory.Exists(maps)) Directory.Delete(maps, true);
            ModLibrary.Sources.Clear();
            ModLibrary.Sources.AddRange(sources);
            ModLibrary.Reload();
        }

        // ---------------------------------------------------------------- time

        protected static IEnumerator Until(Func<bool> condition, float seconds, string goal)
        {
            for (var frames = seconds / FrameTime; frames > 0; frames--)
            {
                if (condition()) yield break;
                yield return null;
            }
            Assert.Fail("Waited too long for " + goal);
        }

        /// <summary>Scenes load in real time, no matter how many frames pass meanwhile.</summary>
        static IEnumerator UntilLoaded(Func<bool> condition, string goal)
        {
            var limit = Time.realtimeSinceStartup + 30;
            while (!condition())
            {
                if (Time.realtimeSinceStartup > limit) Assert.Fail("Waited too long for " + goal);
                yield return null;
            }
        }

        protected static IEnumerator Seconds(float seconds)
        {
            for (var frames = seconds / FrameTime; frames > 0; frames--) yield return null;
        }

        // ---------------------------------------------------------------- interface

        /// <summary>Interface of the open scene. Tools of the editor may show their own over it.</summary>
        protected static VisualElement Screen => UnityEngine.Object.FindObjectsByType<UIDocument>()
            .First(document => document.gameObject.scene == SceneManager.GetActiveScene()).rootVisualElement;

        /// <summary>Loads the interface again, like Unity does when a step is undone in its editor.</summary>
        protected static void ReloadInterface(MonoBehaviour controller)
        {
            var document = controller.GetComponent<UIDocument>();
            var root = document.rootVisualElement;
            typeof(UIDocument).GetMethod("UnityEngine.UIElements.IPanelComponent.HandleLiveReload", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(document, null);
            Assert.AreNotSame(root, document.rootVisualElement, "The interface was not loaded again");
        }

        protected static bool IsShown(string text) => Screen.Query<Label>().ToList().Any(label => label.text.Contains(text));

        protected static IEnumerator Press(string key)
        {
            var text = Texts.Get(key);
            var button = Screen.Query<Button>().ToList().Find(candidate => candidate.text == text);
            Assert.IsNotNull(button, "There is no button " + text);
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = button;
                button.SendEvent(submit);
            }
            yield return null;
            yield return null;
        }

        /// <summary>Drags the pointer from the middle of an element to a place on the screen.</summary>
        protected static IEnumerator Drag(VisualElement from, Vector2 to)
        {
            Point(EventType.MouseDown, from, from.worldBound.center);
            yield return null;
            Point(EventType.MouseMove, from, (from.worldBound.center + to) / 2);
            Point(EventType.MouseMove, from, to);
            yield return null;
            Point(EventType.MouseUp, from, to);
            yield return null;
        }

        static void Point(EventType type, VisualElement target, Vector2 place)
        {
            var source = new Event { type = type, mousePosition = place };
            using EventBase pointer = type switch
            {
                EventType.MouseDown => PointerDownEvent.GetPooled(source),
                EventType.MouseUp => PointerUpEvent.GetPooled(source),
                _ => PointerMoveEvent.GetPooled(source)
            };
            pointer.target = target;
            target.SendEvent(pointer);
        }

        /// <summary>Leaves the match. The menu opens on its summary.</summary>
        protected static IEnumerator LeaveToMenu()
        {
            GameSession.Instance.Leave();
            yield return Until(() => GameSession.Instance.State == SessionState.Menu, 20, "the menu");
            yield return Seconds(.2f);
        }

        // ---------------------------------------------------------------- input

        protected void Hold(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));

        protected void HoldMouse(bool left = false, bool right = false, bool middle = false) => InputSystem.QueueStateEvent(mouse,
            new MouseState().WithButton(MouseButton.Left, left).WithButton(MouseButton.Right, right).WithButton(MouseButton.Middle, middle));

        protected IEnumerator Tap(Key key)
        {
            Hold(key);
            yield return null;
            yield return null;
            Hold();
            yield return null;
        }

        protected IEnumerator Click()
        {
            HoldMouse(true);
            yield return Seconds(.15f);
            HoldMouse();
            yield return null;
        }

        // ---------------------------------------------------------------- world

        /// <summary>The place of the city that is farthest from any obstacle at street level.</summary>
        protected static Vector3 OpenPlace()
        {
            var best = Vector3.zero;
            var widest = 0f;
            for (var x = -40; x <= 40; x += 4)
                for (var z = -90; z <= 90; z += 4)
                {
                    if (!NavMesh.SamplePosition(new Vector3(x, .5f, z), out var ground, .6f, NavMesh.AllAreas)) continue;
                    if (!NavMesh.FindClosestEdge(ground.position, out var edge, NavMesh.AllAreas) || edge.distance <= widest) continue;
                    widest = edge.distance;
                    best = ground.position;
                }
            Assert.Greater(widest, 3, "There is no open place in the city");
            return best;
        }

        protected static void Place(Vector3 position, float yaw = 0, float pitch = 0)
        {
            Player.Motor.Teleport(position);
            Player.transform.rotation = Quaternion.Euler(0, yaw, 0);
            Player.Look.Recoil(pitch - Player.Look.Pitch, 0);
        }

        protected static void Give(params string[] keys)
        {
            var loadout = new string[PlayerProfile.SlotCount];
            keys.CopyTo(loadout, 0);
            Player.Arms.Inventory.Load(loadout);
            Player.Arms.RefreshHeldItem();
            Player.Arms.Ready();
        }

        /// <summary>Creates a zombie that already left the ground.</summary>
        protected static IEnumerator SpawnZombie(Vector3 position, Action<ZombieAgent> result)
        {
            var known = ZombieDirector.Instance.Zombies.Count;
            for (var attempt = 0; attempt < 20 && !ZombieDirector.Instance.Spawn(1); attempt++) yield return null;
            Assert.AreEqual(known + 1, ZombieDirector.Instance.Zombies.Count, "No zombie was created");
            var zombie = ZombieDirector.Instance.Zombies[known];
            yield return Until(() => !zombie.IsRising, 10, "the zombie to rise");
            Assert.IsTrue(zombie.GetComponent<NavMeshAgent>().Warp(position));
            zombie.standing = zombie.transform.position;
            result(zombie);
        }
    }
}
