namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the states of a row in <see cref="SqlTableChanges"/>.</summary>
public enum SqlEditRowState
{
	/// <summary>The row has not been changed.</summary>
	UNCHANGED = 0,

	/// <summary>Values of the row have been changed; applying writes an <c>UPDATE</c>.</summary>
	MODIFIED = 1,

	/// <summary>The row is new; applying writes an <c>INSERT</c>.</summary>
	INSERTED = 2,

	/// <summary>The row is marked as deleted; applying writes a <c>DELETE</c>.</summary>
	DELETED = 3
}
