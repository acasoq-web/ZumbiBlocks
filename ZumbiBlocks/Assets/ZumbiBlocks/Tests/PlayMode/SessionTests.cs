using System.Collections;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.Tests
{
    public class SessionTests : MatchTest
    {
        [UnityTest]
        public IEnumerator EnterStartsTheFirstWave()
        {
            Assert.IsTrue(IsShown(Texts.Get("hud.press")));
            yield return Tap(Key.Enter);
            yield return Until(() => MatchController.Instance.Wave == 1, 5, "the first wave");
            yield return Until(() => ZombieDirector.Instance.Zombies.Count > 0, 5, "the zombies");
            yield return Seconds(1);
            Assert.AreEqual(GameContent.Active.Match.ZombiesInWave(1), ZombieDirector.Instance.Zombies.Count);
            Assert.IsTrue(IsShown(Texts.Get("wave.title", 1)));
        }

        [UnityTest]
        public IEnumerator DeathEndsASoloMatch()
        {
            MatchController.Instance.Begin();
            yield return Seconds(1);
            PlayerSession.Local.AddMoney(25);
            Player.TakeDamage(1000, false);
            Assert.AreEqual(LifeState.Downed, Player.Life);
            yield return Until(() => GameSession.Instance.State == SessionState.Menu, 60, "the end of the match");
            yield return Seconds(.2f);
            Assert.AreEqual("Menu", SceneManager.GetActiveScene().name);
            Assert.AreEqual(25, ProfileStore.Current.money);
            Assert.IsTrue(IsShown(Texts.Get("result.everyone")));
            yield return Press("menu.back");
            Assert.IsFalse(IsShown(Texts.Get("result.everyone")));
        }

        [UnityTest]
        public IEnumerator ViewFallsWithTheBodyAndRests()
        {
            MatchController.Instance.Begin();
            Player.Look.Recoil(-40, 0);
            yield return Seconds(1);
            Player.TakeDamage(1000, false);
            var view = GameCamera.Instance.transform;
            var last = view.rotation;
            float turned = 0, turnedAtRest = 0;
            // The match closes four seconds after the last player falls.
            for (var time = 0f; time < 3.6f; time += Time.deltaTime)
            {
                yield return null;
                var turn = Quaternion.Angle(last, view.rotation);
                last = view.rotation;
                turned += turn;
                if (time > 2.8f) turnedAtRest += turn;
            }
            Assert.Less(turned, 500, "The view spins");
            Assert.Less(turnedAtRest, 5, "The view does not come to rest");
            Assert.Greater(view.forward.y, .7f, "The body did not fall on its back");
            var body = Object.FindAnyObjectByType<DownedBody>().GetComponent<CharacterRig>();
            Assert.Less(Vector3.Distance(view.position, body.EyePosition), .05f, "The view left the face");
            Assert.Less(body.Head.position.y - Player.transform.position.y, 1, "The body is still standing");
        }

        [UnityTest]
        public IEnumerator PauseMenuLeavesTheMatch()
        {
            yield return Tap(Key.Escape);
            yield return Seconds(.1f);
            yield return Press("pause.leave");
            yield return Press("common.yes");
            yield return Until(() => GameSession.Instance.State == SessionState.Menu, 20, "the menu");
        }

        [UnityTest]
        public IEnumerator NothingOfTheMatchStaysInTheMenu()
        {
            Give("AK47");
            Place(OpenPlace());
            yield return Seconds(1);
            HoldMouse(true);
            yield return Seconds(1);
            EffectPlayer.Play(EffectNames.Explosion, Player.transform.position + Vector3.forward * 5, Quaternion.identity);
            Assert.IsNotEmpty(Leftovers<CasingEjector, Rigidbody>(), "The weapon threw no casings out");
            Assert.IsNotEmpty(Leftovers<EffectPlayer, ParticleSystem>(), "No effect is on show");
            GameSession.Instance.Leave();
            yield return Until(() => SceneManager.GetActiveScene().name == GameSession.MenuScene, 20, "the menu");
            HoldMouse();
            yield return null;
            Assert.IsEmpty(Leftovers<CasingEjector, Rigidbody>(), "Casings fall in the menu");
            Assert.IsEmpty(Leftovers<EffectPlayer, ParticleSystem>(), "Effects go on in the menu");
            Assert.IsFalse(Leftovers<SoundPlayer, AudioSource>().Any(source => source.isPlaying), "Sounds go on in the menu");
        }

        static TPart[] Leftovers<TSystem, TPart>() where TSystem : Component where TPart : Component =>
            Object.FindAnyObjectByType<TSystem>().GetComponentsInChildren<TPart>();

        [UnityTest]
        public IEnumerator EveryMenuPageOpens()
        {
            yield return LeaveToMenu();
            yield return Press("menu.back");
            foreach (var path in new[]
                     {
                         "menu.start menu.create", "menu.start menu.join", "menu.start menu.direct", "menu.character character.shop",
                         "menu.character character.look", "menu.character character.organize", "menu.character character.reset",
                         "menu.mods mods.new", "menu.options options.controls options.keys", "menu.options options.sound", "menu.options options.graphics"
                     })
            {
                var pages = path.Split(' ');
                foreach (var page in pages) yield return Press(page);
                foreach (var _ in pages) yield return Press("menu.back");
                Assert.IsTrue(IsShown(Texts.Get("menu.author")), path);
            }
        }

        [UnityTest]
        public IEnumerator BuyingAndSellingChangeTheMoney()
        {
            yield return LeaveToMenu();
            yield return Press("menu.back");
            ProfileStore.Current.money = 200;
            yield return Press("menu.character");
            yield return Press("character.shop");
            yield return Press("shop.buy");
            Assert.AreEqual(200 - Items.Shop.Where(item => item is FirearmDefinition).Min(item => item.Price), ProfileStore.Current.money);
            Assert.AreEqual(3, ProfileStore.Current.loadout.Count(key => !string.IsNullOrEmpty(key)));
        }
    }
}
