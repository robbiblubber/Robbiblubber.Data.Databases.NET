namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the kinds of auto completion items of a language (<see cref="SqlCompletionItem"/>).</summary>
public enum SqlCompletionItemKind: int
{
	/// <summary>Keyword.</summary>
	KEYWORD = 0,

	/// <summary>Function or method; it is inserted with parentheses if its insert text ends with <c>()</c>.</summary>
	FUNCTION = 1,

	/// <summary>Object of the catalog that can be followed by a dot, for example a collection or a database.</summary>
	OBJECT = 2,

	/// <summary>Column or field.</summary>
	COLUMN = 3,

	/// <summary>Operator, for example <c>$gt</c> in MongoDB.</summary>
	OPERATOR = 4,

	/// <summary>Other item, for example a variable or a value.</summary>
	OTHER = 5
}
