using System.Text.RegularExpressions;
using NUnit.Framework;
using Sokak.Net;
using UnityEngine;

namespace Sokak.Tests.Editor
{
    public class NetTests
    {
        [SetUp]
        public void Clear() => PlayerPrefs.DeleteKey(DeviceToken.Key);

        [Test]
        public void DeviceToken_IsHex32()
        {
            Assert.That(Regex.IsMatch(DeviceToken.Get(), "^[0-9a-f]{32}$"));
        }

        [Test]
        public void DeviceToken_IsStableAcrossCalls()
        {
            var first = DeviceToken.Get();
            PlayerPrefs.Save();
            Assert.AreEqual(first, DeviceToken.Get());
        }

        [Test]
        public void DeviceToken_ReplacesMalformedValue()
        {
            PlayerPrefs.SetString(DeviceToken.Key, "not-a-token");
            Assert.That(Regex.IsMatch(DeviceToken.Get(), "^[0-9a-f]{32}$"));
        }

        [Test]
        public void JoinOptions_KeepsTurkishName()
        {
            var o = JoinOptionsBuilder.Build("Çağrı Şen", "0123456789abcdef0123456789abcdef", 3);
            Assert.AreEqual("Çağrı Şen", o["name"]);
            Assert.AreEqual("0123456789abcdef0123456789abcdef", o["device"]);
            Assert.AreEqual(3, o["avatar"]);
        }

        [Test]
        public void ServerUrl_DefaultsToProduction()
        {
            PlayerPrefs.DeleteKey(ServerConfig.Key);
            Assert.AreEqual("wss://okey.shivassai.com", ServerConfig.Url);
        }
    }
}
