namespace Robbiblubber.Data.Databases;



/// <summary>This class provides the arguments of <see cref="IDbConnectionMessages.MessageReceived"/>.</summary>
public sealed class DbConnectionMessageEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="sqlState">SQL state, NULL if the driver reports none.</param>
	/// <param name="text">Text of the message as the driver reports it.</param>
	public DbConnectionMessageEventArgs(string? sqlState, string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		SqlState = sqlState;
		Text = text;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the SQL state, NULL if the driver reports none.</summary>
	public string? SqlState
	{
		get;
	}


	/// <summary>Gets the text of the message as the driver reports it.</summary>
	/// <remarks>A driver may put several messages of the server into one text.</remarks>
	public string Text
	{
		get;
	}
}
