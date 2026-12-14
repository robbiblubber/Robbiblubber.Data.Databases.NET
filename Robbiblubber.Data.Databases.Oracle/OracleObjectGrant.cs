namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes a privilege on an object that is granted to a user, a role or <c>PUBLIC</c>, for example
///          <c>SELECT</c> on a table.</summary>
public sealed class OracleObjectGrant
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="grantee">User, role or <c>PUBLIC</c>, as the data dictionary stores it.</param>
	/// <param name="privilege">Privilege, for example <c>SELECT</c>.</param>
	/// <param name="grantable">Determines if the grantee may grant the privilege to others (<c>WITH GRANT OPTION</c>).</param>
	public OracleObjectGrant(string grantee, string privilege, bool grantable = false)
	{
		ArgumentNullException.ThrowIfNull(grantee);
		ArgumentNullException.ThrowIfNull(privilege);

		Grantee = grantee;
		Privilege = privilege;
		Grantable = grantable;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the user, role or <c>PUBLIC</c>, as the data dictionary stores it.</summary>
	public string Grantee
	{
		get;
	}


	/// <summary>Gets the privilege, for example <c>SELECT</c>.</summary>
	public string Privilege
	{
		get;
	}


	/// <summary>Gets or sets if the grantee may grant the privilege to others (<c>WITH GRANT OPTION</c>).</summary>
	public bool Grantable
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the grant.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleObjectGrant Clone()
	{
		return (OracleObjectGrant) MemberwiseClone();
	}
}
