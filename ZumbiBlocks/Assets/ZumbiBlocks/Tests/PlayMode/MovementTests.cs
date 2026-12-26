using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using ZumbiBlocks.Core;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.Tests
{
    public class MovementTests : MatchTest
    {
        [UnityTest]
        public IEnumerator WalksAndSprints()
        {
            Give();
            Place(OpenPlace());
            yield return Seconds(.5f);
            var start = Player.transform.position;
            Hold(Key.W);
            yield return Seconds(.5f);
            var walked = Vector3.Distance(start, Player.transform.position);
            Assert.Greater(walked, .5f);
            Place(start);
            Hold(Key.LeftShift);
            yield return Seconds(.5f);
            Assert.IsTrue(Player.Motor.IsSprinting);
            Assert.Greater(Vector3.Distance(start, Player.transform.position), walked);
            Hold();
        }

        [UnityTest]
        public IEnumerator BothCrouchKeysWork()
        {
            foreach (var key in new[] { Key.C, Key.LeftCtrl })
            {
                Hold(key);
                yield return Seconds(.3f);
                Assert.IsTrue(Player.Motor.IsCrouching, key.ToString());
                Hold();
                yield return Seconds(1);
                Assert.IsFalse(Player.Motor.IsLow, key.ToString());
            }
        }

        [UnityTest]
        public IEnumerator LeansToBothSides()
        {
            Place(OpenPlace());
            yield return Seconds(.5f);
            Hold(Key.Z);
            yield return Seconds(1);
            Assert.Greater(Player.Look.Lean, 5);
            Hold(Key.X);
            yield return Seconds(2);
            Assert.Less(Player.Look.Lean, -5);
            Hold();
        }

        [UnityTest]
        public IEnumerator LeaningWhileStandingStillStopsAtItsAngle()
        {
            Place(OpenPlace());
            yield return Seconds(1);
            foreach (var key in new[] { Key.Z, Key.X })
            {
                Hold(key);
                var view = GameCamera.Instance.transform;
                var last = view.rotation;
                var turned = 0f;
                for (var time = 0f; time < 2; time += Time.deltaTime)
                {
                    yield return null;
                    turned += Quaternion.Angle(last, view.rotation);
                    last = view.rotation;
                }
                Assert.Less(turned, 90, key + ": the view kept turning");
                Assert.AreEqual(2 * PlayerAvatar.Tuning.leanAngle, Vector3.Angle(Vector3.up, view.up), 5, key.ToString());
                Hold();
                yield return Seconds(2);
                Assert.Less(Vector3.Angle(Vector3.up, view.up), 3, key + ": the view did not return");
            }
        }

        [UnityTest]
        public IEnumerator NobodyStandsOnZombies()
        {
            var place = OpenPlace();
            for (var i = 0; i < 6; i++) yield return SpawnZombie(place + new Vector3(i % 3 - 1, 0, i / 3) * .8f, _ => { });
            Place(place + Vector3.back * 6);
            yield return null;
            Player.Motor.SetLocalControl(false);
            Player.transform.position = place + new Vector3(0, 3.5f, .4f);
            Player.Motor.SetLocalControl(true);
            Hold(Key.Space);
            for (var time = 0f; time < 1.5f; time += Time.deltaTime)
            {
                yield return null;
                Assert.IsTrue(!Player.Motor.IsGrounded || Player.transform.position.y < place.y + .3f, $"Stood on a zombie {Player.transform.position.y - place.y} m above the street");
                if (Player.Motor.IsGrounded) break;
            }
            Hold();
            Assert.Less(Player.transform.position.y, place.y + .3f, "The body stayed above the zombies");
            yield return null;
        }

        /// <summary>The eyes move while the head turns, so the angle is corrected over a few frames.</summary>
        static IEnumerator LookAt(Vector3 point)
        {
            for (var i = 0; i < 10; i++)
            {
                var offset = point - Player.Look.View.origin;
                var distance = new Vector2(offset.x, offset.z).magnitude;
                Player.Look.Recoil(Mathf.Atan2(offset.y, distance) * Mathf.Rad2Deg - Player.Look.Pitch, 0);
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator EveryLadderLeadsUpAndDown()
        {
            Give();
            foreach (var ladder in Object.FindObjectsByType<Ladder>().OrderBy(ladder => ladder.Bottom))
            {
                var name = $"the ladder at {ladder.transform.position}";
                var foot = ladder.HangPoint(ladder.Bottom + .5f, .9f);
                // A ladder without a floor below it is reached with a jump from a neighbouring roof.
                var hanging = !Physics.Raycast(foot, Vector3.down, 1.5f, GameLayers.WorldMask);
                Place(hanging ? foot + Vector3.up * 2 : foot, ladder.transform.eulerAngles.y);
                yield return Seconds(hanging ? .05f : .5f);
                Assert.IsNotNull(Player.Interactor.Target, name + " cannot be used");
                yield return Tap(Key.E);
                yield return Until(() => Player.Motor.HandsBusy, 2, "climbing " + name);
                Hold(Key.W);
                yield return Until(() => !Player.Motor.HandsBusy, 15, "the top of " + name);
                Hold();
                yield return Seconds(1);
                Assert.Greater(Player.transform.position.y, ladder.Top - 1.5f, "Fell from " + name);
                if (hanging) continue;

                Place(ladder.HangPoint(ladder.Top, -1.2f), ladder.transform.eulerAngles.y + 180);
                yield return Seconds(.5f);
                yield return LookAt(ladder.HangPoint(ladder.Top - .3f, 0));
                Assert.IsNotNull(Player.Interactor.Target, name + " cannot be used from above");
                yield return Tap(Key.E);
                yield return Until(() => Player.Motor.HandsBusy, 2, "climbing down " + name);
                yield return Seconds(.5f);
                Hold(Key.S);
                yield return Until(() => !Player.Motor.HandsBusy, 15, "the foot of " + name);
                Hold();
                yield return Seconds(.5f);
                Assert.Less(Player.transform.position.y, ladder.Bottom + 1, "Did not climb down " + name);
                Assert.AreEqual(100, Player.Health, "Hurt by " + name);
            }
        }

        [UnityTest]
        public IEnumerator NobodyWalksThroughALadder()
        {
            Give();
            foreach (var ladder in StreetLadders())
            {
                var name = $"the ladder at {ladder.transform.position}";
                Place(ladder.HangPoint(ladder.Bottom + .3f, 1.5f), ladder.transform.eulerAngles.y);
                yield return Seconds(.5f);
                var height = Player.transform.position.y;
                Hold(Key.W);
                yield return Seconds(1.5f);
                Hold();
                var offset = Vector3.Dot(Player.transform.position - ladder.HangPoint(0, 0), ladder.transform.forward);
                Assert.Less(offset, -.5f, "Walked into " + name);
                Assert.AreEqual(height, Player.transform.position.y, .15f, "Stepped on " + name);
                Assert.IsNotNull(Player.Interactor.Target, name + " cannot be used from there");
            }
        }

        [UnityTest]
        public IEnumerator StairsLeadToTheUpperFloor()
        {
            Give();
            var houses = Object.FindObjectsByType<Transform>().Where(part => part.name == "House_TwoStorey").ToArray();
            Assert.IsNotEmpty(houses);
            foreach (var house in houses)
            {
                Assert.IsTrue(FindUpperFloor(house, out var path), $"No way up in the house at {house.position}");
                Place(path.corners[0]);
                yield return Seconds(.3f);
                foreach (var corner in path.corners.Skip(1).Select(AwayFromEdge))
                {
                    var left = 600;
                    while (Flat(corner - Player.transform.position).magnitude > .25f)
                    {
                        Assert.Greater(left--, 0, $"Stuck at {Player.transform.position} on the way to {corner}");
                        Player.transform.rotation = Quaternion.LookRotation(Flat(corner - Player.transform.position));
                        Hold(Key.W);
                        yield return null;
                    }
                }
                Hold();
                yield return Seconds(.3f);
                Assert.AreEqual(path.corners[^1].y, Player.transform.position.y, .4f);
            }
        }

        static Vector3 Flat(Vector3 offset) => new(offset.x, 0, offset.z);

        /// <summary>Paths touch the corners that they go around, but a player walks beside them.</summary>
        static Vector3 AwayFromEdge(Vector3 corner)
        {
            const float gap = .5f;
            return NavMesh.FindClosestEdge(corner, out var edge, NavMesh.AllAreas) && edge.distance < gap &&
                   NavMesh.SamplePosition(corner + edge.normal * gap, out var ground, gap, NavMesh.AllAreas) ? ground.position : corner;
        }

        /// <summary>Looks for a way from the street to a floor above it, inside a house.</summary>
        static bool FindUpperFloor(Transform house, out NavMeshPath path)
        {
            path = new NavMeshPath();
            var bounds = house.GetComponentInChildren<Renderer>().bounds;
            var street = NavMesh.SamplePosition(OpenPlace(), out var start, 2, NavMesh.AllAreas) ? start.position : Vector3.zero;
            for (var x = bounds.min.x + 1; x < bounds.max.x - 1; x += .5f)
                for (var z = bounds.min.z + 1; z < bounds.max.z - 1; z += .5f)
                {
                    if (!NavMesh.SamplePosition(new Vector3(x, street.y + 3.5f, z), out var floor, 1, NavMesh.AllAreas)) continue;
                    if (!NavMesh.SamplePosition(new Vector3(x, street.y + .3f, z), out var ground, .6f, NavMesh.AllAreas)) continue;
                    if (NavMesh.CalculatePath(ground.position, floor.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete) return true;
                }
            return false;
        }

        [UnityTest]
        public IEnumerator BumpingTheHeadEndsAHeldJump()
        {
            Give();
            var ceiling = GameObject.CreatePrimitive(PrimitiveType.Cube);
            ceiling.layer = GameLayers.World;
            ceiling.transform.position = OpenPlace() + Vector3.up * 3;
            ceiling.transform.localScale = new Vector3(4, 1, 4);
            Place(OpenPlace());
            yield return Seconds(.5f);
            Hold(Key.Space);
            var jumps = 0;
            var grounded = true;
            for (var frame = 0; frame < 120; frame++)
            {
                yield return null;
                if (grounded && !Player.Motor.IsGrounded) jumps++;
                grounded = Player.Motor.IsGrounded;
            }
            Assert.AreEqual(1, jumps, "Jumps while the key was held");
            Hold();
            yield return Seconds(.2f);
            yield return Tap(Key.Space);
            yield return Until(() => !Player.Motor.IsGrounded, .5f, "a new jump");
        }

        /// <summary>Hangs the player on a ladder that starts at street level.</summary>
        IEnumerator Climb(Ladder ladder, float seconds)
        {
            Place(ladder.HangPoint(ladder.Bottom + .5f, .9f), ladder.transform.eulerAngles.y);
            yield return Seconds(.5f);
            yield return Tap(Key.E);
            yield return Until(() => Player.Motor.HandsBusy, 2, "the ladder");
            Hold(Key.W);
            yield return Seconds(seconds);
            Hold();
            yield return Seconds(.3f);
        }

        static Ladder[] StreetLadders() => Object.FindObjectsByType<Ladder>().OrderBy(ladder => ladder.Bottom)
            .Where(ladder => NavMesh.SamplePosition(ladder.HangPoint(ladder.Bottom, 1), out _, 1, NavMesh.AllAreas)).ToArray();

        [UnityTest]
        public IEnumerator ZombiesReachAPlayerOnALadder()
        {
            Give();
            var ladder = StreetLadders()[0];
            yield return Climb(ladder, .1f);
            ZombieAgent zombie = null;
            yield return SpawnZombie(ladder.HangPoint(ladder.Bottom, 1.8f), found => zombie = found);
            zombie.Hear(Player);
            yield return Until(() => Player.Health < 100, 8, "a hit on the ladder");
            Assert.IsTrue(Player.Motor.HandsBusy);
        }

        [UnityTest]
        public IEnumerator LeavesALadderAmongZombiesOnTheSameSide()
        {
            Give();
            foreach (var ladder in StreetLadders())
            foreach (var key in new[] { Key.S, Key.Space })
            {
                yield return Climb(ladder, .1f);
                var crowd = new List<ZombieAgent>();
                foreach (var offset in new[] { Vector3.zero, ladder.transform.right * .7f, ladder.transform.right * -.7f, ladder.transform.forward * -.5f })
                    yield return SpawnZombie(ladder.HangPoint(ladder.Bottom, .8f) + offset, crowd.Add);
                Hold(key);
                for (var frame = 0; frame < 90 && Player.IsAlive; frame++)
                {
                    yield return null;
                    var offset = Player.transform.position - ladder.transform.position;
                    Assert.Less(Vector3.Dot(offset, ladder.transform.forward), 0, $"Crossed the wall of the ladder at {ladder.transform.position} with {key}");
                }
                Hold();
                foreach (var zombie in crowd) zombie.NetworkObject.Despawn();
                Player.ConsumeRpc(Items.Find("Bandage").Id);
                Player.ConsumeRpc(Items.Find("Bandage").Id);
                yield return Seconds(.2f);
            }
        }
    }
}
