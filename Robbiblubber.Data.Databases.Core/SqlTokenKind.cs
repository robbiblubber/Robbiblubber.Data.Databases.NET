namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the kinds of SQL tokens.</summary>
public enum SqlTokenKind: int
{
	/// <summary>Unknown or incomplete text, for example an unterminated string.</summary>
	UNKNOWN = 0,

	/// <summary>White space, including line breaks.</summary>
	WHITESPACE = 1,

	/// <summary>Comment.</summary>
	COMMENT = 2,

	/// <summary>Keyword.</summary>
	KEYWORD = 3,

	/// <summary>Unquoted identifier.</summary>
	IDENTIFIER = 4,

	/// <summary>Quoted identifier.</summary>
	QUOTED_IDENTIFIER = 5,

	/// <summary>String literal.</summary>
	STRING = 6,

	/// <summary>Numeric literal.</summary>
	NUMBER = 7,

	/// <summary>Binary literal, for example <c>X'0A1B'</c>.</summary>
	BLOB = 8,

	/// <summary>Parameter, for example <c>?</c>, <c>:name</c> or <c>@name</c>.</summary>
	PARAMETER = 9,

	/// <summary>Operator or punctuation.</summary>
	OPERATOR = 10,

	/// <summary>Statement delimiter.</summary>
	DELIMITER = 11
}
