namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This enumeration defines how a <see cref="SqlEditor"/> writes keywords, built-in functions and data types that are
///          inserted by auto completion.</summary>
public enum SqlKeywordCase
{
	/// <summary>Upper case, for example <c>SELECT</c>.</summary>
	UPPER = 0,

	/// <summary>Lower case, for example <c>select</c>.</summary>
	LOWER = 1,

	/// <summary>Like the typed text: lower case if it has only lower case letters, otherwise upper case.</summary>
	AS_TYPED = 2
}
