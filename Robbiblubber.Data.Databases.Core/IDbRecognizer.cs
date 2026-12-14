namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface recognize the DBMS behind a connection of a generic provider, such as ODBC,
///          so that a DBMS-specific provider can work on it as guest (see <see cref="IDbGuestProvider"/>).</summary>
/// <remarks><para>Recognizers are registered with <see cref="DbRecognizerAttribute"/> and discovered with the providers
///          (<see cref="DbRecognizers.Discover(IEnumerable{Type})"/>). A recognizer lives in the assembly of the provider it
///          recognizes for, so the generic provider knows only this interface.</para>
///          <para>A recognizer must not change the session of the connection and must not throw; it returns NULL if it does not
///          recognize the database.</para></remarks>
/// <example><code>
/// [DbRecognizer]
/// public sealed class MariaDbRecognizer: IDbRecognizer
/// {
///     public string ProviderKey => "mariadb";
///
///     public async Task&lt;DbRecognition?&gt; RecognizeAsync(DbRecognitionContext context, CancellationToken cancellationToken)
///     {
///         string? v = await context.QueryAsync("SELECT VERSION()", cancellationToken);
///         return ((v?.Contains("MariaDB") == true) ? new DbRecognition(ProviderKey, 90, "MariaDB " + v) : null);
///     }
/// }
/// </code></example>
public interface IDbRecognizer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key of the provider the recognizer recognizes databases for.</summary>
	public string ProviderKey { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Checks if the database of a connection can be handled by the provider.</summary>
	/// <param name="context">Context with what the generic provider knows and the open connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the recognition, NULL if the database is not recognized.</returns>
	public Task<DbRecognition?> RecognizeAsync(DbRecognitionContext context, CancellationToken cancellationToken = default);


	/// <summary>Determines if an exception of the generic provider while connecting is an error of the user name or password of
	///          the DBMS of the recognizer.</summary>
	/// <param name="exception">Exception.</param>
	/// <returns>Returns TRUE if the exception is an error of the sign-in, otherwise returns FALSE. The default implementation
	///          returns FALSE.</returns>
	/// <remarks>Drivers do not always report errors of the sign-in with the SQL state for it; the generic provider asks the
	///          recognizer of the dialect it remembers, or all recognizers if it has none.</remarks>
	public bool IsAuthenticationError(Exception exception)
	{
		return false;
	}
}
