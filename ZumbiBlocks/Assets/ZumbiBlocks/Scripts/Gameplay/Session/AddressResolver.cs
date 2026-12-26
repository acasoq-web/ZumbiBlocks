using System;
using System.Net;
using System.Net.Sockets;

namespace ZumbiBlocks.Gameplay
{
    /// <summary>Turns a typed address or host name into an IP address.</summary>
    public static class AddressResolver
    {
        public static bool TryResolve(string text, out string address)
        {
            address = "";
            text = text?.Trim() ?? "";
            if (text.Length == 0) return false;
            if (IPAddress.TryParse(text, out var parsed))
            {
                address = parsed.ToString();
                return true;
            }
            try
            {
                var found = Array.Find(Dns.GetHostAddresses(text), entry => entry.AddressFamily == AddressFamily.InterNetwork);
                address = found?.ToString() ?? "";
                return found != null;
            }
            catch (Exception error) when (error is SocketException or ArgumentException)
            {
                return false;
            }
        }
    }
}
