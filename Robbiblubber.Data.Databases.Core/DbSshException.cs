namespace Robbiblubber.Data.Databases;



/// <summary>This class implements the exception that is thrown when an SSH tunnel cannot be opened.</summary>
/// <remarks>The message starts with <c>SSH:</c>, so users can tell it from errors of the database.</remarks>
public sealed class DbSshException: Exception
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="kind">Kind of error.</param>
	/// <param name="message">Message, without the <c>SSH:</c> prefix.</param>
	/// <param name="innerException">Inner exception, NULL for none.</param>
	public DbSshException(DbSshErrorKind kind, string message, Exception? innerException = null): base("SSH: " + message, innerException)
	{
		Kind = kind;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kind of error.</summary>
	public DbSshErrorKind Kind
	{
		get;
	}
}
