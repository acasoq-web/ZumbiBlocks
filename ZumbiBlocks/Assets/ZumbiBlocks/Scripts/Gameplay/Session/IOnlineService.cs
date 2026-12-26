using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Netcode.Transports.UTP;
using ZumbiBlocks.Core;
using ZumbiBlocks.Mods;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>
    /// Lists matches on the internet and connects their players without opening ports. The game also works without one.
    /// A service becomes available by setting <see cref="GameSession.Online"/> before the first scene loads.
    /// Its tasks end with an <see cref="OnlineException"/> when the service cannot do what was asked.
    /// </summary>
    public interface IOnlineService : ISessionBrowser
    {
        /// <summary>Text key that tells how the search is going, or empty when the list is complete.</summary>
        string Status { get; }
        /// <summary>Code that other players can type to join the current match, or empty.</summary>
        string JoinCode { get; }
        /// <summary>Identity of the local player in the service. Known once a match is created or joined.</summary>
        string Account { get; }

        /// <summary>
        /// Creates a match and sets the transport up to host it. The list shows the name of the map, which is empty for the
        /// city, and the mods that players need.
        /// </summary>
        Task HostAsync(UnityTransport transport, ServerSettings settings, string map, IReadOnlyList<ModReference> mods, CancellationToken cancel);
        /// <summary>Joins a match of the list and sets the transport up to connect to it.</summary>
        Task JoinAsync(UnityTransport transport, string id, CancellationToken cancel);
        /// <summary>Joins a match by its code and sets the transport up to connect to it.</summary>
        Task JoinWithCodeAsync(UnityTransport transport, string code, CancellationToken cancel);

        /// <summary>Shows in the list whether the hosted match has a password.</summary>
        void SetLocked(bool locked);
        /// <summary>Takes a player out of the hosted match.</summary>
        void Remove(string account);
        /// <summary>Leaves the current match. A hosted match disappears from the list.</summary>
        void Leave();
    }

    /// <summary>The online service could not do what was asked. Carries the text key of the reason.</summary>
    public class OnlineException : Exception
    {
        public string TextKey { get; }

        public OnlineException(string textKey, Exception cause = null) : base(textKey, cause) => TextKey = textKey;
    }
}
