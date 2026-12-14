namespace Robbiblubber.Data.Databases;



/// <summary>This class provides data for the <see cref="IDbProvider.MessageReceived"/> event.</summary>
public class DbMessageEventArgs: EventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="message">Message.</param>
	/// <exception cref="ArgumentNullException">Thrown when the message is NULL.</exception>
	public DbMessageEventArgs(SqlMessage message): base()
	{
		ArgumentNullException.ThrowIfNull(message);
		Message = message;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the message; it belongs to no statement.</summary>
	public SqlMessage Message
	{
		get;
	}
}
