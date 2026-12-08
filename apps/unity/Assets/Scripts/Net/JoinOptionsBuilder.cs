using System.Collections.Generic;

namespace Sokak.Net
{
    /// <summary>Builds the KahvehaneRoom join options (see packages/shared JoinOptions).</summary>
    public static class JoinOptionsBuilder
    {
        public static Dictionary<string, object> Build(string name, string device, int avatar) =>
            new Dictionary<string, object> { { "name", name }, { "device", device }, { "avatar", avatar } };
    }
}
