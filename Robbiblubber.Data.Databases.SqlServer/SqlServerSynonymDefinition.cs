namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class describes a SQL Server synonym, for the synonym editor.</summary>
/// <remarks><para>A synonym names an object of the same database, of another database (<see cref="TargetDatabase"/>) or of a
///          linked server (<see cref="TargetServer"/>). SQL Server cannot change a synonym: <see cref="GetStatements"/> drops it
///          and creates it again, which also renames it. Its permissions are lost then.</para></remarks>
public sealed class SqlServerSynonymDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	public SqlServerSynonymDefinition(string? database, string schema, string name)
	{
		Database = database;
		Schema = schema;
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


	/// <summary>Gets the schema.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the linked server of the target, NULL for this server.</summary>
	public string? TargetServer
	{
		get; set;
	}


	/// <summary>Gets or sets the database of the target, NULL for the database of the synonym.</summary>
	public string? TargetDatabase
	{
		get; set;
	}


	/// <summary>Gets or sets the schema of the target, NULL for the default schema of the user.</summary>
	public string? TargetSchema
	{
		get; set;
	}


	/// <summary>Gets or sets the name of the target object.</summary>
	public string TargetObject
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return SqlServerCatalog._Qualify(Schema, Name); }
	}


	/// <summary>Gets the target as it is written in SQL, for example <c>Lager.dbo.Artikel</c> or <c>Lager..Artikel</c>.</summary>
	public string Target
	{
		get
		{
			List<string> parts = [];
			if(TargetServer is string server) { parts.Add(SqlServerCatalog._Quote(server)); }
			if((TargetDatabase is string db) || (parts.Count > 0)) { parts.Add((TargetDatabase is null) ? string.Empty : SqlServerCatalog._Quote(TargetDatabase)); }
			if((TargetSchema is string schema) || (parts.Count > 0)) { parts.Add((TargetSchema is null) ? string.Empty : SqlServerCatalog._Quote(TargetSchema)); }
			parts.Add(SqlServerCatalog._Quote(TargetObject));
			return string.Join(".", parts);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a synonym from the database.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such synonym.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	public static async Task<SqlServerSynonymDefinition?> LoadAsync(ICatalog catalog, string? database, string schema, string name, CancellationToken cancellationToken = default)
	{
		SqlServerCatalog c = SqlServerDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(schema);
		ArgumentNullException.ThrowIfNull(name);

		object?[]? row = (await c._QueryAsync(database, "SELECT s.base_object_name FROM sys.synonyms s WHERE s.schema_id = SCHEMA_ID(" + SqlServerCatalog._Literal(schema) +
														") AND s.name = " + SqlServerCatalog._Literal(name), cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		SqlServerSynonymDefinition rval = new(database, schema, name);
		rval._SetTarget(SqlServerCatalog._String(row[0]) ?? string.Empty);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return SqlServerDefinitions._Error("synonym", key, text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the target from its text.</summary>
	/// <param name="target">Target with one to four parts, for example <c>[Lager].dbo.Artikel</c>.</param>
	internal void _SetTarget(string target)
	{
		List<string> parts = SqlServerCatalog._Split(target);
		while(parts.Count < 4) { parts.Insert(0, string.Empty); }
		TargetServer = SqlServerCatalog._NullIfEmpty(parts[^4]);
		TargetDatabase = SqlServerCatalog._NullIfEmpty(parts[^3]);
		TargetSchema = SqlServerCatalog._NullIfEmpty(parts[^2]);
		TargetObject = parts[^1];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////


	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public SqlServerSynonymDefinition Clone()
	{
		return (SqlServerSynonymDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new synonym.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(SqlServerSynonymDefinition? original)
	{
		if(!SqlServerDefinitions._IsValidName(Name)) { return _Error("name", "The synonym needs a name of at most 128 characters."); }
		if(string.IsNullOrWhiteSpace(TargetObject)) { return _Error("target", "The synonym needs a target object."); }
		if((TargetServer is not null) && (TargetDatabase is null)) { return _Error("server", "A target on a linked server needs its database."); }
		return null;
	}


	/// <summary>Gets the statements that create the synonym or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new synonym.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes. In another database than the
	///          database of the connection, the first statement is <c>USE</c>.</returns>
	/// <remarks>A changed synonym is dropped and created again; the new one is created before the old one is dropped if the name
	///          changes, so a failure leaves the old one.</remarks>
	public IReadOnlyList<string> GetStatements(SqlServerSynonymDefinition? original)
	{
		List<string> rval = [];
		string create = ("CREATE SYNONYM " + QualifiedName + " FOR " + Target);

		if(original is null) { rval.Add(create); }
		else if(Name != original.Name)
		{
			rval.Add(create);
			rval.Add("DROP SYNONYM " + original.QualifiedName);
		}
		else if(Target != original.Target)
		{
			rval.Add("DROP SYNONYM " + original.QualifiedName);
			rval.Add(create);
		}
		return SqlServerDefinitions._InDatabase(Database, rval);
	}
}
