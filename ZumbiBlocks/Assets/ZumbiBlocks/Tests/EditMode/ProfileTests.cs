using System.IO;
using NUnit.Framework;
using ZumbiBlocks.Core;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.Tests
{
    public class ProfileTests
    {
        string file;

        [SetUp]
        public void UseTemporaryFile()
        {
            file = Path.GetTempFileName();
            File.Delete(file);
            ProfileStore.UseFile(file);
        }

        [TearDown]
        public void RestoreFile()
        {
            ProfileStore.UseFile(null);
            File.Delete(file);
        }

        [Test]
        public void ANewProfileHasTheStartingItems()
        {
            Assert.AreEqual(ProfileStore.StartingItems[0], ProfileStore.Current.loadout[0]);
            Assert.AreEqual(PlayerProfile.SlotCount, ProfileStore.Current.loadout.Length);
        }

        [Test]
        public void SavedValuesAreLoadedAgain()
        {
            ProfileStore.Current.money = 1234;
            ProfileStore.Current.appearance.beard = -1;
            ProfileStore.Save();
            ProfileStore.UseFile(file);
            Assert.AreEqual(1234, ProfileStore.Current.money);
            Assert.AreEqual(-1, ProfileStore.Current.appearance.beard);
        }

        [Test]
        public void ADamagedFileIsReplacedByANewProfile()
        {
            File.WriteAllText(file, "{ broken");
            UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
            ProfileStore.UseFile(file);
            Assert.AreEqual(ProfileStore.StartingItems[0], ProfileStore.Current.loadout[0]);
        }

        [Test]
        public void ConnectionDataSurvivesTheNetwork()
        {
            ProfileStore.Current.playerName = "Zoe";
            var payload = ConnectionPayload.Parse(ConnectionPayload.FromProfile("secret", "account").ToBytes());
            Assert.AreEqual("Zoe", payload.playerName);
            Assert.AreEqual("secret", payload.password);
        }

        [TestCase(new byte[0])]
        [TestCase(new byte[] { 1, 2, 3, 255 })]
        public void InvalidConnectionDataIsRefused(byte[] data) => Assert.IsNull(ConnectionPayload.Parse(data));

        [TestCase("127.0.0.1", true)]
        [TestCase(" localhost ", true)]
        [TestCase("", false)]
        [TestCase("not an address", false)]
        public void AddressesAreChecked(string text, bool valid) => Assert.AreEqual(valid, AddressResolver.TryResolve(text, out _));
    }
}
