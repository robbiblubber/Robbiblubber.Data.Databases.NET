namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class holds a grant of a role: the role granted to an account, or the account a role is granted to.</summary>
public sealed class MySqlBaseRoleGrant
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="account">Account as it is written in SQL, for example <c>`reader`@`%`</c>.</param>
	/// <param name="withAdmin">Determines if the grant has the ADMIN OPTION, so that the grantee can grant the role to others.</param>
	public MySqlBaseRoleGrant(string account, bool withAdmin = false)
	{
		ArgumentNullException.ThrowIfNull(account);

		Account = account;
		WithAdmin = withAdmin;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the account as it is written in SQL: the role, or the account the role is granted to.</summary>
	public string Account
	{
		get;
	}


	/// <summary>Gets if the grant has the ADMIN OPTION.</summary>
	public bool WithAdmin
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override bool Equals(object? obj)
	{
		return ((obj is MySqlBaseRoleGrant g) && (g.Account == Account) && (g.WithAdmin == WithAdmin));
	}


	/// <inheritdoc/>
	public override int GetHashCode()
	{
		return HashCode.Combine(Account, WithAdmin);
	}


	/// <inheritdoc/>
	public override string ToString()
	{
		return (WithAdmin ? (Account + " (ADMIN)") : Account);
	}
}
