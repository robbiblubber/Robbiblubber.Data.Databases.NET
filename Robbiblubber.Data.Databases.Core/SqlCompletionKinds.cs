namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the kinds of items that are suggested at a position of an SQL script.</summary>
[Flags]
public enum SqlCompletionKinds: int
{
	/// <summary>Nothing is suggested, for example in a string or a comment.</summary>
	NONE = 0,

	/// <summary>Keywords (<see cref="SqlCompletionContext.Keywords"/>).</summary>
	KEYWORDS = 1,

	/// <summary>Tables.</summary>
	TABLES = 2,

	/// <summary>Views.</summary>
	VIEWS = 4,

	/// <summary>Columns of the tables in scope (<see cref="SqlCompletionContext.Tables"/>).</summary>
	COLUMNS = 8,

	/// <summary>Functions.</summary>
	FUNCTIONS = 16,

	/// <summary>Schemas and databases.</summary>
	SCHEMAS = 32,

	/// <summary>Data types.</summary>
	DATA_TYPES = 64,

	/// <summary>Client commands; the word follows the client command prefix.</summary>
	CLIENT_COMMANDS = 128,

	/// <summary>Join conditions for <see cref="SqlCompletionContext.JoinTable"/> from foreign keys.</summary>
	JOINS = 256,

	/// <summary>Aliases and names of the tables in scope, as qualifiers for columns.</summary>
	ALIASES = 512,

	/// <summary>Procedures.</summary>
	PROCEDURES = 1024
}
