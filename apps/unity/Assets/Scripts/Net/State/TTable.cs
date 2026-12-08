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
	public partial class TTable : Schema {
#if UNITY_5_3_OR_NEWER
[Preserve]
#endif
public TTable() { }
		[Type(0, "uint8")]
		public byte id = default(byte);

		[Type(1, "string")]
		public string status = default(string);

		[Type(2, "uint16")]
		public ushort bet = default(ushort);

		[Type(3, "uint8")]
		public byte target = default(byte);

		[Type(4, "uint8")]
		public byte game = default(byte);

		[Type(5, "array", typeof(ArraySchema<string>), "string")]
		public ArraySchema<string> seats = null;

		[Type(6, "string")]
		public string hostId = default(string);

		[Type(7, "array", typeof(ArraySchema<byte>), "uint8")]
		public ArraySchema<byte> score = null;

		[Type(8, "uint32")]
		public uint pot = default(uint);

		[Type(9, "float64")]
		public double turnEndsAt = default(double);

		[Type(10, "string")]
		public string view = default(string);

		[Type(11, "string")]
		public string lastGame = default(string);

		[Type(12, "string")]
		public string lastMatch = default(string);
	}
}
