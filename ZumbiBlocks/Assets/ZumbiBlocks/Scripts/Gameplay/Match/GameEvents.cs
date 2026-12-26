using System;
using UnityEngine;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Moments of a match that other code can react to, mainly mods. An error in one listener is reported and does not reach the
    /// game or the other listeners.
    /// </summary>
    public static class GameEvents
    {
        /// <summary>The scene of a match is ready on this computer. The first wave still waits for the host.</summary>
        public static event Action MatchLoaded;
        /// <summary>The host started the match. Runs on all computers that were there.</summary>
        public static event Action MatchStarted;
        /// <summary>A wave began. Receives its number and runs on all computers.</summary>
        public static event Action<int> WaveStarted;
        /// <summary>This computer left the match, no matter how it ended.</summary>
        public static event Action MatchLeft;

        /// <summary>A zombie appeared. Runs on all computers.</summary>
        public static event Action<ZombieAgent> ZombieSpawned;
        /// <summary>A zombie was killed. The player is null when nobody did it. Only runs on the server.</summary>
        public static event Action<ZombieAgent, PlayerAvatar> ZombieKilled;

        /// <summary>A player appeared. Runs on all computers.</summary>
        public static event Action<PlayerAvatar> PlayerSpawned;
        /// <summary>A player fell, was revived or died. Runs on all computers.</summary>
        public static event Action<PlayerAvatar, LifeState> PlayerLifeChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetState()
        {
            MatchLoaded = MatchStarted = MatchLeft = null;
            WaveStarted = null;
            ZombieSpawned = null;
            ZombieKilled = null;
            PlayerSpawned = null;
            PlayerLifeChanged = null;
        }

        static void Raise(Delegate listeners, Action<Delegate> call)
        {
            if (listeners == null) return;
            foreach (var listener in listeners.GetInvocationList())
            {
                try
                {
                    call(listener);
                }
                catch (Exception error)
                {
                    Debug.LogException(error);
                }
            }
        }

        internal static void RaiseMatchLoaded() => Raise(MatchLoaded, listener => ((Action)listener)());
        internal static void RaiseMatchStarted() => Raise(MatchStarted, listener => ((Action)listener)());
        internal static void RaiseWaveStarted(int wave) => Raise(WaveStarted, listener => ((Action<int>)listener)(wave));
        internal static void RaiseMatchLeft() => Raise(MatchLeft, listener => ((Action)listener)());
        internal static void RaiseZombieSpawned(ZombieAgent zombie) => Raise(ZombieSpawned, listener => ((Action<ZombieAgent>)listener)(zombie));
        internal static void RaiseZombieKilled(ZombieAgent zombie, PlayerAvatar killer) => Raise(ZombieKilled, listener => ((Action<ZombieAgent, PlayerAvatar>)listener)(zombie, killer));
        internal static void RaisePlayerSpawned(PlayerAvatar player) => Raise(PlayerSpawned, listener => ((Action<PlayerAvatar>)listener)(player));
        internal static void RaisePlayerLifeChanged(PlayerAvatar player, LifeState life) => Raise(PlayerLifeChanged, listener => ((Action<PlayerAvatar, LifeState>)listener)(player, life));
    }
}
