using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UIElements;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.ModMenu
{
    /// <summary>Texts and lines drawn over the game: numbers of the match, zombies, hit areas and the check of the sights.</summary>
    class ModOverlay
    {
        const float DamageTime = 1.2f, InfoInterval = .25f;

        /// <summary>Corners of a box that are joined by its edges.</summary>
        static readonly (int, int)[] edges = { (0, 1), (1, 3), (3, 2), (2, 0), (4, 5), (5, 7), (7, 6), (6, 4), (0, 4), (1, 5), (2, 6), (3, 7) };

        class Hit
        {
            public Vector3 place;
            public string text;
            public float age;
        }

        readonly ModMenuRoot owner;
        readonly ModSettings settings;
        readonly VisualElement canvas = new() { pickingMode = PickingMode.Ignore };
        readonly Label info = new() { pickingMode = PickingMode.Ignore }, active = new() { pickingMode = PickingMode.Ignore };
        readonly List<Label> labels = new();
        readonly List<(Vector2 from, Vector2 to, Color color)> lines = new();
        readonly List<Hit> hits = new();
        readonly Dictionary<ZombieAgent, float> healths = new();
        readonly List<ZombieAgent> gone = new();
        readonly Vector3[] corners = new Vector3[8];
        readonly StringBuilder text = new();
        Camera camera;
        int usedLabels, frames;
        float infoTime, slowest;

        public ModOverlay(ModMenuRoot owner, VisualElement root)
        {
            this.owner = owner;
            settings = owner.Settings;
            canvas.AddToClassList("mod-canvas");
            canvas.generateVisualContent += Draw;
            info.AddToClassList("mod-info");
            active.AddToClassList("mod-active");
            root.Add(canvas);
            root.Add(info);
            root.Add(active);
        }

        public void Update()
        {
            camera = GameCamera.Current;
            usedLabels = 0;
            lines.Clear();
            if (camera != null)
            {
                UpdateZombies();
                UpdateHits();
                if (settings.sightCheck) CheckSights();
            }
            for (var i = usedLabels; i < labels.Count; i++) labels[i].style.display = DisplayStyle.None;
            canvas.MarkDirtyRepaint();
            UpdateInfo();
            ShowActive();
        }

        // ---------------------------------------------------------------- zombies

        void UpdateZombies()
        {
            if (ZombieDirector.Instance == null)
            {
                healths.Clear();
                return;
            }
            foreach (var zombie in ZombieDirector.Instance.Zombies)
            {
                MeasureDamage(zombie);
                var head = zombie.transform.position + Vector3.up * 2.3f;
                if (settings.zombieLabels)
                    Write(head, $"{ModTexts.Get(StateText(zombie.State))}{(settings.immortalZombies ? "" : $"  {zombie.Health:0}")}\n{Vector3.Distance(head, camera.transform.position):0.0} m", Color.white);
                if (settings.paths) DrawPath(zombie);
                if (!settings.hitboxes) continue;
                foreach (var box in zombie.GetComponentsInChildren<Hitbox>())
                    if (box.TryGetComponent<Collider>(out var area)) DrawArea(area, box.IsHead ? Color.red : Color.yellow);
            }
            // A zombie that left the list since the last frame was killed or removed.
            foreach (var zombie in healths.Keys)
                if (zombie == null || !zombie.IsSpawned) gone.Add(zombie);
            foreach (var zombie in gone)
            {
                if (settings.damageNumbers && zombie != null) hits.Add(new Hit { place = zombie.transform.position + Vector3.up * 2, text = ModTexts.Get("zombie.dead") });
                healths.Remove(zombie);
            }
            gone.Clear();
        }

        void MeasureDamage(ZombieAgent zombie)
        {
            if (healths.TryGetValue(zombie, out var before) && before - zombie.Health is var damage and > .05f && settings.damageNumbers)
                hits.Add(new Hit { place = zombie.transform.position + Vector3.up * 2 + Random.insideUnitSphere * .3f, text = $"-{damage:0.#}" });
            if (settings.immortalZombies && PlayerMods.IsHost) zombie.Health = zombie.HeadHealth = ZombieMods.EndlessHealth;
            // Zombies that were endless a moment ago become normal again.
            else if (zombie.Health > ZombieMods.EndlessHealth / 2)
            {
                zombie.Health = zombie.Kind.tuning.HealthAt(settings.spawnWave);
                zombie.HeadHealth = zombie.Kind.tuning.HeadHealthAt(settings.spawnWave);
            }
            healths[zombie] = zombie.Health;
        }

        static string StateText(ZombieState state) => state switch
        {
            ZombieState.Rising => "zombie.rising", ZombieState.Idle => "zombie.idle", ZombieState.Looking => "zombie.looking",
            ZombieState.Chasing => "zombie.chasing", ZombieState.Attacking => "zombie.attacking", _ => "zombie.stunned"
        };

        void UpdateHits()
        {
            for (var i = hits.Count - 1; i >= 0; i--)
            {
                var hit = hits[i];
                hit.age += Time.unscaledDeltaTime;
                if (hit.age > DamageTime) hits.RemoveAt(i);
                else Write(hit.place + Vector3.up * (hit.age * .6f), hit.text, new Color(1, .85f, .1f, 1 - hit.age / DamageTime));
            }
        }

        void DrawPath(ZombieAgent zombie)
        {
            var agent = zombie.GetComponent<NavMeshAgent>();
            if (!agent.enabled || !agent.hasPath) return;
            var path = agent.path.corners;
            for (var i = 1; i < path.Length; i++) Line(path[i - 1] + Vector3.up * .1f, path[i] + Vector3.up * .1f, Color.cyan);
        }

        void DrawArea(Collider area, Color color)
        {
            var (centre, size) = area switch
            {
                BoxCollider box => (box.center, box.size),
                SphereCollider sphere => (sphere.center, Vector3.one * (sphere.radius * 2)),
                CapsuleCollider capsule => (capsule.center, CapsuleSize(capsule)),
                _ => (Vector3.zero, Vector3.zero)
            };
            for (var i = 0; i < 8; i++)
                corners[i] = area.transform.TransformPoint(centre + Vector3.Scale(size, new Vector3((i & 1) - .5f, (i >> 1 & 1) - .5f, (i >> 2) - .5f)));
            foreach (var (from, to) in edges) Line(corners[from], corners[to], color);
        }

        static Vector3 CapsuleSize(CapsuleCollider capsule)
        {
            var size = Vector3.one * (capsule.radius * 2);
            size[capsule.direction] = capsule.height;
            return size;
        }

        // ---------------------------------------------------------------- sights

        /// <summary>Green lines cross in the middle of the screen. The red mark is where the sights of the weapon point.</summary>
        void CheckSights()
        {
            var size = canvas.layout.size;
            var middle = size / 2;
            lines.Add((middle - Vector2.right * 60, middle + Vector2.right * 60, Color.green));
            lines.Add((middle - Vector2.up * 60, middle + Vector2.up * 60, Color.green));
            var player = PlayerMods.Alive;
            if (player == null) return;
            var parts = player.Rig.HandRight.GetComponentsInChildren<Transform>();
            var near = parts.FirstOrDefault(part => part.name.EndsWith("_SightAnchor"));
            var far = parts.FirstOrDefault(part => part.name.EndsWith("_SightFront"));
            if (near == null || far == null || !Project(near.position + (far.position - near.position).normalized * 50, out var mark)) return;
            lines.Add((mark + new Vector2(-8, -8), mark + new Vector2(8, 8), Color.red));
            lines.Add((mark + new Vector2(-8, 8), mark + new Vector2(8, -8), Color.red));
        }

        // ---------------------------------------------------------------- texts

        void UpdateInfo()
        {
            info.style.display = settings.showInfo ? DisplayStyle.Flex : DisplayStyle.None;
            frames++;
            slowest = Mathf.Max(slowest, Time.unscaledDeltaTime);
            infoTime += Time.unscaledDeltaTime;
            if (infoTime < InfoInterval) return;
            if (settings.showInfo) info.text = Describe();
            infoTime = slowest = 0;
            frames = 0;
        }

        string Describe()
        {
            text.Clear();
            void AddLine(string key, params object[] values) => text.Append(ModTexts.Get(key, values)).Append('\n');
            AddLine("info.frames", frames / infoTime, infoTime / frames * 1000, slowest * 1000);
            AddLine("info.memory", UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576);
            if (ZombieDirector.Instance != null) AddLine("info.counts", ZombieDirector.Instance.Zombies.Count, GroundLabels.All.Count);
            if (PlayerAvatar.Local is not { } player) return text.ToString();
            var place = player.transform.position;
            AddLine("info.position", place.x, place.y, place.z);
            AddLine("info.body", player.Motor.Velocity.magnitude, player.Motor.Stamina, player.Health);
            AddLine("info.senses", player.Noise, player.Exposure * 100, player.ExposureBack * 100);
            AddLine("info.time", owner.Match.TimeOfDay * 24, Time.timeScale);
            text.Append(owner.Weapons.Describe());
            return text.ToString();
        }

        /// <summary>A short reminder of what is switched on.</summary>
        void ShowActive()
        {
            text.Clear();
            void Add(bool on, string key)
            {
                if (on) text.Append(text.Length > 0 ? "  ·  " : "").Append(ModTexts.Get(key, settings.timeScale));
            }
            Add(settings.godMode, "active.life");
            Add(settings.endlessMagazine, "active.ammo");
            Add(settings.fly, "active.fly");
            Add(settings.freezeZombies, "active.freeze");
            Add(settings.ignorePlayers, "active.ignore");
            Add(settings.immortalZombies, "active.immortal");
            Add(settings.pauseWaves, "active.waves");
            Add(settings.pausedTime, "active.stopped");
            Add(!settings.pausedTime && settings.timeScale != 1, "active.speed");
            var line = text.ToString();
            if (active.text != line) active.text = line;
            active.style.display = settings.hideHud ? DisplayStyle.None : DisplayStyle.Flex;
        }

        void Write(Vector3 place, string content, Color color)
        {
            if (!Project(place, out var point)) return;
            if (usedLabels == labels.Count)
            {
                var created = new Label { pickingMode = PickingMode.Ignore };
                created.AddToClassList("mod-label");
                labels.Add(created);
                canvas.Add(created);
            }
            var label = labels[usedLabels++];
            label.style.display = DisplayStyle.Flex;
            label.text = content;
            label.style.color = color;
            label.style.left = point.x;
            label.style.top = point.y;
        }

        // ---------------------------------------------------------------- drawing

        bool Project(Vector3 place, out Vector2 point)
        {
            var view = camera.WorldToViewportPoint(place);
            point = new Vector2(view.x, 1 - view.y) * canvas.layout.size;
            return view.z > camera.nearClipPlane;
        }

        void Line(Vector3 from, Vector3 to, Color color)
        {
            if (Project(from, out var a) && Project(to, out var b)) lines.Add((a, b, color));
        }

        void Draw(MeshGenerationContext context)
        {
            if (lines.Count == 0) return;
            var painter = context.painter2D;
            painter.lineWidth = 1.5f;
            // Lines of one colour are one drawing.
            foreach (var group in lines.GroupBy(line => line.color))
            {
                painter.strokeColor = group.Key;
                painter.BeginPath();
                foreach (var (from, to, _) in group)
                {
                    painter.MoveTo(from);
                    painter.LineTo(to);
                }
                painter.Stroke();
            }
        }
    }
}
