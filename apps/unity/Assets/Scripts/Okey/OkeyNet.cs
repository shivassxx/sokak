using System.Collections.Generic;
using System.Linq;

namespace Sokak.Okey
{
    /// <summary>Table message names (KMSG in packages/shared/src/kahveProtocol.ts) and OkeyAction payloads.</summary>
    public static class OkeyNet
    {
        public const string Sit = "sit";
        public const string Stand = "stand";
        public const string TableConfig = "tableConfig";
        public const string TableStart = "tableStart";
        public const string TableBot = "tableBot";
        public const string Action = "okey";
        public const string Hand = "hand";
        public const string Event = "okeyEvent";
        public const string Error = "okeyError";
        public const string QuickSeat = "quickSeat";
        public const string FillBots = "fillBots";
        public const string Resync = "resync";

        static Dictionary<string, object> A(string t) => new Dictionary<string, object> { ["t"] = t };
        static Dictionary<string, object> A(string t, string k, object v) => new Dictionary<string, object> { ["t"] = t, [k] = v };

        public static Dictionary<string, object> Draw() => A("draw");
        public static Dictionary<string, object> Take() => A("take");
        public static Dictionary<string, object> PutBack() => A("putBack");
        public static Dictionary<string, object> Discard(int tile) => A("discard", "tile", tile);
        public static Dictionary<string, object> Finish(int tile) => A("finish", "tile", tile);
        public static Dictionary<string, object> Show() => A("show");
        public static Dictionary<string, object> Accuse() => A("accuse");
        public static Dictionary<string, object> DeckEmpty() => A("deckEmpty");
        public static Dictionary<string, object> Open(List<List<int>> groups) => A("open", "groups", groups.Select(g => g.ToArray()).ToArray());
        public static Dictionary<string, object> Lay(IList<int> tiles) => A("lay", "tiles", tiles.ToArray());

        public static Dictionary<string, object> Add(int tile, int meld)
        {
            var d = A("add", "tile", tile);
            d["meld"] = meld;
            return d;
        }

        public static Dictionary<string, object> Swap(int tile, int meld)
        {
            var d = A("swap", "tile", tile);
            d["meld"] = meld;
            return d;
        }

        public static Dictionary<string, object> Steal(int tile, int pile)
        {
            var d = A("steal", "tile", tile);
            d["pile"] = pile;
            return d;
        }

        /// <summary>Host settings; null fields are left out (the server ignores missing ones).</summary>
        public static Dictionary<string, object> Config(string variant = null, int? bet = null, int? hands = null)
        {
            var d = new Dictionary<string, object>();
            if (variant != null) d["variant"] = variant;
            if (bet.HasValue) d["bet"] = bet.Value;
            if (hands.HasValue) d["hands"] = hands.Value;
            return d;
        }
    }
}
