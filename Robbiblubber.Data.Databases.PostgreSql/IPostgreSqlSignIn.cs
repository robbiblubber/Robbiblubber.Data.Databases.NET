namespace Robbiblubber.Data.Databases.PostgreSql;

using Npgsql;



/// <summary>Classes that implement this interface sign in to cloud databases: they provide the token that a connection sends as
///          its password, for example an access token of Microsoft Entra ID or an IAM token of Amazon RDS.</summary>
/// <remarks><para>The implementations are in add-on assemblies, so the provider itself needs no cloud packages
///          (<c>Robbiblubber.Data.Databases.PostgreSql.Azure</c> and <c>Robbiblubber.Data.Databases.PostgreSql.Aws</c>).
///          <see cref="PostgreSqlSignIns"/> finds them.</para>
///          <para>Implementations must be thread-safe and need a public constructor without parameters; they should cache their
///          tokens, because the method is called for every connection.</para></remarks>
public interface IPostgreSqlSignIn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the way of signing in that this class implements.</summary>
	public PostgreSqlAuthentication Authentication { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the password for a connection.</summary>
	/// <param name="provider">Provider with the settings of the connection.</param>
	/// <param name="settings">Settings of the connection that is opened.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the password, usually a token.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the settings are incomplete or no token can be obtained.</exception>
	public ValueTask<string> GetPasswordAsync(PostgreSqlProvider provider, NpgsqlConnectionStringBuilder settings, CancellationToken cancellationToken);
}
