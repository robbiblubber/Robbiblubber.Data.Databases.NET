namespace Robbiblubber.Data.Databases.SqlServer;

using Robbiblubber.Localization;



/// <summary>This class describes a SQL Server schema, for the schema editor.</summary>
/// <remarks>A new schema is created with <c>CREATE SCHEMA … AUTHORIZATION</c>; of an existing schema only the owner can be
///          changed (<c>ALTER AUTHORIZATION</c>), since SQL Server cannot rename schemas.</remarks>
public sealed class SqlServerSchemaDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="name">Name.</param>
	public SqlServerSchemaDefinition(string? database, string name)
	{
		Database = database;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, NULL for the database of the connection.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the owner: a user or role of the database; NULL for the user that creates the schema.</summary>
	public string? Owner
	{
		get; set;
	}


	/// <summary>Gets the users and roles of the database that can own a schema, sorted by name.</summary>
	public IReadOnlyList<string> Principals
	{
		get; private set;
	} = [];


	/// <summary>Gets why the schema cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a schema from the database, or only the principals for a new schema.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="name">Name; NULL reads only the principals for a new schema.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such schema.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	public static async Task<SqlServerSchemaDefinition?> LoadAsync(ICatalog catalog, string? database, string? name, CancellationToken cancellationToken = default)
	{
		SqlServerCatalog c = SqlServerDefinitions._Catalog(catalog);
		List<string> principals = (await c._QueryAsync(database, "SELECT p.name FROM sys.database_principals p WHERE p.type IN ('S', 'U', 'G', 'R', 'A', 'E', 'X', 'C', 'K') " +
																 "AND p.name NOT IN ('sys', 'INFORMATION_SCHEMA', 'guest', 'public') ORDER BY p.name", cancellationToken).ConfigureAwait(false))
								  .Select(m => SqlServerCatalog._String(m[0]) ?? string.Empty).Where(m => m.Length > 0).Distinct().ToList();
		if(name is null) { return new SqlServerSchemaDefinition(database, string.Empty) { Principals = principals }; }

		object?[]? row = (await c._QueryAsync(database, "SELECT USER_NAME(s.principal_id), s.schema_id FROM sys.schemas s WHERE s.name = " + SqlServerCatalog._Literal(name),
											  cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		long id = (SqlServerCatalog._Long(row[1]) ?? 0);
		return new SqlServerSchemaDefinition(database, name)
		{
			Owner = SqlServerCatalog._String(row[0]),
			Principals = principals,
			ReadOnlyReason = (((id < 5) || ((id >= 16384) && (id <= 16393)))
							  ? "sqlserver:schema.readonly.system".LookUp("The schema $name belongs to SQL Server.", ("name", name)) : null)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public SqlServerSchemaDefinition Clone()
	{
		return (SqlServerSchemaDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new schema.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(SqlServerSchemaDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!SqlServerDefinitions._IsValidName(Name)) { return SqlServerDefinitions._Error("schema", "name", "The schema needs a name of at most 128 characters."); }
		if((original is not null) && (Name != original.Name)) { return SqlServerDefinitions._Error("schema", "rename", "SQL Server cannot rename schemas."); }
		if((original is not null) && (Owner is null)) { return SqlServerDefinitions._Error("schema", "owner", "The schema needs an owner."); }
		return null;
	}


	/// <summary>Gets the statements that create the schema or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new schema.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes. In another database than the
	///          database of the connection, the first statement is <c>USE</c>.</returns>
	public IReadOnlyList<string> GetStatements(SqlServerSchemaDefinition? original)
	{
		List<string> rval = [];
		if(original is null)
		{
			rval.Add("CREATE SCHEMA " + SqlServerCatalog._Quote(Name) + ((Owner is null) ? string.Empty : (" AUTHORIZATION " + SqlServerCatalog._Quote(Owner))));
		}
		else if((Owner is not null) && (!string.Equals(Owner, original.Owner, StringComparison.Ordinal)))
		{
			rval.Add("ALTER AUTHORIZATION ON SCHEMA::" + SqlServerCatalog._Quote(Name) + " TO " + SqlServerCatalog._Quote(Owner));
		}
		return SqlServerDefinitions._InDatabase(Database, rval);
	}
}
