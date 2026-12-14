namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This enumeration defines the kinds of auto completion items of a <see cref="SqlEditor"/>; the kind is the tag of an
///          item and decides which characters accept it.</summary>
internal enum _SqlCompletionItemKind
{
	/// <summary>Other item, for example a join condition, a data type or a client command.</summary>
	OTHER = 0,

	/// <summary>Name that can be qualified with a dot: table, view, alias, common table expression, schema or package.</summary>
	NAME = 1,

	/// <summary>Column.</summary>
	COLUMN = 2,

	/// <summary>Function or procedure.</summary>
	FUNCTION = 3,

	/// <summary>Keyword.</summary>
	KEYWORD = 4
}
