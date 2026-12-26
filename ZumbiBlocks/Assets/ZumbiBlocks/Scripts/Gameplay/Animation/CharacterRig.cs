using System.Collections.Generic;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Bone references of a character model, its colours and the parts attached to it.</summary>
    public class CharacterRig : MonoBehaviour
    {
        /// <summary>Rotation that aligns an attached model with a socket bone.</summary>
        public static readonly Quaternion SocketAlignment = Quaternion.Euler(270, 0, 0);

        [field: SerializeField] public Transform Hips { get; internal set; }
        [field: SerializeField] public Transform Spine { get; internal set; }
        [field: SerializeField] public Transform Chest { get; internal set; }
        [field: SerializeField] public Transform Head { get; internal set; }
        [field: SerializeField] public Transform UpperArmRight { get; internal set; }
        [field: SerializeField] public Transform UpperArmLeft { get; internal set; }
        [field: SerializeField] public Transform HandRight { get; internal set; }
        [field: SerializeField] public Transform HandLeft { get; internal set; }
        [field: SerializeField] public Transform Eyes { get; internal set; }
        [field: SerializeField] public Transform Beard { get; internal set; }
        [field: SerializeField] public Transform Belt { get; internal set; }
        [field: SerializeField] public SkinnedMeshRenderer Body { get; internal set; }

        /// <summary>
        /// A bone that is turned after the animation. The animation does not write bones that stand still in the playing
        /// clips, so the animated pose is remembered here and every frame starts from it.
        /// </summary>
        sealed class TurnedBone
        {
            readonly Transform bone;
            Vector3 animatedPosition, turnedPosition;
            Quaternion animatedRotation, turnedRotation;
            bool turned;

            public TurnedBone(Transform bone) => this.bone = bone;

            /// <summary>Returns to the animated pose, unless the animation has just written a new one.</summary>
            public void Reset()
            {
                bone.GetLocalPositionAndRotation(out var position, out var rotation);
                if (turned && position.Equals(turnedPosition) && rotation.Equals(turnedRotation))
                {
                    bone.SetLocalPositionAndRotation(animatedPosition, animatedRotation);
                    return;
                }
                animatedPosition = position;
                animatedRotation = rotation;
            }

            /// <summary>Remembers the pose that the bone was given after the animation.</summary>
            public void Store()
            {
                bone.GetLocalPositionAndRotation(out turnedPosition, out turnedRotation);
                turned = true;
            }
        }

        [SerializeField] internal Vector3 eyeOffset;
        [SerializeField] internal Quaternion faceOffset;

        Material plainBody;
        GameObject beardModel;
        Transform hiddenHead;
        TurnedBone[] turnedBones;
        bool headHidden;

        /// <summary>Position between the eyes. Stays valid while the head is hidden.</summary>
        public Vector3 EyePosition => Head.position + Head.rotation * eyeOffset;

        /// <summary>Direction of the face, following the head bone.</summary>
        public Quaternion FaceRotation => Head.rotation * faceOffset;

        /// <summary>Stores where the eyes and the face are while the model stands in its original pose.</summary>
        internal void MeasureFace()
        {
            eyeOffset = Vector3.Scale(Eyes.localPosition, Head.lossyScale);
            // Models look towards the back of their own transform.
            faceOffset = Quaternion.Inverse(Head.rotation) * Quaternion.LookRotation(-transform.forward, transform.up);
        }

        /// <summary>
        /// Hides or shows the head. While hidden, the skin of the head follows a tiny child of its bone. The bone itself
        /// keeps its size, because animation, physics and the camera depend on it.
        /// </summary>
        public void SetHeadVisible(bool visible)
        {
            if (headHidden == !visible) return;
            headHidden = !visible;
            if (hiddenHead == null)
            {
                hiddenHead = new GameObject("Hidden Head").transform;
                hiddenHead.SetParent(Head, false);
                hiddenHead.localScale = Vector3.one * .001f;
            }
            var (from, to) = visible ? (hiddenHead, Head) : (Head, hiddenHead);
            var bones = Body.bones;
            for (var i = 0; i < bones.Length; i++)
                if (bones[i] == from) bones[i] = to;
            Body.bones = bones;
            if (beardModel != null) beardModel.SetActive(visible);
        }

        /// <summary>Material of the body before any colour was applied.</summary>
        Material PlainBody => plainBody != null ? plainBody : plainBody = Body.sharedMaterial;

        public void SetColors(Color skin, Color shirt) => Body.sharedMaterial = TintedMaterials.Body(PlainBody, skin, shirt);

        /// <summary>Takes the material and the colours of another character.</summary>
        public void CopyColors(CharacterRig source)
        {
            plainBody = source.PlainBody;
            Body.sharedMaterial = source.Body.sharedMaterial;
        }

        public void SetAppearance(AppearanceData look, AppearancePalette palette)
        {
            SetColors(palette.Skins[look.skin % palette.Skins.Length], palette.Shirts[look.shirt % palette.Shirts.Length]);
            if (beardModel != null) Destroy(beardModel);
            beardModel = null;
            if (look.beard < 0 || look.beard >= palette.Beards.Length) return;
            beardModel = Attach(palette.Beards[look.beard], Beard);
            beardModel.SetActive(!headHidden);
            var hair = palette.Hairs[look.beardColor % palette.Hairs.Length];
            foreach (var part in beardModel.GetComponentsInChildren<Renderer>()) part.sharedMaterial = TintedMaterials.Hair(part.sharedMaterial, hair);
        }

        /// <summary>Creates a copy of a model attached to a socket bone. The model can sit to one side of the socket.</summary>
        public static GameObject Attach(GameObject model, Transform socket, float side = 0)
        {
            var copy = Instantiate(model, socket);
            copy.transform.SetLocalPositionAndRotation(SocketAlignment * new Vector3(0, 0, side), SocketAlignment);
            return copy;
        }

        /// <summary>
        /// Turns head and arms with the view and bends the back sideways. The arms can take an extra turn around the head,
        /// given in the axes of the face. Call after the animation update.
        /// </summary>
        public void ApplyView(Transform root, float pitch, float lean, bool armsFollow, Quaternion armTurn)
        {
            turnedBones ??= new TurnedBone[] { new(Spine), new(Chest), new(Head), new(UpperArmRight), new(UpperArmLeft) };
            foreach (var bone in turnedBones) bone.Reset();

            var axis = root.right;
            Head.rotation = Quaternion.AngleAxis(-pitch, axis) * Head.rotation;
            if (armsFollow)
            {
                var pivot = Head.position;
                UpperArmRight.RotateAround(pivot, axis, -pitch);
                UpperArmLeft.RotateAround(pivot, axis, -pitch);
            }
            if (lean != 0)
            {
                var bend = Quaternion.AngleAxis(lean, root.forward);
                Spine.rotation = bend * Spine.rotation;
                Chest.rotation = bend * Chest.rotation;
            }
            if (armTurn != Quaternion.identity)
            {
                var face = FaceRotation;
                var turn = face * armTurn * Quaternion.Inverse(face);
                TurnAround(UpperArmRight, Head.position, turn);
                TurnAround(UpperArmLeft, Head.position, turn);
            }
            foreach (var bone in turnedBones) bone.Store();
        }

        static void TurnAround(Transform bone, Vector3 pivot, Quaternion turn) =>
            bone.SetPositionAndRotation(pivot + turn * (bone.position - pivot), turn * bone.rotation);

        /// <summary>Copies the pose of another character. Bones are matched by name, attached models are ignored.</summary>
        public void CopyPose(CharacterRig source)
        {
            var poses = new Dictionary<string, Transform>();
            foreach (var bone in source.Hips.GetComponentsInChildren<Transform>(true)) poses.TryAdd(bone.name, bone);
            foreach (var bone in Hips.GetComponentsInChildren<Transform>(true))
                if (poses.TryGetValue(bone.name, out var pose)) bone.SetLocalPositionAndRotation(pose.localPosition, pose.localRotation);
        }
    }
}
