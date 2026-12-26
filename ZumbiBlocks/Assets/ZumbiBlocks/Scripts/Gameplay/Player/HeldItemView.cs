using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using ZumbiBlocks.Data;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Shows the item in the hand and on the belt, and plays shots and reloads on the weapon model.</summary>
    public class HeldItemView : MonoBehaviour
    {
        const float FlashTime = .02f;

        [SerializeField] internal Light flash;

        PlayerAvatar avatar;
        GameObject model, beltModel, spare;
        Transform muzzle, eject;
        Renderer magazine;
        Animator mechanism;
        PlayableGraph mechanismGraph;
        FirearmDefinition reloading;
        Vector3 muzzleInRoot;
        float reloadTime, flashUntil;
        int reloadStep;

        /// <summary>End of the barrel, or the hand when the item has none.</summary>
        public Transform Muzzle => muzzle != null ? muzzle : avatar.Rig.HandRight;
        /// <summary>Weapon models point along their X axis.</summary>
        public Vector3 MuzzleDirection => model != null ? model.transform.right : avatar.transform.forward;

        /// <summary>Muzzle position while the weapon is pointed forward. It does not depend on the running clip.</summary>
        public Vector3 RestingMuzzle => avatar.transform.TransformPoint(muzzleInRoot);

        public void Initialise(PlayerAvatar owner)
        {
            avatar = owner;
            flash.enabled = false;
        }

        public void Show(ushort item)
        {
            StopReload();
            StopMechanism();
            if (model != null)
            {
                // The object lives until the end of the frame, so it is detached first.
                model.transform.SetParent(null);
                Destroy(model);
            }
            model = null;
            muzzle = eject = null;
            magazine = null;
            mechanism = null;
            var definition = GameContent.Active.Items.Get(item);
            if (definition == null) return;
            model = CharacterRig.Attach(definition.Model, avatar.Rig.HandRight, definition.GripSide);
            mechanism = model.GetComponentInChildren<Animator>();
            if (mechanism != null) mechanism.enabled = false;
            if (definition.Beam.Shines) AddBeam(definition.Beam);
            foreach (var part in model.GetComponentsInChildren<Transform>())
            {
                if (part.name.EndsWith("_Muzzle")) muzzle = part;
                else if (part.name.EndsWith("_ShellEject")) eject = part;
                else if (part.name.EndsWith("_Magazine")) magazine = part.GetComponent<Renderer>();
            }
            var length = muzzle != null ? Vector3.Distance(muzzle.position, avatar.Rig.HandRight.position) : 0;
            muzzleInRoot = new Vector3(.2f, PlayerMotor.CentreHeight + .45f, .35f + length);
        }

        void AddBeam(LightBeam beam)
        {
            var lamp = new GameObject("Beam").AddComponent<Light>();
            lamp.transform.SetParent(model.transform, false);
            lamp.transform.SetLocalPositionAndRotation(beam.origin, Quaternion.FromToRotation(Vector3.forward, beam.direction));
            lamp.type = LightType.Spot;
            lamp.shadows = LightShadows.None;
            lamp.color = beam.color;
            lamp.intensity = beam.intensity;
            lamp.range = beam.range;
            lamp.spotAngle = beam.angle;
            lamp.innerSpotAngle = beam.angle * beam.core;
        }

        public void ShowBelt(ushort item)
        {
            if (beltModel != null) Destroy(beltModel);
            beltModel = null;
            if (GameContent.Active.Items.Get(item) is not ThrowableDefinition light) return;
            beltModel = CharacterRig.Attach(light.Model, avatar.Rig.Belt);
            LightStick.AddLight(beltModel.transform, light);
        }

        public void SetMagazineVisible(bool visible)
        {
            if (magazine != null) magazine.enabled = visible;
        }

        public void SetHidden(bool hidden)
        {
            if (model == null) return;
            foreach (var part in model.GetComponentsInChildren<Renderer>()) part.enabled = !hidden;
        }

        /// <summary>Muzzle fire, sound, casing and moving parts of one shot.</summary>
        public void ShowShot(FirearmDefinition weapon, Vector3 origin, Vector3 direction)
        {
            SoundPlayer.Play(weapon.ShotSound, origin, transform);
            if (!string.IsNullOrEmpty(weapon.MuzzleEffect)) EffectPlayer.PlayOn(Muzzle, weapon.MuzzleEffect, origin, Quaternion.LookRotation(direction));
            if (weapon.LightsUp)
            {
                flash.enabled = true;
                flashUntil = Time.time + FlashTime;
            }
            if (eject != null) CasingEjector.Eject(weapon.Casing, eject.position, model.transform.rotation, model.transform.forward * -1 + Vector3.up * .3f);
            PlayMechanism(weapon.FireMechanism);
        }

        // ---------------------------------------------------------------- reload

        /// <summary>Plays the parts of a reload that belong to the weapon. The arm clips are played by the caller.</summary>
        public void PlayReload(FirearmDefinition weapon)
        {
            reloading = weapon;
            reloadTime = 0;
            reloadStep = 0;
            PlayMechanism(weapon.OpenMechanism);
        }

        public void StopReload()
        {
            if (reloading == null) return;
            if (reloadStep < 3) SetMagazineVisible(true);
            reloading = null;
            HideSpare();
        }

        void Update()
        {
            if (flash.enabled && Time.time > flashUntil) flash.enabled = false;
            if (reloading != null) UpdateReload();
        }

        void LateUpdate()
        {
            if (flash.enabled) flash.transform.position = Muzzle.position;
        }

        void UpdateReload()
        {
            reloadTime += Time.deltaTime;
            var timing = reloading.Reload;
            if (reloadStep == 0 && reloadTime > timing.release)
            {
                reloadStep = 1;
                SetMagazineVisible(false);
                SoundPlayer.Play(reloading.RemoveSound, transform.position, transform);
            }
            if (reloadStep == 1 && reloadTime > timing.grab)
            {
                reloadStep = 2;
                ShowSpare();
            }
            if (reloadStep == 2 && reloadTime > timing.removeDuration + timing.insert)
            {
                reloadStep = 3;
                HideSpare();
                SetMagazineVisible(true);
                SoundPlayer.Play(reloading.InsertSound, transform.position, transform);
            }
            if (reloadStep == 3 && reloadTime > timing.removeDuration + timing.close)
            {
                reloadStep = 4;
                PlayMechanism(reloading.CloseMechanism);
            }
            if (reloadTime > timing.removeDuration + timing.insertDuration) StopReload();
        }

        void ShowSpare()
        {
            if (reloading.SpareMagazine == null) return;
            spare = Instantiate(reloading.SpareMagazine, avatar.Rig.HandLeft);
            spare.transform.SetLocalPositionAndRotation(CharacterRig.SocketAlignment * reloading.SparePosition,
                CharacterRig.SocketAlignment * reloading.SpareRotation);
        }

        void HideSpare()
        {
            if (spare != null) Destroy(spare);
            spare = null;
        }

        // ---------------------------------------------------------------- moving parts

        void PlayMechanism(MechanismClip part)
        {
            if (part.clip == null || mechanism == null) return;
            StopMechanism();
            mechanism.enabled = true;
            var playable = AnimationPlayableUtilities.PlayClip(mechanism, part.clip, out mechanismGraph);
            playable.SetSpeed(part.speed);
        }

        void StopMechanism()
        {
            if (mechanismGraph.IsValid()) mechanismGraph.Destroy();
        }

        void OnDestroy() => StopMechanism();
    }
}
