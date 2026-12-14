namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the kinds of calls that <see cref="SqlCallAnalyzer"/> finds.</summary>
public enum SqlCallKind: int
{
	/// <summary>A function call, for example <c>substr(name, 1, 3)</c>.</summary>
	FUNCTION = 0,

	/// <summary>A type conversion <c>CAST(expression AS type)</c>; the argument after <c>AS</c> is the second one.</summary>
	CAST = 1,

	/// <summary>A row of <c>INSERT INTO table (columns) VALUES (…)</c>; the arguments are the values of the columns.</summary>
	VALUES = 2
}
