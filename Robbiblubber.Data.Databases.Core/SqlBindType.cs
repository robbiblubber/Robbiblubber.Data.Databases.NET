namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the types of bind variables.</summary>
public enum SqlBindType: int
{
	/// <summary>The type is derived from the text: <c>NULL</c>, a whole number, a decimal number with <c>.</c>, a string in
	///          single quotes, a blob <c>X'…'</c>, otherwise the text as it is.</summary>
	AUTO = 0,

	/// <summary>Text.</summary>
	TEXT = 1,

	/// <summary>Whole number.</summary>
	INTEGER = 2,

	/// <summary>Decimal number.</summary>
	REAL = 3,

	/// <summary>Binary data, written in hexadecimal digits.</summary>
	BLOB = 4,

	/// <summary>NULL; the text is ignored.</summary>
	NULL = 5
}
