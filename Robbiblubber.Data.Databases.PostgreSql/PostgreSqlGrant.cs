namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class holds the privileges of a role on an object (<see cref="PostgreSqlPrivileges"/>).</summary>
public sealed class PostgreSqlGrant
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="role">Role, <see cref="PostgreSqlPrivileges.PUBLIC"/> for all roles.</param>
	public PostgreSqlGrant(string role)
	{
		Role = role;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the role, <see cref="PostgreSqlPrivileges.PUBLIC"/> for all roles.</summary>
	public string Role
	{
		get; set;
	}


	/// <summary>Gets the privileges, for example <c>SELECT</c>.</summary>
	public HashSet<string> Privileges
	{
		get; private set;
	} = new(StringComparer.Ordinal);


	/// <summary>Gets the privileges the role may grant to others (<c>WITH GRANT OPTION</c>); only those in
	///          <see cref="Privileges"/> count.</summary>
	public HashSet<string> GrantOptions
	{
		get; private set;
	} = new(StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlGrant Clone()
	{
		return new(Role) { Privileges = new(Privileges, StringComparer.Ordinal), GrantOptions = new(GrantOptions, StringComparer.Ordinal) };
	}
}
