namespace Robbiblubber.Data.Databases.MySql;

using System.Data.Common;

using MySqlConnector;

using Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class implements a provider for MySQL databases, with MySqlConnector.</summary>
/// <remarks><para>The settings shared with MariaDB are inherited from <see cref="MySqlBaseProvider"/>.</para>
///          <para>Connection pooling is switched off, so the server session ends as soon as a connection is closed, and every
///          connection starts with a fresh session. User variables (<c>@name</c>) are allowed.</para>
///          <para>MySQL signs in with <c>caching_sha2_password</c> by default; without SSL, that needs the public key of the server
///          (<see cref="AllowPublicKeyRetrieval"/>).</para></remarks>
public sealed class MySqlProvider: MySqlBaseProvider
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets if the client may ask the server for its public key to send the password encrypted without SSL.</summary>
	/// <remarks>Needed for <c>caching_sha2_password</c> and <c>sha256_password</c> without SSL. An attacker between client and
	///          server could pass off a key of its own, so the default is FALSE; with SSL the key is not needed.</remarks>
	[DbSetting("mysql:setting.allowpublickeyretrieval", "Allow public key retrieval", Order = 250,
			   Description = "Only needed without SSL, for accounts with caching_sha2_password.")]
	[DbSettingCondition(nameof(SslMode), MySqlBaseSslMode.NONE, MySqlBaseSslMode.PREFERRED)]
	public bool AllowPublicKeyRetrieval
	{
		get; set;
	} = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] MySqlBaseProvider                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override MySqlBaseFlavor Flavor
	{
		get { return MySqlBaseFlavor.MYSQL; }
	}


	/// <inheritdoc/>
	protected override DbConnectionStringBuilder _CreateConnectionStringBuilder()
	{
		return new MySqlConnectionStringBuilder();
	}


	/// <inheritdoc/>
	protected override void _ConfigureConnectionString(DbConnectionStringBuilder builder, bool enhanced)
	{
		_MySqlConnection._Configure(builder);
		if(enhanced) { return; }

		_MySqlConnection._ConfigureProtocol(builder, Protocol, PipeName);
		if(ApplicationName.Trim().Length > 0) { builder["Application Name"] = ApplicationName.Trim(); }
		if(AllowPublicKeyRetrieval) { builder["AllowPublicKeyRetrieval"] = true; }
	}


	/// <inheritdoc/>
	protected override DbConnection _CreateConnection(string connectionString)
	{
		return new MySqlConnection(connectionString);
	}
}
