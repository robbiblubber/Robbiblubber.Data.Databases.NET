namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;
using System.Security.Authentication;

using Microsoft.Data.Sqlite;



/// <summary>This class implements a provider for tests that signs in with a user name and a password.</summary>
/// <remarks>Only <see cref="USER"/> with <see cref="PASSWORD"/> is accepted; other credentials fail with an
///          <see cref="AuthenticationException"/> when the connection is opened. The database is an SQLite database in
///          memory.</remarks>
public sealed class TestSignInProvider: DbProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>User name that is accepted.</summary>
	public const string USER = "rqoon";

	/// <summary>Password that is accepted.</summary>
	public const string PASSWORD = "secret";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if the credentials of the last connection are wrong.</summary>
	private bool _Rejected = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the user name.</summary>
	public string User
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the password.</summary>
	[DbSecret]
	public string Password
	{
		get; set;
	} = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderBase                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override IReadOnlyList<string> _UserKeywords
	{
		get { return ["User"]; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _PasswordKeywords
	{
		get { return ["Password"]; }
	}


	/// <inheritdoc/>
	protected override string _BuildConnectionString()
	{
		return new DbConnectionStringBuilder() { ["User"] = User, ["Password"] = Password }.ConnectionString;
	}


	/// <inheritdoc/>
	/// <remarks>Checks the credentials; the result is reported when the connection is prepared.</remarks>
	protected override DbConnection _CreateConnection(string connectionString)
	{
		DbConnectionStringBuilder cs = new() { ConnectionString = connectionString };
		_Rejected = !((cs.TryGetValue("User", out object? user) && (Convert.ToString(user) == USER)) &&
					  (cs.TryGetValue("Password", out object? password) && (Convert.ToString(password) == PASSWORD)));
		return new SqliteConnection("Data Source=:memory:");
	}


	/// <inheritdoc/>
	/// <exception cref="AuthenticationException">Thrown when the credentials are wrong.</exception>
	protected override Task _PrepareConnectionAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		if(_Rejected) { throw new AuthenticationException("Wrong user name or password."); }
		return base._PrepareConnectionAsync(connection, cancellationToken);
	}


	/// <inheritdoc/>
	protected override ICatalog _CreateCatalog()
	{
		throw new NotSupportedException();
	}


	/// <inheritdoc/>
	/// <remarks>Returns TRUE for an <see cref="AuthenticationException"/>.</remarks>
	public override bool IsAuthenticationError(Exception exception)
	{
		return (exception is AuthenticationException);
	}
}
