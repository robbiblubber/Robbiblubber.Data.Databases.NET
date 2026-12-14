namespace Robbiblubber.Data.Databases.Client;



/// <summary>This enumeration defines when a SQL window asks for the values of the bind variables before it executes a script.</summary>
internal enum _BindAsk
{
	/// <summary>Always when the script uses bind variables.</summary>
	ALWAYS = 0,

	/// <summary>Only when bind variables the script uses are not defined.</summary>
	MISSING = 1,

	/// <summary>Never; a script with undefined bind variables is not executed and an error is shown.</summary>
	NEVER = 2
}
