namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This enumeration defines which tab a <see cref="SqlResultView"/> shows after a script has been executed.</summary>
public enum SqlResultActivation
{
	/// <summary>The tab that was shown before the execution: the output or the run log if one of them was shown, otherwise as
	///          <see cref="TABLE"/>.</summary>
	DYNAMIC = 0,

	/// <summary>The output tab.</summary>
	OUTPUT = 1,

	/// <summary>The first table, the run log if there are no tables or an error has occurred.</summary>
	TABLE = 2,

	/// <summary>The run log.</summary>
	LOG = 3
}
