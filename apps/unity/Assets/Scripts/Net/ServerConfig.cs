using UnityEngine;

namespace Sokak.Net
{
    /// <summary>Server endpoint; a PlayerPrefs override lets tests and dev builds point elsewhere.</summary>
    public static class ServerConfig
    {
        public const string Key = "sokak.server";
        public const string Production = "wss://okey.shivassai.com";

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
