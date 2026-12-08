using System.Security.Cryptography;
using System.Text.RegularExpressions;
using UnityEngine;

namespace Sokak.Net
{
    /// <summary>Anonymous wallet key: 32 lowercase hex chars, same format and key as the web client.</summary>
    public static class DeviceToken
    {
        public const string Key = "sokak.device";
        static readonly Regex Valid = new Regex("^[0-9a-f]{32}$");

        public static string Get()
        {
            var t = PlayerPrefs.GetString(Key, "");
            if (Valid.IsMatch(t)) return t;
            var bytes = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(bytes);
            t = System.BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
            PlayerPrefs.SetString(Key, t);
            PlayerPrefs.Save();
            return t;
        }
    }
}
