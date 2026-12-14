namespace Robbiblubber.Data.Databases.History;



/// <summary>This enumeration defines where an entry found by <see cref="SqlRecall"/> comes from.</summary>
public enum SqlRecallKind
{
	/// <summary>The entry is a favorite.</summary>
	FAVORITE = 0,

	/// <summary>The entry is a statement of the history.</summary>
	HISTORY = 1
}
