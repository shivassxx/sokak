// 
// THIS FILE HAS BEEN GENERATED AUTOMATICALLY
// DO NOT CHANGE IT MANUALLY UNLESS YOU KNOW WHAT YOU'RE DOING
// 
// GENERATED USING @colyseus/schema 3.0.76
// 

using Colyseus.Schema;
#if UNITY_5_3_OR_NEWER
using UnityEngine.Scripting;
#endif

namespace Sokak.Net.State {
	public partial class KahveState : Schema {
#if UNITY_5_3_OR_NEWER
[Preserve]
#endif
public KahveState() { }
		[Type(0, "string")]
		public string name = default(string);

		[Type(1, "map", typeof(MapSchema<KPlayer>))]
		public MapSchema<KPlayer> players = null;

		[Type(2, "array", typeof(ArraySchema<KTable>))]
		public ArraySchema<KTable> tables = null;

		[Type(3, "array", typeof(ArraySchema<TTable>))]
		public ArraySchema<TTable> tavla = null;

		[Type(4, "string")]
		public string tv = default(string);

		[Type(5, "string")]
		public string festival = default(string);

		[Type(6, "string")]
		public string tour = default(string);
	}
}
