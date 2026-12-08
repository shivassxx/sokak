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
	public partial class KTable : Schema {
#if UNITY_5_3_OR_NEWER
[Preserve]
#endif
public KTable() { }
		[Type(0, "uint8")]
		public byte id = default(byte);

		[Type(1, "string")]
		public string status = default(string);

		[Type(2, "uint16")]
		public ushort bet = default(ushort);

		[Type(3, "uint8")]
		public byte hands = default(byte);

		[Type(4, "boolean")]
		public bool partners = default(bool);

		[Type(5, "string")]
		public string variant = default(string);

		[Type(6, "uint8")]
		public byte turnSecs = default(byte);

		[Type(7, "uint8")]
		public byte handNo = default(byte);

		[Type(8, "array", typeof(ArraySchema<string>), "string")]
		public ArraySchema<string> seats = null;

		[Type(9, "string")]
		public string hostId = default(string);

		[Type(10, "array", typeof(ArraySchema<int>), "int32")]
		public ArraySchema<int> totals = null;

		[Type(11, "uint32")]
		public uint pot = default(uint);

		[Type(12, "float64")]
		public double turnEndsAt = default(double);

		[Type(13, "string")]
		public string view = default(string);

		[Type(14, "string")]
		public string lastHand = default(string);

		[Type(15, "string")]
		public string lastMatch = default(string);
	}
}
