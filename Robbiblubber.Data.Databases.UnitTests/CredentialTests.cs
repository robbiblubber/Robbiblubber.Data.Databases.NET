namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;

using Npgsql;

using Robbiblubber.Data.Databases.MariaDb;
using Robbiblubber.Data.Databases.Odbc;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests the credentials of a session (<see cref="IDbProvider.SetCredentials"/>) and the detection of failed
///          sign-ins.</summary>
/// <remarks>The tests with a server run only if the environment variables of the providers hold connection strings with the user
///          name and the password (<c>RQOON_TEST_MARIADB</c>, <c>RQOON_TEST_POSTGRESQL</c>, <c>RQOON_TEST_ODBC</c>); otherwise
///          they are ignored. They open with a wrong password, which must be an authentication error, and then with the
///          credentials of the session.</remarks>
[NonParallelizable]
public class CredentialTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the providers.</summary>
	[OneTimeSetUp]
	public void SetUp()
	{
		DbProviders.Register(new MariaDbProviderDescriptor());
		DbProviders.Register(new PostgreSqlProviderDescriptor());
		DbProviders.Register(new OdbcProviderDescriptor());
		DbProviders.Register(new SqliteProviderDescriptor());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a value of a connection string.</summary>
	/// <param name="connectionString">Connection string.</param>
	/// <param name="odbc">Determines if the connection string follows the rules of ODBC.</param>
	/// <param name="keywords">Keywords, the first one found is used.</param>
	/// <returns>Returns the value, NULL if none of the keywords is found.</returns>
	private static string? _Value(string connectionString, bool odbc, params string[] keywords)
	{
		DbConnectionStringBuilder b = new(odbc) { ConnectionString = connectionString };
		foreach(string i in keywords)
		{
			if(b.TryGetValue(i, out object? rval)) { return Convert.ToString(rval); }
		}
		return null;
	}


	/// <summary>Replaces the password of a connection string.</summary>
	/// <param name="connectionString">Connection string.</param>
	/// <param name="odbc">Determines if the connection string follows the rules of ODBC.</param>
	/// <param name="password">New password.</param>
	/// <param name="keywords">Keywords of the password.</param>
	/// <returns>Returns the connection string.</returns>
	private static string _WithPassword(string connectionString, bool odbc, string password, params string[] keywords)
	{
		DbConnectionStringBuilder b = new(odbc) { ConnectionString = connectionString };
		foreach(string i in keywords) { b.Remove(i); }
		b[keywords[0]] = password;
		return b.ConnectionString;
	}


	/// <summary>Opens a provider with a wrong password and then with the right one as credentials of the session.</summary>
	/// <param name="variable">Environment variable with the connection string.</param>
	/// <param name="create">Creates the provider for a connection string.</param>
	/// <param name="odbc">Determines if the connection string follows the rules of ODBC.</param>
	/// <param name="users">Keywords of the user name.</param>
	/// <param name="passwords">Keywords of the password.</param>
	/// <returns>Returns a task.</returns>
	private static async Task _SignInAsync(string variable, Func<string, IDbProvider> create, bool odbc, string[] users, string[] passwords)
	{
		string? cs = Environment.GetEnvironmentVariable(variable);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + variable + " to the connection string of a test server."); }

		string? user = _Value(cs!, odbc, users);
		string? password = _Value(cs!, odbc, passwords);
		if(string.IsNullOrEmpty(user) || (password is null)) { Assert.Ignore(variable + " has no user name or no password."); }

		await using IDbProvider p = create(_WithPassword(cs!, odbc, "wrong-" + Guid.NewGuid().ToString("N")[..6], passwords));
		Assert.That(p.SupportsCredentials, Is.True);
		Assert.That(p.GetUserName(), Is.EqualTo(user).IgnoreCase);
		try
		{
			Exception? error = null;
			try
			{
				await p.OpenAsync();
			}
			catch(Exception ex) { error = ex; }
			Assert.That(error, Is.Not.Null, "A wrong password must fail.");
			Assert.That(p.IsAuthenticationError(error!), Is.True, error!.Message);
			Assert.That(p.IsAuthenticationError(new InvalidOperationException("x")), Is.False);

			p.SetCredentials(user!, password!);
			await p.OpenAsync();
			Assert.That(p.State, Is.EqualTo(DbProviderState.OPEN));
			await p.CloseAsync();

			await using IDbProvider clone = p.Clone();
			await clone.OpenAsync();
			Assert.That(clone.State, Is.EqualTo(DbProviderState.OPEN), "Clones with the same identifier use the credentials.");
		}
		finally { p.ClearCredentials(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the credentials replace user name and password of the connection string, for clones with the same
	///          identifier only and only while the configuration is unchanged.</summary>
	[Test]
	public void Credentials_ConnectionString()
	{
		MariaDbProvider m = new() { Host = "db", Username = "alex", Password = "old" };
		try
		{
			Assert.That(m.SupportsCredentials, Is.True);
			Assert.That(m.GetUserName(), Is.EqualTo("alex"));

			m.SetCredentials("bea", "new;pw");
			Assert.That(_Value(m.ConnectionString, false, "User ID"), Is.EqualTo("bea"));
			Assert.That(_Value(m.ConnectionString, false, "Password"), Is.EqualTo("new;pw"));
			Assert.That(m.GetUserName(), Is.EqualTo("bea"));
			Assert.That(m.Password, Is.EqualTo("old"), "The settings are not changed.");

			IDbProvider same = m.Clone(), other = m.Clone(true);
			Assert.That(_Value(same.ConnectionString, false, "User ID"), Is.EqualTo("bea"));
			Assert.That(_Value(other.ConnectionString, false, "User ID"), Is.EqualTo("alex"), "A copy with a new identifier has no credentials.");

			m.SetCredentials(string.Empty, "x");
			Assert.That(_Value(m.ConnectionString, false, "User ID"), Is.EqualTo("alex"), "An empty user name keeps the configured one.");
			Assert.That(_Value(m.ConnectionString, false, "Password"), Is.EqualTo("x"));

			m.Database = "other";
			Assert.That(_Value(m.ConnectionString, false, "Password"), Is.EqualTo("old"), "A changed configuration drops the credentials.");

			m.Database = string.Empty;
			Assert.That(_Value(m.ConnectionString, false, "Password"), Is.EqualTo("x"));
			m.ClearCredentials();
			Assert.That(_Value(m.ConnectionString, false, "Password"), Is.EqualTo("old"));
		}
		finally { m.ClearCredentials(); }
	}


	/// <summary>Tests the credentials with enhanced connection strings and aliases of the keywords, and with ODBC, where an empty
	///          password is set too, so it replaces one of the data source.</summary>
	[Test]
	public void Credentials_EnhancedAndOdbc()
	{
		PostgreSqlProvider pg = new() { EnhancedConnectionString = "Host=db;User Id=alex;PWD=old;SSL Password=cert" };
		OdbcProvider odbc = new() { DataSource = "sales", Username = "alex" };
		try
		{
			Assert.That(pg.GetUserName(), Is.EqualTo("alex"));
			pg.SetCredentials("bea", "new");
			Assert.That(_Value(pg.ConnectionString, false, "Username"), Is.EqualTo("bea"));
			Assert.That(_Value(pg.ConnectionString, false, "User Id", "PWD"), Is.Null, "Aliases are replaced.");
			Assert.That(_Value(pg.ConnectionString, false, "Password"), Is.EqualTo("new"));
			Assert.That(_Value(pg.ConnectionString, false, "SSL Password"), Is.EqualTo("cert"), "Other secrets are kept.");

			Assert.That(odbc.GetUserName(), Is.EqualTo("alex"));
			odbc.SetCredentials("bea", string.Empty);
			Assert.That(_Value(odbc.ConnectionString, true, "UID"), Is.EqualTo("bea"));
			Assert.That(odbc.ConnectionString, Does.EndWith(";PWD="), "The empty password replaces one of the data source.");
			odbc.SetCredentials("bea", "a;b}c");
			Assert.That(_Value(odbc.ConnectionString, true, "PWD"), Is.EqualTo("{a;b}}c}"), "Quoted with braces.");
			odbc.SetCredentials("x;y", "z");
			Assert.That(odbc.GetUserName(), Is.EqualTo("x;y"), "The user name is unquoted.");
			Assert.That(_Value(odbc.ConnectionString, true, "DSN"), Is.EqualTo("sales"));
		}
		finally
		{
			pg.ClearCredentials();
			odbc.ClearCredentials();
		}
	}


	/// <summary>Tests providers and configurations without credentials.</summary>
	[Test]
	public void Credentials_NotSupported()
	{
		SqliteProvider s = new();
		Assert.That(s.SupportsCredentials, Is.False);
		Assert.That(s.GetUserName(), Is.Empty);
		Assert.That(() => s.SetCredentials("a", "b"), Throws.InstanceOf<NotSupportedException>());

		PostgreSqlProvider pg = new() { Host = "db", Username = "alex", Authentication = PostgreSqlAuthentication.ENTRA_ID };
		Assert.That(pg.SupportsCredentials, Is.False, "Entra ID signs in with tokens.");
		pg.Authentication = PostgreSqlAuthentication.KERBEROS;
		Assert.That(pg.SupportsCredentials, Is.False);
		pg.Authentication = PostgreSqlAuthentication.PASSWORD;
		Assert.That(pg.SupportsCredentials, Is.True);
	}


	/// <summary>Tests that ODBC messages that contain their text twice are shown once.</summary>
	[Test]
	public void Odbc_Undouble()
	{
		Assert.That(_OdbcException._Undouble("[ma]Access denied[ma]Access denied"), Is.EqualTo("[ma]Access denied"));
		Assert.That(_OdbcException._Undouble("abab c"), Is.EqualTo("abab c"));
		Assert.That(_OdbcException._Undouble("x"), Is.EqualTo("x"));
	}


	/// <summary>Tests signing in to MariaDB.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public Task SignIn_MariaDb()
	{
		return _SignInAsync("RQOON_TEST_MARIADB", m => new MariaDbProvider() { EnhancedConnectionString = m }, false,
							["User ID", "UserID", "Uid", "User", "Username", "User name"], ["Password", "Pwd"]);
	}


	/// <summary>Tests signing in to PostgreSQL.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public Task SignIn_PostgreSql()
	{
		return _SignInAsync("RQOON_TEST_POSTGRESQL", m => new PostgreSqlProvider() { EnhancedConnectionString = m }, false,
							["Username", "User Name", "UserId", "User Id", "UID"], ["Password", "PSW", "PWD"]);
	}


	/// <summary>Tests that a missing password is recognized, also when <c>SslMode=Prefer</c> falls back to an unencrypted
	///          connection that <c>pg_hba.conf</c> rejects, and that signing in then connects.</summary>
	/// <remarks>The fallback is tested with a server whose <c>pg_hba.conf</c> only has <c>hostssl</c> entries.</remarks>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task SignIn_PostgreSqlWithoutPassword()
	{
		PostgresException hba = new("no pg_hba.conf entry for host \"10.0.0.1\", user \"u\", database \"d\", no encryption", "FATAL", "FATAL", "28000");
		await using(PostgreSqlProvider offline = new() { EnhancedConnectionString = "Host=db;Username=u" })
		{
			Assert.That(offline.IsAuthenticationError(hba), Is.True);
		}
		await using(PostgreSqlProvider offline = new() { EnhancedConnectionString = "Host=db;Username=u;Password=x;SslMode=Allow" })
		{
			Assert.That(offline.IsAuthenticationError(hba), Is.True, "A wrong password falls back like a missing one.");
		}
		await using(PostgreSqlProvider offline = new() { EnhancedConnectionString = "Host=db;Username=u;SslMode=Disable" })
		{
			Assert.That(offline.IsAuthenticationError(hba), Is.False, "Without encryption, the entry in pg_hba.conf is missing.");
		}

		string? cs = Environment.GetEnvironmentVariable("RQOON_TEST_POSTGRESQL");
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set RQOON_TEST_POSTGRESQL to the connection string of a test server."); }

		NpgsqlConnectionStringBuilder b = new(cs);
		string password = b.Password ?? string.Empty;
		string user = b.Username ?? string.Empty;
		b.Remove("Password");
		await using PostgreSqlProvider p = new() { EnhancedConnectionString = b.ConnectionString };
		try
		{
			Exception? error = null;
			try { await p.OpenAsync(); } catch(Exception ex) { error = ex; }
			Assert.That(error, Is.Not.Null, "A missing password must fail.");
			Assert.That(p.IsAuthenticationError(error!), Is.True, error!.Message);

			p.SetCredentials(user, password);
			await p.OpenAsync();
			Assert.That(p.State, Is.EqualTo(DbProviderState.OPEN));
		}
		finally { p.ClearCredentials(); }
	}


	/// <summary>Tests signing in over ODBC.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public Task SignIn_Odbc()
	{
		return _SignInAsync("RQOON_TEST_ODBC", m => new OdbcProvider() { EnhancedConnectionString = m }, true, ["UID", "User ID", "User", "Username"], ["PWD", "Password"]);
	}
}
