namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes an object of the grant wizard (<see cref="OracleGrantWizard"/>).</summary>
public sealed class OracleGrantWizardObject
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <param name="objectType">Object type, for example <see cref="OracleObjectPrivileges.TABLE"/>.</param>
	/// <param name="grants">Grants on the object in the database.</param>
	internal OracleGrantWizardObject(string name, string objectType, IReadOnlyList<OracleObjectGrant> grants)
	{
		Name = name;
		ObjectType = objectType;
		Grants = grants;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name as the data dictionary stores it.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the object type, for example <see cref="OracleObjectPrivileges.TABLE"/>.</summary>
	public string ObjectType
	{
		get;
	}


	/// <summary>Gets the grants on the object in the database.</summary>
	public IReadOnlyList<OracleObjectGrant> Grants
	{
		get;
	}


	/// <summary>Gets or sets if the wizard grants or revokes privileges on the object.</summary>
	public bool IsSelected
	{
		get; set;
	}
}
