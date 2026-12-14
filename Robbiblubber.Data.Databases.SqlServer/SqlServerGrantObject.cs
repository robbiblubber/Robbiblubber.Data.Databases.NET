namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class describes an object of a schema in the grant wizard (<see cref="SqlServerGrantWizard"/>).</summary>
public sealed class SqlServerGrantObject
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="objectType">Object type of the permissions, for example <see cref="SqlServerGrantWizard.TABLE"/>.</param>
	/// <param name="kind">Kind, for example <see cref="CatalogKind.View"/>.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	public SqlServerGrantObject(string objectType, CatalogKind kind, string schema, string name)
	{
		ObjectType = objectType;
		Kind = kind;
		Schema = schema;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object type of the permissions: <see cref="SqlServerGrantWizard.TABLE"/>,
	///          <see cref="SqlServerGrantWizard.ROUTINE"/>, <see cref="SqlServerGrantWizard.TABLE_FUNCTION"/>,
	///          <see cref="SqlServerGrantWizard.SEQUENCE"/> or <see cref="SqlServerGrantWizard.SYNONYM"/>.</summary>
	public string ObjectType
	{
		get;
	}


	/// <summary>Gets the kind.</summary>
	public CatalogKind Kind
	{
		get;
	}


	/// <summary>Gets the schema.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets the name.</summary>
	public string Name
	{
		get;
	}


	/// <summary>Gets the name with the schema, as the statements use it, for example <c>dbo.Kunden</c>.</summary>
	public string QualifiedName
	{
		get { return SqlServerCatalog._Qualify(Schema, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return QualifiedName;
	}
}
