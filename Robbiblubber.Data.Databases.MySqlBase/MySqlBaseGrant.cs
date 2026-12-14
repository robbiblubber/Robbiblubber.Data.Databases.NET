namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class holds the privileges of an account on an object (<see cref="MySqlBasePrivileges"/>).</summary>
/// <remarks>Unlike PostgreSQL, the servers of the MySQL family have one grant option per account and object: an account with
///          the grant option may grant all the privileges it has on the object to others.</remarks>
public sealed class MySqlBaseGrant
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="account">Account as it is written in SQL, for example <c>`app`@`%`</c>.</param>
	/// <param name="database">Name of the database as it is stored for the grant, for example <c>sales\_db</c> for a database
	///                        that has been granted with an escaped wildcard; NULL for the name of the database itself.</param>
	public MySqlBaseGrant(string account, string? database = null)
	{
		ArgumentNullException.ThrowIfNull(account);

		Account = account;
		Database = database;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the account as it is written in SQL, for example <c>`app`@`%`</c>.</summary>
	public string Account
	{
		get; set;
	}


	/// <summary>Gets the name of the database as it is stored for the grant on a database, if it is not the name of the database
	///          itself (for example <c>sales\_db</c>); NULL otherwise.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets the privileges, for example <c>SELECT</c> or <c>CREATE TEMPORARY TABLES</c>, in upper case.</summary>
	public HashSet<string> Privileges
	{
		get; private set;
	} = new(StringComparer.OrdinalIgnoreCase);


	/// <summary>Gets or sets if the account may grant its privileges on the object to others (<c>WITH GRANT OPTION</c>).</summary>
	public bool GrantOption
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy.</summary>
	/// <returns>Returns the copy.</returns>
	public MySqlBaseGrant Clone()
	{
		return new(Account, Database) { Privileges = new(Privileges, StringComparer.OrdinalIgnoreCase), GrantOption = GrantOption };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return (Account + ": " + string.Join(", ", Privileges) + (GrantOption ? " (GRANT OPTION)" : string.Empty));
	}
}
