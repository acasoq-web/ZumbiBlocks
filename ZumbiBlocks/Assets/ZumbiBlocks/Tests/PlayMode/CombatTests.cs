using System.Collections;
using System.Linq;
using NUnit.Framework;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.Tests
{
    public class CombatTests : MatchTest
    {
        ZombieAgent zombie;

        IEnumerator ZombieAhead(float distance, string weapon)
        {
            var place = OpenPlace();
            Give(weapon);
            // The zombie sleeps far away until the weapon is ready.
            yield return SpawnZombie(place + Vector3.forward * distance, created => zombie = created);
            Place(place);
            yield return null;
            yield return null;
        }

        static bool IsGone(ZombieAgent zombie) => zombie == null || !zombie.IsSpawned;

        [UnityTest]
        public IEnumerator BulletsKill()
        {
            yield return ZombieAhead(5, "AK47");
            HoldMouse(true);
            yield return Until(() => IsGone(zombie), 8, "the zombie to die");
            HoldMouse();
            Assert.AreEqual(1, MatchController.Instance.ZombiesKilled);
            Assert.AreEqual(1, PlayerSession.Local.Kills);
            Assert.Greater(PlayerSession.Local.Money, 0);
        }

        [UnityTest]
        public IEnumerator HeadshotsBleedFromTheNeck()
        {
            yield return ZombieAhead(5, "AK47");
            zombie.TakeDamage(new DamageInfo { amount = 1000, head = true, attacker = Player.OwnerClientId });
            Ragdoll body = null;
            yield return Until(() => (body = System.Array.Find(Object.FindObjectsByType<Ragdoll>(), one => one.neck.isPlaying)) != null, 2, "a bleeding body");
            yield return Seconds(3);
            Assert.IsTrue(body.neck.isEmitting, "The neck stopped bleeding too early");
            Assert.Greater(body.neck.particleCount, 0);
            yield return Seconds(4);
            Assert.IsTrue(body == null || !body.neck.isEmitting, "The neck never stops bleeding");
        }

        [UnityTest]
        public IEnumerator CrosshairHidesWhileTheHandsAreBusy()
        {
            Give("PipeWrench");
            yield return Seconds(.4f);
            Assert.IsTrue(Player.Arms.ShowsCrosshair);
            yield return Click();
            Assert.IsFalse(Player.Arms.ShowsCrosshair, "Shown during a swing");
            yield return Until(() => Player.Arms.ShowsCrosshair, 3, "the swing to end");
        }

        [UnityTest]
        public IEnumerator WindowsHideTheCrosshair([Values(Key.Escape, Key.I)] Key key)
        {
            Give("AK47");
            yield return Seconds(.4f);
            bool IsVisible() => Screen.Q("crosshair").resolvedStyle.display != DisplayStyle.None || Screen.Q("dot").resolvedStyle.display != DisplayStyle.None;
            Assert.IsTrue(IsVisible());
            yield return Tap(key);
            yield return Seconds(.1f);
            Assert.IsFalse(IsVisible(), "Shown under the window");
            yield return Tap(key);
            yield return Seconds(.1f);
            Assert.IsTrue(IsVisible());
        }

        [UnityTest]
        public IEnumerator SparksComeOnlyFromMetal()
        {
            var place = OpenPlace();
            Assert.IsTrue(Physics.Raycast(place + Vector3.up, Vector3.down, out var ground, 3, GameLayers.WorldMask));
            Assert.AreEqual(EffectNames.HitDefault, Surface.EffectFor(ground));
            var kinds = new System.Collections.Generic.HashSet<SurfaceKind>();
            for (var x = -54; x <= 54; x += 3)
                for (var z = -120; z <= 96; z += 3)
                    if (Physics.Raycast(new Vector3(x, 60, z), Vector3.down, out var hit, 80, GameLayers.WorldMask)) kinds.Add(Surface.KindOf(hit));
            CollectionAssert.IsSupersetOf(kinds, new[] { SurfaceKind.Default, SurfaceKind.Metal, SurfaceKind.Wood });
            yield break;
        }

        [UnityTest]
        public IEnumerator RocketsExplode()
        {
            yield return ZombieAhead(9, "RPG7");
            yield return Seconds(.4f);
            yield return Click();
            yield return Until(() => IsGone(zombie), 5, "the rocket to hit");
        }

        [UnityTest]
        public IEnumerator ZombiesHurtThePlayer()
        {
            yield return ZombieAhead(3, "PipeWrench");
            yield return Until(() => Player.Health < 100, 10, "an attack");
            Assert.IsTrue(Player.IsAlive);
        }

        [UnityTest]
        public IEnumerator StaggeredZombiesKeepChasing()
        {
            yield return ZombieAhead(5, "PipeWrench");
            yield return Until(() => zombie.State == ZombieState.Chasing, 5, "the chase");
            zombie.Stagger();
            yield return Until(() => Player.Health < 100, 10, "an attack after the stagger");
        }

        [UnityTest]
        public IEnumerator BearTrapKillsOnce()
        {
            yield return ZombieAhead(6, "");
            var trap = PlaceDeployable<BearTrap>("BearTrap", zombie.transform.position);
            yield return Until(() => IsGone(zombie), 3, "the trap to close");
            Assert.IsTrue(trap.IsSpawned);
            yield return SpawnZombie(trap.transform.position, created => zombie = created);
            yield return Seconds(1);
            Assert.IsFalse(IsGone(zombie), "A closed trap killed another zombie");
        }

        [UnityTest]
        public IEnumerator MineExplodesUnderAZombie()
        {
            yield return ZombieAhead(9, "");
            var mine = PlaceDeployable<LandMine>("LandMine", zombie.transform.position);
            yield return Until(() => IsGone(zombie), 3, "the mine to explode");
            yield return null;
            Assert.IsTrue(mine == null);
        }

        [UnityTest]
        public IEnumerator BarbedWireHurtsUntilDeath()
        {
            yield return ZombieAhead(7, "");
            var wire = PlaceDeployable<BarbedWire>("BarbedWire", Vector3.Lerp(Player.transform.position, zombie.transform.position, .5f));
            zombie.Hear(Player);
            var uses = wire.uses;
            yield return Until(() => IsGone(zombie), 20, "the wire to kill");
            Assert.Less(wire.uses, uses);
        }

        [UnityTest]
        public IEnumerator ZombiesBreakBarriers()
        {
            yield return ZombieAhead(4, "PipeWrench");
            var barrier = PlaceDeployable<BreakableBarrier>("Barricade", Vector3.Lerp(Player.transform.position, zombie.transform.position, .5f));
            // The barrier hides the player, but the zombie can still hear.
            zombie.Hear(Player);
            var strength = barrier.Strength;
            yield return Until(() => barrier.Strength < strength || Player.Health < 100, 15, "the barrier to be attacked");
            Assert.Less(barrier.Strength, strength, "The zombie ignored the barrier");
            barrier.TakeDamage(barrier.Strength);
            yield return null;
            yield return null;
            Assert.IsTrue(barrier == null);
        }

        [UnityTest]
        public IEnumerator BarriersHoldAHorde([Values("Barricade", "Sandbags", "BarbedWire")] string key)
        {
            const int horde = 6;
            yield return ZombieAhead(5, "");
            var middle = Vector3.Lerp(Player.transform.position, zombie.transform.position, .5f);
            var barrier = PlaceDeployable<Deployable>(key, middle);
            if (barrier is BreakableBarrier breakable) breakable.strength = float.MaxValue;
            for (var i = 1; i < horde; i++) yield return SpawnZombie(middle + new Vector3((i - horde / 2) * .4f, 0, 3), _ => { });
            var solids = barrier.GetComponentsInChildren<Collider>().Where(solid => !solid.isTrigger).ToArray();
            for (var time = 0f; time < 12 && Player.IsAlive; time += Time.deltaTime)
            {
                foreach (var walker in ZombieDirector.Instance.Zombies)
                {
                    if (walker.Target == null) walker.Hear(Player);
                    var waist = walker.transform.position + Vector3.up * .6f;
                    foreach (var solid in solids)
                        Assert.Greater(Vector3.Distance(solid.ClosestPoint(waist), waist), .35f, "A zombie walked through " + key + " after " + time + " s");
                }
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator PlayersBreakBarriers([Values("Barricade", "Sandbags")] string key)
        {
            Give("AK47", "PipeWrench");
            var place = OpenPlace();
            Place(place);
            var barrier = PlaceDeployable<BreakableBarrier>(key, place + Vector3.forward * 3);
            yield return Seconds(.6f);
            var strength = barrier.Strength;
            var marks = 0;
            void Count() => marks++;
            Player.HitConfirmed += Count;
            yield return Click();
            yield return Seconds(.3f);
            Player.HitConfirmed -= Count;
            var damage = ((FirearmDefinition)Items.Find("AK47")).Damage;
            Assert.Greater(marks, 0);
            Assert.AreEqual(strength - marks * damage, barrier.Strength, .01f);

            Give("PipeWrench");
            Place(place + Vector3.forward * 1.6f, 0, -20);
            yield return Seconds(.6f);
            strength = barrier.Strength;
            yield return Click();
            yield return Seconds(1);
            Assert.LessOrEqual(barrier.Strength, strength - ((MeleeDefinition)Items.Find("PipeWrench")).Damage);

            barrier.strength = 1;
            yield return Click();
            yield return Until(() => barrier == null, 3, "the barrier to break");
        }

        [UnityTest]
        public IEnumerator MuzzleFireStaysOnTheBarrel()
        {
            Give("AK47");
            Place(OpenPlace());
            yield return Seconds(.6f);
            Hold(UnityEngine.InputSystem.Key.D);
            yield return Seconds(.5f);
            HoldMouse(true);
            var seen = 0;
            for (var frame = 0; frame < 60; frame++)
            {
                yield return null;
                foreach (var fire in Object.FindObjectsByType<ParticleSystem>())
                {
                    if (!fire.name.StartsWith(EffectNames.MuzzleRifle)) continue;
                    seen++;
                    Assert.Less(Vector3.Distance(fire.transform.position, Player.Held.Muzzle.position), .15f);
                }
            }
            HoldMouse();
            Hold();
            Assert.Greater(seen, 5);
        }

        static T PlaceDeployable<T>(string key, Vector3 position) where T : Deployable
        {
            var item = (DeployableDefinition)Items.Find(key);
            var placed = Object.Instantiate(item.PlacedPrefab, position, Quaternion.identity);
            placed.GetComponent<NetworkObject>().Spawn(true);
            var deployable = placed.GetComponent<T>();
            deployable.Owner = Player.OwnerClientId;
            return deployable;
        }

        /// <summary>Largest distance between the line of sight of the held weapon and the middle of the view, as an angle.</summary>
        float SightError()
        {
            var parts = Player.Rig.HandRight.GetComponentsInChildren<Transform>();
            var near = parts.First(part => part.name.EndsWith("_SightAnchor")).position;
            var far = parts.First(part => part.name.EndsWith("_SightFront")).position;
            var view = GameCamera.Current.transform;
            return Mathf.Max(Vector3.Angle(view.forward, far - near), Vector3.Angle(view.forward, far - view.position));
        }

        [UnityTest]
        public IEnumerator EverySightLiesInTheMiddleOfTheView()
        {
            Place(OpenPlace());
            foreach (var gun in Items.Items.OfType<FirearmDefinition>())
            {
                Give(gun.Key);
                yield return Seconds(1);
                HoldMouse(right: true);
                yield return Seconds(1.5f);
                Assert.IsTrue(Player.Arms.IsAiming, gun.Key + " is not aimed");
                Assert.Less(SightError(), .1f, gun.Key);
                HoldMouse(true, true);
                yield return null;
                yield return null;
                HoldMouse(right: true);
                // Weapons that reload after the shot leave the aim.
                yield return Seconds(1.5f);
                if (Player.Arms.IsAiming) Assert.Less(SightError(), .1f, gun.Key + " after a shot");
                HoldMouse();
                yield return Seconds(.5f);
            }
        }

        [UnityTest]
        public IEnumerator AimedShotsFlyToTheMiddleOfTheView()
        {
            Give("AK47");
            Place(OpenPlace());
            HoldMouse(right: true);
            yield return Seconds(1.5f);
            var view = Player.Look.View;
            Assert.IsTrue(Physics.Raycast(view, out var target, 150, GameLayers.ShotMask, QueryTriggerInteraction.Ignore));
            var muzzle = Player.Held.Muzzle.position;
            Assert.Less(Vector3.Angle(target.point - muzzle, Player.Look.DirectionToTarget(muzzle)), .05f);
        }

        [UnityTest]
        public IEnumerator SightsStayStillWhileAiming()
        {
            Give("SCAR");
            Place(OpenPlace());
            HoldMouse(right: true);
            yield return Seconds(1.5f);
            var view = GameCamera.Current.transform;
            var first = view.InverseTransformDirection(Player.Held.MuzzleDirection);
            for (var i = 0; i < 60; i++)
            {
                yield return null;
                Assert.Less(Vector3.Angle(first, view.InverseTransformDirection(Player.Held.MuzzleDirection)), .1f);
            }
        }
    }
}
