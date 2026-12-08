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
	public partial class KPlayer : Schema {
#if UNITY_5_3_OR_NEWER
[Preserve]
#endif
public KPlayer() { }
		[Type(0, "string")]
		public string id = default(string);

		[Type(1, "string")]
		public string name = default(string);

		[Type(2, "string")]
		public string color = default(string);

		[Type(3, "uint8")]
		public byte hat = default(byte);

		[Type(4, "uint8")]
		public byte hair = default(byte);

		[Type(5, "uint8")]
		public byte skin = default(byte);

		[Type(6, "uint8")]
		public byte avatar = default(byte);

		[Type(7, "uint16")]
		public ushort acc = default(ushort);

		[Type(8, "uint16")]
		public ushort accOwned = default(ushort);

		[Type(9, "boolean")]
		public bool isBot = default(bool);

		[Type(10, "boolean")]
		public bool connected = default(bool);

		[Type(11, "int32")]
		public int money = default(int);

		[Type(12, "int8")]
		public sbyte table = default(sbyte);

		[Type(13, "int8")]
		public sbyte seat = default(sbyte);

		[Type(14, "int8")]
		public sbyte tavla = default(sbyte);

		[Type(15, "string")]
		public string holding = default(string);

		[Type(16, "uint8")]
		public byte uses = default(byte);

		[Type(17, "int8")]
		public sbyte spot = default(sbyte);

		[Type(18, "boolean")]
		public bool voice = default(bool);

		[Type(19, "uint8")]
		public byte fish = default(byte);

		[Type(20, "uint16")]
		public ushort played = default(ushort);

		[Type(21, "uint16")]
		public ushort won = default(ushort);

		[Type(22, "string")]
		public string missions = default(string);

		[Type(23, "uint8")]
		public byte trophy = default(byte);

		[Type(24, "boolean")]
		public bool aboard = default(bool);

		[Type(25, "int8")]
		public sbyte watch = default(sbyte);

		[Type(26, "int8")]
		public sbyte watchTavla = default(sbyte);
	}
}
