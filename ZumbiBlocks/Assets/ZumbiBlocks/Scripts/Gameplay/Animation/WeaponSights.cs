using System;
using System.Linq;
using UnityEngine;
using ZumbiBlocks.Data;
using Object = UnityEngine.Object;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Measures how a firearm is held in its aiming clips. Models carry two points of their line of sight; the result tells
    /// the game how to bring that line to the middle of the view.
    /// </summary>
    public static class WeaponSights
    {
        const string NearPoint = "_SightAnchor", FarPoint = "_SightFront";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterAssembliesLoaded)]
        static void Watch() => GameContent.Changed += () => MeasureNew(GameContent.Active);

        /// <summary>Weapons that received another model are measured when the content is loaded. The others already have their values.</summary>
        static void MeasureNew(GameContent content)
        {
            foreach (var gun in content.Items.Items.OfType<FirearmDefinition>().Where(gun => gun.NeedsSights))
            {
                Measure(content, gun);
                gun.NeedsSights = false;
            }
        }

        /// <summary>Returns false when the model does not have the two points. The stored values then stay as they are.</summary>
        internal static bool Measure(GameContent content, FirearmDefinition gun)
        {
            var points = gun.Model.GetComponentsInChildren<Transform>(true);
            if (!Array.Exists(points, part => part.name.EndsWith(NearPoint)) || !Array.Exists(points, part => part.name.EndsWith(FarPoint))) return false;
            var source = content.PlayerAvatar.GetComponentInChildren<CharacterRig>(true);
            gun.AimSight = Align(source, gun, content.Clips, gun.AimClip);
            gun.AimFireSight = Align(source, gun, content.Clips, gun.AimFireClip);
            return true;
        }

        static SightAlignment Align(CharacterRig source, FirearmDefinition gun, CharacterClipSet clips, string clipName)
        {
            // An inactive parent keeps the scripts of the copy from running.
            var stage = new GameObject("Sights");
            stage.SetActive(false);
            var rig = Object.Instantiate(source, stage.transform);
            try
            {
                var clip = clips.Get(clips.IndexOf(clipName));
                // Aiming clips end in the pose that is held.
                clip.SampleAnimation(rig.gameObject, clip.length);
                var model = CharacterRig.Attach(gun.Model, rig.HandRight, gun.GripSide).transform;
                var parts = model.GetComponentsInChildren<Transform>(true);
                var near = Array.Find(parts, part => part.name.EndsWith(NearPoint));
                var far = Array.Find(parts, part => part.name.EndsWith(FarPoint));

                var toFace = Quaternion.Inverse(rig.FaceRotation);
                Vector3 Place(Vector3 point) => toFace * (point - rig.EyePosition);
                var line = Place(far.position) - Place(near.position);
                if (line.sqrMagnitude < 1e-6f) return SightAlignment.None;
                var turn = Quaternion.Inverse(Quaternion.LookRotation(line, toFace * model.up));
                var pivot = Place(rig.Head.position);
                var aligned = pivot + turn * (Place(near.position) - pivot);
                return new SightAlignment { armTurn = turn, eyeShift = aligned };
            }
            finally
            {
                Object.DestroyImmediate(stage);
            }
        }
    }
}
