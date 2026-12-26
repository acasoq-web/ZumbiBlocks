using System;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.UI
{
    /// <summary>
    /// The map editor of the game. Connects the windows, the mouse and the keyboard with the open map. Players make maps with
    /// it that are saved as mods, without any other program.
    /// </summary>
    public class MapEditorController : MonoBehaviour
    {
        const float MessageTime = 4, WalkableDelay = .4f;
        const int LeftButton = 0, RightButton = 1, MiddleButton = 2;
        static readonly Pose startView = new(new Vector3(0, 22, -38), Quaternion.Euler(30, 0, 0));

        [SerializeField] internal UIDocument document;
        [SerializeField] internal Camera view;
        [SerializeField] internal Light sun;
        [SerializeField] internal Material skyMaterial, behindMaterial, frontMaterial;

        VisualElement root, panelRoot, stage, frame;
        Label hint, message;
        EditorBar bar;
        PiecePanel pieces;
        InspectorPanel inspector;
        EditorWindow window;
        EditorMarks marks;
        WalkableGround walkable;
        Material sky;
        Vector2 mouse, lookStart;
        bool isPressed, isPanning, isOver, quits;
        float messageEnd, walkableTime = -1;

        internal MapWorkspace Workspace { get; private set; }
        internal bool ShowsMarks { get; private set; } = true;
        internal bool ShowsWalkable { get; private set; }
        internal bool ShowsNight { get; private set; }

        MapDocument Document => Workspace.Document;

        /// <summary>Opens a map in the editor.</summary>
        /// <param name="file">File of the map, or null for a map that has none yet.</param>
        internal static void Open(MapData map, string file)
        {
            MapDocument.Open = new MapDocument(map, file);
            SceneManager.LoadScene(GameSession.EditorScene);
        }

        // ---------------------------------------------------------------- scene

        void Start()
        {
            MapDocument.Open ??= new MapDocument(MapDocument.NewMap(Texts.Get("maps.newname")), null);
            sky = new Material(skyMaterial);
            RenderSettings.skybox = sky;
            marks = new EditorMarks(view, behindMaterial, frontMaterial);
            Workspace = new MapWorkspace(MapDocument.Open, GameContent.Active.Pieces, view, behindMaterial) { MouseRay = () => view.ScreenPointToRay(mouse) };
            Workspace.Camera.Pose = Document.View ?? startView;
            walkable = new WalkableGround(Workspace.View.World);
            Document.StateChanged += OnStateChanged;
            Workspace.ToolChanged += Refresh;
            Workspace.Said += Say;
            Application.wantsToQuit += OnWantsToQuit;
            Connect();
            if (GameSession.Instance.LastError.Length > 0)
            {
                Say(Texts.Get(GameSession.Instance.LastError));
                GameSession.Instance.DismissSummary();
            }
        }

        void OnEnable()
        {
            if (Workspace != null) Connect();
        }

        void OnDisable() => Disconnect();

        /// <summary>
        /// Fills the interface and listens to it. The document can replace all of its elements while the scene runs. It turns
        /// this component off before that and on again afterwards.
        /// </summary>
        void Connect()
        {
            root = document.rootVisualElement.Q("editor");
            stage = root.Q("stage");
            frame = root.Q("frame");
            hint = root.Q<Label>("hint");
            message = root.Q<Label>("message");
            window = new EditorWindow(root.Q("window"));
            bar = new EditorBar(root.Q("bar"), this);
            pieces = new PiecePanel(root.Q("pieces"), Workspace);
            inspector = new InspectorPanel(root.Q("inspector"), Workspace);
            stage.RegisterCallback<PointerDownEvent>(OnPointerDown);
            stage.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            stage.RegisterCallback<PointerUpEvent>(OnPointerUp);
            stage.RegisterCallback<PointerEnterEvent>(_ => isOver = true);
            stage.RegisterCallback<PointerLeaveEvent>(_ => LeaveStage());
            stage.RegisterCallback<PointerCaptureOutEvent>(_ => isPressed = false);
            stage.RegisterCallback<WheelEvent>(OnWheel);
            // While nothing has the focus, these events go to the panel itself.
            panelRoot = root.panel.visualTree;
            panelRoot.RegisterCallback<NavigationMoveEvent>(KeepFocus, TrickleDown.TrickleDown);
            Refresh();
            ShowTime();
        }

        void Disconnect()
        {
            if (panelRoot == null) return;
            panelRoot.UnregisterCallback<NavigationMoveEvent>(KeepFocus, TrickleDown.TrickleDown);
            panelRoot = null;
            Workspace.Tool.Cancel();
            Workspace.Camera.Look(false);
            isPressed = isPanning = isOver = false;
            pieces.Dispose();
            inspector.Dispose();
        }

        void OnDestroy()
        {
            Application.wantsToQuit -= OnWantsToQuit;
            if (Workspace == null) return;
            Document.StateChanged -= OnStateChanged;
            walkable.Dispose();
            Workspace.Dispose();
            marks.Dispose();
            Destroy(sky);
        }

        void Update()
        {
            var isTyping = IsTextField(root.focusController.focusedElement as VisualElement);
            var isFree = !window.IsOpen && !isTyping;
            var keys = Keyboard.current;
            if (keys != null) ReadKeys(keys, isTyping);
            FollowLook();
            Workspace.Camera.Update(isFree, isPanning);
            Workspace.Snap.IsPaused = keys != null && keys.altKey.isPressed;
            if (isOver && !isPressed && !window.IsOpen && !Workspace.Camera.IsLooking) Workspace.Tool.Hover(Mouse());
            pieces.Update();
            inspector.Update();
            ShowFrame();
            if (walkableTime >= 0 && Time.unscaledTime >= walkableTime) FindWalkable();
            message.SetVisible(Time.unscaledTime < messageEnd);
        }

        /// <summary>The keys that fly and move objects would also jump between the buttons. Only the tab key does that, between text fields.</summary>
        void KeepFocus(NavigationMoveEvent move)
        {
            if (move.direction is NavigationMoveEvent.Direction.Next or NavigationMoveEvent.Direction.Previous && IsTextField(move.target as VisualElement)) return;
            move.StopPropagation();
            panelRoot.focusController.IgnoreEvent(move);
        }

        static bool IsTextField(VisualElement focused)
        {
            for (; focused != null; focused = focused.parent)
                if (focused.ClassListContains(TextField.ussClassName) || focused.ClassListContains(FloatField.ussClassName)) return true;
            return false;
        }

        void LateUpdate()
        {
            DayNightCycle.TurnSun(sun, view);
            Workspace.Draw(marks);
            if (ShowsWalkable) walkable.Draw(marks);
        }

        void OnStateChanged()
        {
            Refresh();
            ShowTime();
            if (ShowsWalkable) walkableTime = Time.unscaledTime + WalkableDelay;
        }

        void Refresh()
        {
            bar.Refresh();
            hint.text = Texts.Get(Workspace.Tool.Hint);
        }

        internal void Say(string text)
        {
            message.text = text;
            messageEnd = Time.unscaledTime + MessageTime;
        }

        void ShowTime()
        {
            const float hours = 24;
            var match = GameContent.Active.Match;
            DayNightCycle.Show(ShowsNight ? 0 : match.daylight.Evaluate(Document.Hour >= 0 ? Document.Hour / hours : match.startTime), sun, sky);
        }

        // ---------------------------------------------------------------- mouse

        MouseState Mouse()
        {
            var keys = Keyboard.current;
            return new MouseState(mouse, view.ScreenPointToRay(mouse), keys != null && (keys.shiftKey.isPressed || keys.ctrlKey.isPressed));
        }

        /// <summary>Remembers the position of the mouse in pixels of the screen.</summary>
        void Follow(Vector2 position) => mouse = new Vector2(position.x / stage.layout.width * view.pixelWidth, (1 - position.y / stage.layout.height) * view.pixelHeight);

        void OnPointerDown(PointerDownEvent press)
        {
            // Leaves a text field, which takes over its value.
            root.focusController.focusedElement?.Blur();
            Follow(press.localPosition);
            if (press.button == RightButton && !isPressed)
            {
                lookStart = UnityEngine.InputSystem.Mouse.current?.position.ReadValue() ?? Vector2.zero;
                Workspace.Tool.Leave();
                Workspace.Camera.Look(true);
            }
            else if (press.button == MiddleButton) isPanning = true;
            else if (press.button == LeftButton && !Workspace.Camera.IsLooking)
            {
                isPressed = true;
                stage.CapturePointer(press.pointerId);
                Workspace.Tool.Press(Mouse());
            }
        }

        void OnPointerMove(PointerMoveEvent move)
        {
            if (Workspace.Camera.IsLooking) return;
            Follow(move.localPosition);
            if (isPressed) Workspace.Tool.Drag(Mouse());
        }

        void OnPointerUp(PointerUpEvent release)
        {
            if (release.button != LeftButton || !isPressed) return;
            Follow(release.localPosition);
            Workspace.Tool.Release(Mouse());
            isPressed = false;
            stage.ReleasePointer(release.pointerId);
        }

        void OnWheel(WheelEvent turn)
        {
            var steps = turn.delta.y < 0 ? 1 : -1;
            if (!Workspace.Tool.Wheel(steps)) Workspace.Camera.Wheel(steps, view.ScreenPointToRay(mouse));
        }

        void LeaveStage()
        {
            isOver = false;
            if (!isPressed) Workspace.Tool.Leave();
        }

        /// <summary>The cursor is hidden while the view turns, so the buttons are read from the device.</summary>
        void FollowLook()
        {
            var device = UnityEngine.InputSystem.Mouse.current;
            if (device == null) return;
            if (isPanning && !device.middleButton.isPressed) isPanning = false;
            if (!Workspace.Camera.IsLooking || device.rightButton.isPressed) return;
            Workspace.Camera.Look(false);
            // Locking the cursor moved it to the centre.
            device.WarpCursorPosition(lookStart);
        }

        void ShowFrame()
        {
            var shown = (Workspace.Tool as SelectTool)?.Frame;
            frame.SetVisible(shown != null);
            if (shown is not { } area) return;
            var scale = stage.layout.height / view.pixelHeight;
            (frame.style.left, frame.style.width) = (area.x * scale, area.width * scale);
            (frame.style.bottom, frame.style.height) = (area.y * scale, area.height * scale);
        }

        // ---------------------------------------------------------------- keyboard

        /// <summary>Letters are read from the layout of the keyboard, so the usual commands are where they are expected.</summary>
        static bool Letter(Keyboard keys, string letter) => keys.FindKeyOnCurrentKeyboardLayout(letter) is { wasPressedThisFrame: true };

        void ReadKeys(Keyboard keys, bool isTyping)
        {
            if (keys.escapeKey.wasPressedThisFrame)
            {
                if (window.IsOpen) window.Close();
                else if (!isTyping && !Workspace.Cancel()) Exit();
                return;
            }
            if (window.IsOpen || isTyping) return;
            if (keys.ctrlKey.isPressed || keys.leftCommandKey.isPressed)
            {
                if (Letter(keys, "z"))
                {
                    if (keys.shiftKey.isPressed) Workspace.Redo();
                    else Workspace.Undo();
                }
                else if (Letter(keys, "y")) Workspace.Redo();
                else if (Letter(keys, "c")) Workspace.Copy();
                else if (Letter(keys, "x"))
                {
                    Workspace.Copy();
                    Workspace.Delete();
                }
                else if (Letter(keys, "v")) Workspace.Paste();
                else if (Letter(keys, "d")) Workspace.Duplicate();
                else if (Letter(keys, "a")) Workspace.SelectAll();
                else if (Letter(keys, "s")) Save();
                return;
            }
            if (keys.f1Key.wasPressedThisFrame) OpenHelp();
            else if (keys.f5Key.wasPressedThisFrame) Play();
            else if (keys.deleteKey.wasPressedThisFrame || keys.backspaceKey.wasPressedThisFrame) Workspace.Delete();
            else if (keys.digit1Key.wasPressedThisFrame) Workspace.UseHandles(HandleMode.Move);
            else if (keys.digit2Key.wasPressedThisFrame) Workspace.UseHandles(HandleMode.Turn);
            else if (keys.digit3Key.wasPressedThisFrame) Workspace.UseHandles(HandleMode.Size);
            else if (Letter(keys, "r")) Workspace.Turn(keys.shiftKey.isPressed ? -1 : 1);
            else if (Letter(keys, "f")) Workspace.Focus();
            else if (Letter(keys, "g")) Workspace.DropToGround();
            else if (keys.leftArrowKey.wasPressedThisFrame) Workspace.Nudge(-1, 0, 0);
            else if (keys.rightArrowKey.wasPressedThisFrame) Workspace.Nudge(1, 0, 0);
            else if (keys.upArrowKey.wasPressedThisFrame) Workspace.Nudge(0, 1, 0);
            else if (keys.downArrowKey.wasPressedThisFrame) Workspace.Nudge(0, -1, 0);
            else if (keys.pageUpKey.wasPressedThisFrame) Workspace.Nudge(0, 0, 1);
            else if (keys.pageDownKey.wasPressedThisFrame) Workspace.Nudge(0, 0, -1);
        }

        // ---------------------------------------------------------------- views

        internal void ShowGrid(bool visible)
        {
            Workspace.ShowsGrid = visible;
            bar.Refresh();
        }

        internal void ShowMarks(bool visible)
        {
            ShowsMarks = visible;
            Workspace.View.ShowMarks(visible);
            bar.Refresh();
        }

        internal void ShowNight(bool visible)
        {
            ShowsNight = visible;
            ShowTime();
            bar.Refresh();
        }

        internal void ShowWalkable(bool visible)
        {
            ShowsWalkable = visible;
            if (visible) FindWalkable();
            bar.Refresh();
        }

        void FindWalkable()
        {
            walkableTime = -1;
            walkable.Find();
        }

        // ---------------------------------------------------------------- commands

        internal void OpenSettings() => window.ShowSettings(Document);
        internal void OpenHelp() => window.ShowHelp();

        internal bool Save()
        {
            try
            {
                Document.Save();
                if (MapPicture.Take(view) is { } picture) MapLibrary.SavePicture(Document.File, picture);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                window.ShowError(error.Message);
                return false;
            }
            Say(Texts.Get("editor.saved"));
            return true;
        }

        internal void Check()
        {
            FindWalkable();
            window.ShowCheck(MapCheck.Run(Document), Find, null);
        }

        void Find(int[] ids)
        {
            Workspace.Select();
            Workspace.Selection.Set(ids);
            Workspace.Focus();
        }

        /// <summary>Tries the map in a match. Afterwards the editor continues where it was.</summary>
        internal void Play()
        {
            Workspace.Tool.Cancel();
            FindWalkable();
            var problems = MapCheck.Run(Document);
            if (problems.Count > 0) window.ShowCheck(problems, Find, StartTest);
            else StartTest();
        }

        void StartTest()
        {
            window.Close();
            Document.View = Workspace.Camera.Pose;
            GameSession.Instance.StartTest(Document.ToMap());
        }

        internal void Exit()
        {
            quits = false;
            Workspace.Tool.Cancel();
            if (Document.IsChanged) window.ShowQuestion(() => Leave(true), () => Leave(false));
            else Leave(false);
        }

        void Leave(bool saves)
        {
            if (saves && !Save()) return;
            if (quits)
            {
                Application.wantsToQuit -= OnWantsToQuit;
                Application.Quit();
                return;
            }
            Document.StateChanged -= OnStateChanged;
            SceneManager.LoadScene(GameSession.MenuScene);
            MapDocument.Open = null;
        }

        /// <summary>Closing the game must not lose the map.</summary>
        bool OnWantsToQuit()
        {
            if (!Document.IsChanged) return true;
            Exit();
            quits = true;
            return false;
        }
    }
}
