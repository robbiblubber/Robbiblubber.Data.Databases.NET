namespace Robbiblubber.Data.Databases.MariaDb;

using System.Data.Common;

using MySqlConnector;
using MySqlConnector.Authentication.Ed25519;

using Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class implements a provider for MariaDB databases, with MySqlConnector.</summary>
/// <remarks><para>The settings shared with MySQL are inherited from <see cref="MySqlBaseProvider"/>.</para>
///          <para>Connection pooling is switched off, so the server session ends as soon as a connection is closed, and every
///          connection starts with a fresh session. User variables (<c>@name</c>) are allowed.</para>
///          <para>Besides the native password, accounts can sign in with <c>ed25519</c>, <c>parsec</c> and <c>gssapi</c>
///          (Kerberos, on Windows the Windows account); for <c>gssapi</c>, <see cref="ServerSpn"/> names the service principal of
///          the server if it is not the default.</para></remarks>
public sealed class MariaDbProvider: MySqlBaseProvider
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Installs the authentication plug-ins of MariaDB.</summary>
	static MariaDbProvider()
	{
		Ed25519AuthenticationPlugin.Install();
		ParsecAuthenticationPlugin.Install();
	}


	/// <summary>Creates a new instance of this class.</summary>
	public MariaDbProvider(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the service principal name of the server, for accounts that sign in with <c>gssapi</c>.</summary>
	/// <remarks>Empty uses the name the server sends.</remarks>
	[DbSetting("mariadb:setting.serverspn", "Kerberos service principal (gssapi)", Order = 850, Group = "databases:group.advanced", GroupText = "Advanced",
			   Description = "Only for accounts with gssapi. Empty uses the name the server sends.")]
	public string ServerSpn
	{
		get; set;
	} = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] MySqlBaseProvider                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override MySqlBaseFlavor Flavor
	{
		get { return MySqlBaseFlavor.MARIADB; }
	}


	/// <inheritdoc/>
	protected override DbConnectionStringBuilder _CreateConnectionStringBuilder()
	{
		return new MySqlConnectionStringBuilder();
	}


	/// <inheritdoc/>
	protected override void _ConfigureConnectionString(DbConnectionStringBuilder builder, bool enhanced)
	{
		_MariaDbConnection._Configure(builder);
		if(enhanced) { return; }

		_MariaDbConnection._ConfigureProtocol(builder, Protocol, PipeName);
		if(ApplicationName.Trim().Length > 0) { builder["Application Name"] = ApplicationName.Trim(); }
		if(ServerSpn.Trim().Length > 0) { builder["ServerSPN"] = ServerSpn.Trim(); }
	}


	/// <inheritdoc/>
	protected override DbConnection _CreateConnection(string connectionString)
	{
		return new MySqlConnection(connectionString);
	}
}
