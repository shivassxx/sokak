using System;
using System.Threading.Tasks;
using Colyseus;
using Sokak.Net.State;
using UnityEngine;

namespace Sokak.Net
{
    public static class KahveConnection
    {
        public const string RoomName = "kahvehane";

        public static ColyseusClient CreateClient(string url)
        {
            var uri = new Uri(url);
            var secure = uri.Scheme == "wss" || uri.Scheme == "https";
            var settings = ScriptableObject.CreateInstance<ColyseusSettings>();
            settings.colyseusServerAddress = uri.Host + uri.AbsolutePath.TrimEnd('/');
            // Uri reports -1 for schemes it has no default port for (ws/wss on some runtimes).
            settings.colyseusServerPort = uri.Port > 0 && !uri.IsDefaultPort ? uri.Port.ToString() : "";
            settings.useSecureProtocol = secure;
            return new ColyseusClient(settings);
        }

        public static Task<ColyseusRoom<KahveState>> JoinAsync(string name, int avatar = 0) =>
            CreateClient(ServerConfig.Url)
                .JoinOrCreate<KahveState>(RoomName, JoinOptionsBuilder.Build(name, DeviceToken.Get(), avatar));

        /// <summary>A given salon (a friend's): fails if it is gone or full.</summary>
        public static Task<ColyseusRoom<KahveState>> JoinByIdAsync(string roomId, string name, int avatar = 0, string device = null) =>
            CreateClient(ServerConfig.Url)
                .JoinById<KahveState>(roomId, JoinOptionsBuilder.Build(name, device ?? DeviceToken.Get(), avatar));
    }
}
