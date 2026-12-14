namespace Robbiblubber.Data.Databases.SqlServer;

using Microsoft.Data.SqlClient;



/// <summary>Classes that implement this interface sign in to cloud databases: they provide the access token that a connection
///          sends instead of a login and a password, for example an access token of Microsoft Entra ID.</summary>
/// <remarks><para>The implementations are in add-on assemblies, so the provider itself needs no cloud packages
///          (<c>Robbiblubber.Data.Databases.SqlServer.Azure</c>). <see cref="SqlServerSignIns"/> finds them.</para>
///          <para>Implementations must be thread-safe and need a public constructor without parameters; they should cache their
///          tokens, because the method is called for every connection.</para></remarks>
public interface ISqlServerSignIn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the way of signing in that this class implements.</summary>
	public SqlServerAuthentication Authentication { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the access token for a connection.</summary>
	/// <param name="provider">Provider with the settings of the connection.</param>
	/// <param name="resource">Resource that the server asks the token for, for example
	///                        <c>https://database.windows.net/</c>.</param>
	/// <param name="authority">Authority that the server names, with its tenant, for example
	///                         <c>https://login.microsoftonline.com/&lt;tenant&gt;</c>; NULL or empty if the server names
	///                         none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the token with its expiry.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the settings are incomplete or no token can be obtained.</exception>
	public ValueTask<SqlAuthenticationToken> GetTokenAsync(SqlServerProvider provider, string resource, string? authority, CancellationToken cancellationToken);
}
