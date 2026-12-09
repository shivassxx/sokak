using UnityEngine;

namespace Sokak.Net
{
    /// <summary>Server endpoint; a PlayerPrefs override lets tests and dev builds point elsewhere.</summary>
    public static class ServerConfig
    {
        public const string Key = "sokak.server";
        public const string Production = "wss://okey.shivassai.com";

        /// <summary>The lobby API sits on the game server's host: wss → https, ws → http.</summary>
        public static string HttpBase(string serverUrl)
        {
            var u = (serverUrl ?? "").TrimEnd('/');
            if (u.StartsWith("wss://")) return "https://" + u.Substring(6);
            if (u.StartsWith("ws://")) return "http://" + u.Substring(5);
            return u;
        }

        public static string Url
        {
            get
            {
                var u = PlayerPrefs.GetString(Key, "");
                return string.IsNullOrEmpty(u) ? Production : u;
            }
        }
    }
}
