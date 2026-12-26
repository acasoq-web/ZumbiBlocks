using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using NUnit.Framework;
using Unity.Netcode.Transports.UTP;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using ZumbiBlocks.Core;
using ZumbiBlocks.Gameplay;
using ZumbiBlocks.Mods;

namespace ZumbiBlocks.Tests
{
    /// <summary>Checks what the game does with an online service, using one that never leaves this machine.</summary>
    public class OnlineTests : MatchTest
    {
        class LocalService : IOnlineService
        {
            const ushort Port = 50571;

            public readonly TaskCompletionSource<bool> answer = new();
            public readonly List<SessionInfo> found = new();
            public bool searching, inMatch, locked;
            public string requested = "";

            public IReadOnlyList<SessionInfo> Sessions => found;
            public event Action SessionsChanged;
            public string Status { get; set; } = "";
            public string JoinCode => inMatch ? "ABC123" : "";
            public string Account => "host";

            public void StartSearching() => searching = true;
            public void StopSearching() => searching = false;
            public void Refresh() => SessionsChanged?.Invoke();

            public Task HostAsync(UnityTransport transport, ServerSettings settings, string map, IReadOnlyList<ModReference> mods, CancellationToken cancel) => Enter(transport, "host", cancel);
            public Task JoinAsync(UnityTransport transport, string id, CancellationToken cancel) => Enter(transport, id, cancel);
            public Task JoinWithCodeAsync(UnityTransport transport, string code, CancellationToken cancel) => Enter(transport, code, cancel);

            async Task Enter(UnityTransport transport, string request, CancellationToken cancel)
            {
                requested = request;
                await answer.Task;
                cancel.ThrowIfCancellationRequested();
                transport.SetConnectionData("127.0.0.1", Port);
                inMatch = true;
            }

            public void SetLocked(bool value) => locked = value;
            public void Remove(string account) { }
            public void Leave() => inMatch = false;
        }

        static GameSession Session => GameSession.Instance;

        static ServerSettings Settings => new() { name = "Test server", online = true };

        LocalService service;

        IEnumerator OpenMenu()
        {
            yield return LeaveToMenu();
            GameSession.Online = service = new LocalService();
            Session.ResetBrowser();
            yield return Press("menu.back");
        }

        [UnityTest]
        public IEnumerator HostingWaitsForTheService()
        {
            yield return OpenMenu();
            Session.StartServer(Settings);
            yield return Seconds(.2f);
            Assert.AreEqual(SessionState.Connecting, Session.State);
            Assert.AreEqual("", Session.JoinCode);
            service.answer.SetResult(true);
            yield return Until(() => Session.State == SessionState.Playing && Player != null && Player.IsAlive, 60, "the match");
            Assert.IsTrue(Session.IsOnline);
            Session.Password = "secret";
            Assert.IsTrue(service.locked);
            yield return Tap(UnityEngine.InputSystem.Key.Escape);
            yield return Seconds(.1f);
            Assert.IsTrue(IsShown("ABC123"));
            Session.Leave();
            yield return Until(() => Session.State == SessionState.Menu, 20, "the menu");
            Assert.IsFalse(service.inMatch);
            Assert.IsFalse(Session.IsOnline);
        }

        [UnityTest]
        public IEnumerator GivingUpStopsTheRequest()
        {
            yield return OpenMenu();
            Session.JoinWithCode("ABC123", "");
            yield return Seconds(.2f);
            Assert.AreEqual("ABC123", service.requested);
            yield return Press("connect.cancel");
            yield return Until(() => Session.State == SessionState.Menu, 5, "the menu");
            service.answer.SetResult(true);
            yield return Seconds(.5f);
            Assert.AreEqual(SessionState.Menu, Session.State);
            Assert.IsFalse(service.inMatch);
            Assert.AreEqual("", Session.LastError);
        }

        [UnityTest]
        public IEnumerator FailuresAreExplained()
        {
            yield return OpenMenu();
            Session.Join(new SessionInfo { onlineId = "42", name = "Far away" }, "");
            Assert.AreEqual("42", service.requested);
            service.answer.SetException(new OnlineException("error.refused"));
            yield return Until(() => Session.State == SessionState.Menu, 5, "the menu");
            yield return Seconds(.2f);
            Assert.IsTrue(IsShown(Texts.Get("error.refused")));
        }

        [UnityTest]
        public IEnumerator ListShowsBothKindsOfMatches()
        {
            yield return OpenMenu();
            service.Status = "servers.searching";
            yield return Press("menu.start");
            yield return Press("menu.join");
            Assert.IsTrue(service.searching);
            Assert.IsTrue(IsShown(Texts.Get("servers.searching")));
            service.Status = "";
            service.found.Add(new SessionInfo { onlineId = "42", name = "Far away", players = 3, limit = GameVersion.MaxPlayers });
            service.Refresh();
            yield return null;
            Assert.IsTrue(IsShown("Far away"));
            Assert.AreEqual(1, Screen.Query<Label>(className: "cell-place").ToList().Count(label => label.text == Texts.Get("servers.internet")));
            yield return Press("menu.back");
            Assert.IsFalse(service.searching);
        }
    }
}
