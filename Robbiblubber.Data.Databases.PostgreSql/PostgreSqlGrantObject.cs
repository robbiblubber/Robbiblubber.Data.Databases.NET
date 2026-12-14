namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class holds an object of a schema that the grant wizard (<see cref="PostgreSqlGrantWizard"/>) can grant
///          privileges on.</summary>
public sealed class PostgreSqlGrantObject
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="objectType">Object type as it is written in GRANT: <c>TABLE</c>, <c>SEQUENCE</c>, <c>FUNCTION</c> or
	///                          <c>PROCEDURE</c>.</param>
	/// <param name="kind">Kind of the object.</param>
	/// <param name="name">Name, with the arguments for routines, without the schema.</param>
	/// <param name="sqlName">Name as it is written in GRANT after the object type: the qualified name, the signature for
	///                       routines.</param>
	/// <param name="owner">Owner.</param>
	public PostgreSqlGrantObject(string objectType, CatalogKind kind, string name, string sqlName, string owner)
	{
		ObjectType = objectType;
		Kind = kind;
		Name = name;
		SqlName = sqlName;
		Owner = owner;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object type as it is written in GRANT: <c>TABLE</c> (also for views, materialized views and foreign
	///          tables), <c>SEQUENCE</c>, <c>FUNCTION</c> or <c>PROCEDURE</c>.</summary>
	public string ObjectType
	{
		get;
	}


	/// <summary>Gets the kind of the object, for example <see cref="CatalogKind.View"/>.</summary>
	public CatalogKind Kind
	{
		get;
	}


	/// <summary>Gets the name, with the arguments for routines, without the schema.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the name as it is written in GRANT after the object type: the qualified name, the signature for routines.</summary>
	public string SqlName
	{
		get;
	}


	/// <summary>Gets the owner.</summary>
	public string Owner
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return (ObjectType + " " + SqlName);
	}
}
