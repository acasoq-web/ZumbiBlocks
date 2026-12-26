using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Maps;

namespace ZumbiBlocks.UI
{
    /// <summary>
    /// The map that is open in the editor. Every change of its objects goes through here, so it can be undone. The document
    /// stays open while the map is tried in a match.
    /// </summary>
    sealed class MapDocument
    {
        /// <summary>One object before and after a change. It does not exist where the value is null.</summary>
        public readonly struct Change
        {
            public readonly int id;
            public readonly MapObject before, after;

            public Change(int id, MapObject before, MapObject after) => (this.id, this.before, this.after) = (id, before, after);
        }

        const int LongestHistory = 500;
        const float MotionPause = 1;

        readonly SortedDictionary<int, MapObject> objects = new();
        readonly List<Change[]> history = new();
        /// <summary>Changes of the history that are in effect.</summary>
        int position;
        int lastId;
        object saved;
        bool settingsChanged;
        string lastMotion;
        float lastTime;

        /// <summary>Document in the editor, or null.</summary>
        public static MapDocument Open { get; set; }

        /// <summary>File of the map, or null before it is saved for the first time.</summary>
        public string File { get; private set; }
        public string Name { get; private set; }
        public string Description { get; private set; }
        public float Hour { get; private set; }
        public bool HourStays { get; private set; }
        /// <summary>Place and direction of the camera, or null at first.</summary>
        public Pose? View { get; set; }

        public IReadOnlyDictionary<int, MapObject> Objects => objects;
        public bool CanUndo => position > 0;
        public bool CanRedo => position < history.Count;
        public bool IsChanged => settingsChanged || saved != Current;
        /// <summary>Last change in effect, which tells one state of the objects from another.</summary>
        object Current => position > 0 ? history[position - 1] : null;

        public event Action<IReadOnlyList<Change>> Changed;
        /// <summary>The name, the clock or whether there is something to save changed.</summary>
        public event Action StateChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState() => Open = null;

        public MapDocument(MapData map, string file)
        {
            File = file;
            (Name, Description, Hour, HourStays) = (map.name, map.description, map.hour, map.hourStays);
            foreach (var entry in map.objects) objects.Add(++lastId, entry.Copy());
        }

        /// <summary>A flat ground with everything that a match needs.</summary>
        public static MapData NewMap(string name)
        {
            MapObject Area(AreaKind area, float x, float z, float size) => new() { kind = MapObjectKind.Area, area = area, position = new Vector3(x, .05f, z), size = new Vector3(size, 1, size) };
            var map = new MapData { name = name };
            map.objects.Add(new MapObject { kind = MapObjectKind.Block, position = new Vector3(0, -.5f, 0), size = new Vector3(100, 1, 100), color = new Color32(74, 94, 46, 255) });
            map.objects.Add(Area(AreaKind.Players, 0, 0, 6));
            map.objects.Add(Area(AreaKind.Zombies, -38, 38, 12));
            map.objects.Add(Area(AreaKind.Zombies, 38, 38, 12));
            map.objects.Add(Area(AreaKind.Items, 12, -12, 8));
            map.objects.Add(Area(AreaKind.Supplies, -12, -12, 8));
            return map;
        }

        public MapData ToMap() => new()
        {
            name = Name, description = Description, hour = Hour, hourStays = HourStays,
            objects = objects.Values.Select(entry => entry.Copy()).ToList()
        };

        // ---------------------------------------------------------------- objects

        public int TakeId() => ++lastId;

        /// <summary>Changes objects in one step that can be undone.</summary>
        /// <param name="motion">Changes with the same name that follow each other quickly count as one, like those of a slider.</param>
        public void Apply(IEnumerable<Change> changes, string motion = null)
        {
            var step = changes.Where(change => change.after == null ? change.before != null : !change.after.IsSame(change.before)).ToArray();
            if (step.Length == 0) return;
            var continues = motion != null && motion == lastMotion && Time.unscaledTime - lastTime < MotionPause && CanUndo && !CanRedo && Current != saved
                && history[position - 1].Select(change => change.id).SequenceEqual(step.Select(change => change.id));
            (lastMotion, lastTime) = (motion, Time.unscaledTime);
            if (continues)
            {
                var first = history[position - 1];
                history[position - 1] = step.Select((change, i) => new Change(change.id, first[i].before, change.after)).ToArray();
                Use(step, false);
                return;
            }
            history.RemoveRange(position, history.Count - position);
            history.Add(step);
            if (history.Count > LongestHistory) history.RemoveAt(0);
            position = history.Count;
            Use(step, false);
        }

        /// <summary>Changes every given object with the same function.</summary>
        public void Edit(IEnumerable<int> ids, Action<MapObject> edit, string motion = null) => Apply(ids.Where(objects.ContainsKey).Select(id =>
        {
            var after = objects[id].Copy();
            edit(after);
            return new Change(id, objects[id], after);
        }).ToArray(), motion);

        /// <summary>Adds copies of the objects and returns their numbers. A map cannot grow over its limit.</summary>
        public int[] Add(IReadOnlyList<MapObject> added)
        {
            if (objects.Count + added.Count > MapData.MostObjects) return Array.Empty<int>();
            var changes = added.Select(entry => new Change(TakeId(), null, entry.Copy())).ToArray();
            Apply(changes);
            return changes.Select(change => change.id).ToArray();
        }

        public void Remove(IEnumerable<int> ids) => Apply(ids.Where(objects.ContainsKey).Select(id => new Change(id, objects[id], null)).ToArray());

        /// <summary>Takes the last change back and returns the objects that it was about.</summary>
        public int[] Undo()
        {
            if (!CanUndo) return Array.Empty<int>();
            var step = history[--position];
            Use(step, true);
            return step.Select(change => change.id).Where(objects.ContainsKey).ToArray();
        }

        public int[] Redo()
        {
            if (!CanRedo) return Array.Empty<int>();
            var step = history[position++];
            Use(step, false);
            return step.Select(change => change.id).Where(objects.ContainsKey).ToArray();
        }

        void Use(Change[] step, bool backwards)
        {
            var done = backwards ? step.Select(change => new Change(change.id, change.after, change.before)).ToArray() : step;
            foreach (var change in done)
                if (change.after == null) objects.Remove(change.id);
                else objects[change.id] = change.after;
            Changed?.Invoke(done);
            StateChanged?.Invoke();
        }

        // ---------------------------------------------------------------- settings and file

        public void SetName(string name) => Set(() => Name = Texts.Clean(name, MapFile.LongestName, Name));
        public void SetDescription(string text) => Set(() => Description = Texts.Clean(text, MapFile.LongestDescription));
        public void SetHour(float hour) => Set(() => Hour = hour);
        public void SetHourStays(bool stays) => Set(() => HourStays = stays);

        void Set(Action change)
        {
            change();
            settingsChanged = true;
            StateChanged?.Invoke();
        }

        /// <summary>Writes the map in its file. A new map gets one in the folder of the player.</summary>
        /// <exception cref="IOException">The file cannot be written.</exception>
        public void Save()
        {
            if (File == null) File = MapLibrary.Create(ToMap());
            else MapLibrary.Save(File, ToMap());
            saved = Current;
            settingsChanged = false;
            StateChanged?.Invoke();
        }
    }
}
