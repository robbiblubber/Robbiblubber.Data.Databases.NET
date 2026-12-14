namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes a system privilege that is granted to a user or a role, for example <c>CREATE TABLE</c>.</summary>
public sealed class OraclePrivilegeGrant
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="privilege">Privilege, for example <c>CREATE TABLE</c>.</param>
	/// <param name="adminOption">Determines if the grantee may grant the privilege to others (<c>WITH ADMIN OPTION</c>).</param>
	public OraclePrivilegeGrant(string privilege, bool adminOption = false)
	{
		ArgumentNullException.ThrowIfNull(privilege);

		Privilege = privilege;
		AdminOption = adminOption;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the privilege, for example <c>CREATE TABLE</c>.</summary>
	public string Privilege
	{
		get;
	}


	/// <summary>Gets or sets if the grantee may grant the privilege to others (<c>WITH ADMIN OPTION</c>).</summary>
	public bool AdminOption
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the grant.</summary>
	/// <returns>Returns the copy.</returns>
	public OraclePrivilegeGrant Clone()
	{
		return (OraclePrivilegeGrant) MemberwiseClone();
	}
}
