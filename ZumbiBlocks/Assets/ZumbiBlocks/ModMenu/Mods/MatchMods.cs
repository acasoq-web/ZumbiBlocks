using System.Collections;
using Unity.Netcode;
using UnityEngine;
using ZumbiBlocks.Core;
using ZumbiBlocks.Data;
using ZumbiBlocks.Gameplay;

namespace ZumbiBlocks.ModMenu
{
    /// <summary>Waves, money, supplies, placed objects and the time of day.</summary>
    class MatchMods
    {
        readonly ModSettings settings;
        readonly MatchRules rules;
        DayNightCycle cycle;

        public MatchMods(ModSettings settings, MatchRules rules)
        {
            this.settings = settings;
            this.rules = rules;
        }

        /// <summary>A stopped clock stays stopped in the next match.</summary>
        public void Update()
        {
            if (!PlayerMods.IsHost || DayNightCycle.Instance == cycle) return;
            cycle = DayNightCycle.Instance;
            if (settings.freezeTime) TimeOfDay = settings.stoppedTime;
        }

        // ---------------------------------------------------------------- match

        public static void Begin()
        {
            if (MatchController.Instance != null) MatchController.Instance.Begin();
        }

        public static void StartWave(int number)
        {
            if (!PlayerMods.IsHost) return;
            Begin();
            var match = MatchController.Instance;
            match.wave.Value = number;
            match.waitingZombies = GameContent.Active.Match.ZombiesInWave(number);
            match.waveTime = 0;
        }

        /// <summary>Leaves the match, if there is one, and starts a new solo match.</summary>
        public static IEnumerator Restart()
        {
            var session = GameSession.Instance;
            session.Leave();
            while (session.State != SessionState.Menu) yield return null;
            session.DismissSummary();
            yield return null;
            session.StartSolo();
        }

        public static void AddMoney(int amount)
        {
            if (PlayerMods.IsHost && PlayerSession.Local != null)
            {
                PlayerSession.Local.AddMoney(Mathf.Max(amount, -PlayerSession.Local.Money));
                return;
            }
            if (GameSession.Instance == null || GameSession.Instance.State != SessionState.Menu) return;
            ProfileStore.Current.money = Mathf.Max(0, ProfileStore.Current.money + amount);
            ProfileStore.Save();
        }

        // ---------------------------------------------------------------- objects

        public static void DropSupplies(bool atAim)
        {
            if (!PlayerMods.IsHost) return;
            if (!atAim) LootDirector.Instance.DropSupplies();
            else if (PlayerMods.TryAim(out var point)) Create(GameContent.Active.SupplyDrop, point + Vector3.up * 30);
        }

        public static void PlaceCrate()
        {
            if (PlayerMods.IsHost && PlayerMods.TryAim(out var point)) LootDirector.Instance.SpawnCrate(point + Vector3.up * .3f);
        }

        /// <summary>Puts a barricade, trap or mine where the player is looking.</summary>
        public static void PlaceObject(DeployableDefinition item)
        {
            if (!PlayerMods.IsHost || !PlayerMods.TryAim(out var point)) return;
            var turn = PlayerMods.Alive != null ? PlayerMods.Alive.transform.eulerAngles.y : 0;
            var placed = Object.Instantiate(item.PlacedPrefab, point, Quaternion.Euler(0, turn, 0));
            placed.GetComponent<Deployable>().Owner = PlayerSession.Local.OwnerClientId;
            placed.GetComponent<NetworkObject>().Spawn(true);
        }

        static void Create(GameObject prefab, Vector3 position) =>
            Object.Instantiate(prefab, position, Quaternion.identity).GetComponent<NetworkObject>().Spawn(true);

        /// <summary>Removes loose items, crates and placed objects.</summary>
        public static void CleanUp()
        {
            if (!PlayerMods.IsHost) return;
            foreach (var body in Object.FindObjectsByType<NetworkObject>(FindObjectsInactive.Exclude))
                if (body.IsSpawned && (body.GetComponent<Collectable>() || body.GetComponent<Deployable>() || body.GetComponent<SupplyDrop>())) body.Despawn();
        }

        // ---------------------------------------------------------------- time of day

        public float TimeOfDay
        {
            get => DayNightCycle.Instance != null ? DayNightCycle.Instance.TimeOfDay : 0;
            set
            {
                if (!PlayerMods.IsHost) return;
                settings.stoppedTime = Mathf.Repeat(value, 1);
                DayNightCycle.Instance.SetClock(settings.stoppedTime, settings.freezeTime ? 0 : rules.dayLength);
            }
        }

        public void FreezeTime(bool frozen)
        {
            settings.freezeTime = frozen;
            TimeOfDay = TimeOfDay;
        }
    }
}
