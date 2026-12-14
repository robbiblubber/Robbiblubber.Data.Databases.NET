namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This enumeration defines the color slots of a <see cref="SqlEditorColors"/> table.</summary>
public enum SqlEditorColorSlot: int
{
	/// <summary>Plain text: unquoted names that are no keywords, data types or functions.</summary>
	TEXT = 0,

	/// <summary>Keywords.</summary>
	KEYWORD = 1,

	/// <summary>Data types.</summary>
	DATA_TYPE = 2,

	/// <summary>Function names.</summary>
	FUNCTION = 3,

	/// <summary>Quoted names, for example <c>"Order Items"</c>.</summary>
	QUOTED_IDENTIFIER = 4,

	/// <summary>String literals.</summary>
	STRING = 5,

	/// <summary>Numeric and binary literals.</summary>
	NUMBER = 6,

	/// <summary>Comments.</summary>
	COMMENT = 7,

	/// <summary>Parameters, for example <c>:name</c> or <c>?</c>.</summary>
	PARAMETER = 8,

	/// <summary>Operators, parentheses and delimiters.</summary>
	OPERATOR = 9,

	/// <summary>Client commands, for example <c>/transactions on</c>.</summary>
	CLIENT_COMMAND = 10,

	/// <summary>Invalid text, for example an unterminated string.</summary>
	ERROR = 11,

	/// <summary>Background of the current statement.</summary>
	CURRENT_STATEMENT = 12,

	/// <summary>Background of a pair of matching parentheses.</summary>
	MATCHING_BRACE = 13,

	/// <summary>Background of a parenthesis without a partner.</summary>
	UNMATCHED_BRACE = 14
}
