namespace Robbiblubber.Data.Databases.History;



/// <summary>This class represents an entry found by <see cref="SqlRecall"/>: a favorite or a statement of the history.</summary>
public sealed class SqlRecallEntry
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="kind">Kind.</param>
	/// <param name="text">Statement text.</param>
	/// <param name="name">Name of a favorite, NULL for none.</param>
	/// <param name="time">Time the favorite has been added or the statement has been executed last.</param>
	/// <param name="error">Error message of a failed statement, NULL if none.</param>
	/// <param name="score">Score of the match.</param>
	internal SqlRecallEntry(SqlRecallKind kind, string text, string? name, DateTimeOffset time, string? error, int score)
	{
		Kind = kind;
		Text = text;
		Name = name;
		Time = time;
		Error = error;
		Score = score;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kind of the entry.</summary>
	public SqlRecallKind Kind
	{
		get;
	}


	/// <summary>Gets the statement text.</summary>
	public string Text
	{
		get;
	}


	/// <summary>Gets the name of a favorite, NULL for none.</summary>
	public string? Name
	{
		get;
	}


	/// <summary>Gets the time the favorite has been added or the statement has been executed last.</summary>
	public DateTimeOffset Time
	{
		get;
	}


	/// <summary>Gets the error message of the last execution of a statement of the history, NULL if none.</summary>
	public string? Error
	{
		get;
	}


	/// <summary>Gets the score of the match; higher is better.</summary>
	public int Score
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return (Name ?? Text);
	}
}
