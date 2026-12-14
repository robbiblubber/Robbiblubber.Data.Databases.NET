namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes a role that is granted to a user or a role.</summary>
public sealed class OracleRoleGrant
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="role">Role as the data dictionary stores it.</param>
	/// <param name="adminOption">Determines if the grantee may grant the role to others (<c>WITH ADMIN OPTION</c>).</param>
	/// <param name="isDefault">Determines if the role is enabled when a user signs in (<c>DEFAULT ROLE</c>); only for users.</param>
	public OracleRoleGrant(string role, bool adminOption = false, bool isDefault = true)
	{
		ArgumentNullException.ThrowIfNull(role);

		Role = role;
		AdminOption = adminOption;
		IsDefault = isDefault;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the role as the data dictionary stores it.</summary>
	public string Role
	{
		get;
	}


	/// <summary>Gets or sets if the grantee may grant the role to others (<c>WITH ADMIN OPTION</c>).</summary>
	public bool AdminOption
	{
		get; set;
	}


	/// <summary>Gets or sets if the role is enabled when the user signs in (<c>DEFAULT ROLE</c>); roles of roles are always
	///          enabled with the role. Roles with a password or a package
	///          are not enabled by <c>DEFAULT ROLE ALL</c>.</summary>
	public bool IsDefault
	{
		get; set;
	} = true;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the grant.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleRoleGrant Clone()
	{
		return (OracleRoleGrant) MemberwiseClone();
	}
}
