namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class holds an object of a database that the grant wizard (<see cref="MySqlBaseGrantWizard"/>) can grant
///          privileges on.</summary>
public sealed class MySqlBaseGrantObject
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="objectType">Object type: <see cref="MySqlBasePrivileges.TABLE"/> (also for views and sequences),
	///                          <see cref="MySqlBasePrivileges.FUNCTION"/> or <see cref="MySqlBasePrivileges.PROCEDURE"/>.</param>
	/// <param name="kind">Kind of the object.</param>
	/// <param name="database">Database.</param>
	/// <param name="name">Name.</param>
	public MySqlBaseGrantObject(string objectType, CatalogKind kind, string database, string name)
	{
		ArgumentNullException.ThrowIfNull(objectType);
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(name);

		ObjectType = objectType;
		Kind = kind;
		Database = database;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object type: <see cref="MySqlBasePrivileges.TABLE"/> (also for views and sequences),
	///          <see cref="MySqlBasePrivileges.FUNCTION"/> or <see cref="MySqlBasePrivileges.PROCEDURE"/>.</summary>
	public string ObjectType
	{
		get;
	}


	/// <summary>Gets the kind of the object, for example <see cref="CatalogKind.View"/>.</summary>
	public CatalogKind Kind
	{
		get;
	}


	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the name.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the object as it is written in GRANT after ON, for example <c>`sales`.`orders`</c> or
	///          <c>FUNCTION `sales`.`net`</c>.</summary>
	public string SqlName
	{
		get
		{
			string rval = (MySqlBaseCatalog._Backtick(Database) + "." + MySqlBaseCatalog._Backtick(Name));
			return ((ObjectType == MySqlBasePrivileges.TABLE) ? rval : (ObjectType + " " + rval));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return SqlName;
	}
}
