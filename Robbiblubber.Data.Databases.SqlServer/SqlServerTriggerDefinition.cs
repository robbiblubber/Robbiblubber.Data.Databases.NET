namespace Robbiblubber.Data.Databases.SqlServer;

using Robbiblubber.Localization;



/// <summary>This class describes a DML trigger of a SQL Server table or view, for the trigger editor.</summary>
/// <remarks><para>The parts are read from the statement that SQL Server stores: the options after <c>WITH</c> (for example
///          <c>EXECUTE AS</c>), <c>AFTER</c> or <c>INSTEAD OF</c>, the events, <c>NOT FOR REPLICATION</c> and the body after
///          <c>AS</c>. Triggers of views are always <c>INSTEAD OF</c>.</para>
///          <para><see cref="GetStatements"/> writes <c>CREATE OR ALTER TRIGGER</c> and then <c>ENABLE</c> or
///          <c>DISABLE TRIGGER</c>. A renamed trigger is created under the new name and the old one is dropped. Encrypted
///          triggers and CLR triggers are read-only.</para></remarks>
public sealed class SqlServerTriggerDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema of the table; the trigger is in the same schema.</param>
	/// <param name="table">Table or view.</param>
	/// <param name="isView">Determines if the trigger belongs to a view.</param>
	/// <param name="name">Name.</param>
	public SqlServerTriggerDefinition(string? database, string schema, string table, bool isView, string name)
	{
		Database = database;
		Schema = schema;
		Table = table;
		IsView = isView;
		Name = name;
		InsteadOf = isView;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, NULL for the database of the connection.</summary>
	public string? Database
	{
		get;
	}


	/// <summary>Gets the schema of the table and the trigger.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets the table or view.</summary>
	public string Table
	{
		get;
	}


	/// <summary>Gets if the trigger belongs to a view.</summary>
	public bool IsView
	{
		get;
	}


	/// <summary>Gets or sets the name.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets if the trigger runs instead of the statement (<c>INSTEAD OF</c>), otherwise after it
	///          (<c>AFTER</c>).</summary>
	public bool InsteadOf
	{
		get; set;
	}


	/// <summary>Gets or sets if the trigger runs on <c>INSERT</c>.</summary>
	public bool OnInsert
	{
		get; set;
	}


	/// <summary>Gets or sets if the trigger runs on <c>UPDATE</c>.</summary>
	public bool OnUpdate
	{
		get; set;
	}


	/// <summary>Gets or sets if the trigger runs on <c>DELETE</c>.</summary>
	public bool OnDelete
	{
		get; set;
	}


	/// <summary>Gets or sets if the trigger does not run for replication agents (<c>NOT FOR REPLICATION</c>).</summary>
	public bool NotForReplication
	{
		get; set;
	}


	/// <summary>Gets or sets the options after <c>WITH</c>, for example <c>EXECUTE AS OWNER</c>; NULL for none.</summary>
	public string? Options
	{
		get; set;
	}


	/// <summary>Gets or sets the body: the statements after <c>AS</c>.</summary>
	public string Body
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if the trigger is enabled.</summary>
	public bool Enabled
	{
		get; set;
	} = true;


	/// <summary>Gets why the trigger cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return SqlServerCatalog._Qualify(Schema, Name); }
	}


	/// <summary>Gets the qualified name of the table as it is written in SQL.</summary>
	public string QualifiedTable
	{
		get { return SqlServerCatalog._Qualify(Schema, Table); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a trigger from the database.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="schema">Schema of the trigger.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such trigger of a table or view.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	public static async Task<SqlServerTriggerDefinition?> LoadAsync(ICatalog catalog, string? database, string schema, string name, CancellationToken cancellationToken = default)
	{
		SqlServerCatalog c = SqlServerDefinitions._Catalog(catalog);
		ArgumentNullException.ThrowIfNull(schema);
		ArgumentNullException.ThrowIfNull(name);

		object?[]? row = (await c._QueryAsync(database, "SELECT OBJECT_NAME(t.parent_id), p.type, t.is_disabled, t.is_instead_of_trigger, t.is_not_for_replication, t.type, m.definition, " +
														"(SELECT COUNT(*) FROM sys.trigger_events e WHERE e.object_id = t.object_id AND e.type = 1), " +
														"(SELECT COUNT(*) FROM sys.trigger_events e WHERE e.object_id = t.object_id AND e.type = 2), " +
														"(SELECT COUNT(*) FROM sys.trigger_events e WHERE e.object_id = t.object_id AND e.type = 3), t.is_ms_shipped " +
														"FROM sys.triggers t JOIN sys.objects o ON o.object_id = t.object_id JOIN sys.objects p ON p.object_id = t.parent_id " +
														"LEFT JOIN sys.sql_modules m ON m.object_id = t.object_id " +
														"WHERE t.parent_class = 1 AND o.schema_id = SCHEMA_ID(" + SqlServerCatalog._Literal(schema) + ") AND t.name = " +
														SqlServerCatalog._Literal(name), cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		SqlServerTriggerDefinition rval = new(database, schema, SqlServerCatalog._String(row[0]) ?? string.Empty, (SqlServerCatalog._String(row[1])?.Trim() == "V"), name)
		{
			Enabled = (!SqlServerCatalog._Bool(row[2])),
			InsteadOf = SqlServerCatalog._Bool(row[3]),
			NotForReplication = SqlServerCatalog._Bool(row[4]),
			OnInsert = ((SqlServerCatalog._Long(row[7]) ?? 0) > 0),
			OnUpdate = ((SqlServerCatalog._Long(row[8]) ?? 0) > 0),
			OnDelete = ((SqlServerCatalog._Long(row[9]) ?? 0) > 0)
		};
		if(SqlServerCatalog._String(row[5])?.Trim() == "TA")
		{
			rval.ReadOnlyReason = "sqlserver:trigger.readonly.clr".LookUp("The trigger is implemented in an assembly (CLR).");
		}
		else if(SqlServerCatalog._String(row[6]) is not string text)
		{
			rval.ReadOnlyReason = "sqlserver:trigger.readonly.encrypted".LookUp("The trigger is encrypted; its definition cannot be read.");
		}
		else if(!rval._Parse(text))
		{
			rval.ReadOnlyReason = "sqlserver:trigger.readonly.parse".LookUp("The definition of the trigger cannot be read; change it with a script.");
		}
		if(SqlServerCatalog._Bool(row[10])) { rval.ReadOnlyReason ??= "sqlserver:trigger.readonly.system".LookUp("The trigger belongs to SQL Server."); }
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
		return SqlServerDefinitions._Error("trigger", key, text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the options and the body of the trigger from its statement.</summary>
	/// <param name="text">Statement.</param>
	/// <returns>Returns TRUE if the statement could be read, otherwise returns FALSE.</returns>
	private bool _Parse(string text)
	{
		if((_SqlServerModule._Read(text) is not _SqlServerModule m) || (m.Kind != "TRIGGER") || (m._Word(m.Index) != "ON")) { return false; }

		m.Index++;
		int index = m.Index;
		if(SqlServerDefinitions._ReadName(m.Tokens, text, ref index) is null) { return false; }
		m.Index = index;

		Options = m._ReadWith("FOR", "AFTER", "INSTEAD");
		if(m._Word(m.Index) == "INSTEAD") { m.Index += 2; }
		else if(m._Word(m.Index) is "FOR" or "AFTER") { m.Index++; }
		else { return false; }

		while(m._Word(m.Index) is "INSERT" or "UPDATE" or "DELETE" or ",") { m.Index++; }
		if((m._Word(m.Index) == "WITH") && (m._Word(m.Index + 1) == "APPEND")) { m.Index += 2; }
		if((m._Word(m.Index) == "NOT") && (m._Word(m.Index + 1) == "FOR") && (m._Word(m.Index + 2) == "REPLICATION")) { m.Index += 3; }

		if(m._ReadBody() is not string body) { return false; }
		Body = body.TrimEnd().TrimEnd(';').TrimEnd();
		return true;
	}


	/// <summary>Gets the statement that creates the trigger or changes it.</summary>
	/// <param name="name">Name of the trigger.</param>
	/// <param name="createOrAlter">Determines if the statement is <c>CREATE OR ALTER</c>, otherwise <c>CREATE</c>.</param>
	/// <returns>Returns the statement.</returns>
	private string _GetCreateStatement(string name, bool createOrAlter)
	{
		List<string> events = [];
		if(OnInsert) { events.Add("INSERT"); }
		if(OnUpdate) { events.Add("UPDATE"); }
		if(OnDelete) { events.Add("DELETE"); }

		return ((createOrAlter ? "CREATE OR ALTER TRIGGER " : "CREATE TRIGGER ") + SqlServerCatalog._Qualify(Schema, name) + " ON " + QualifiedTable +
				(string.IsNullOrWhiteSpace(Options) ? string.Empty : (" WITH " + Options.Trim())) + "\n" + (InsteadOf ? "INSTEAD OF " : "AFTER ") +
				string.Join(", ", events) + (NotForReplication ? " NOT FOR REPLICATION" : string.Empty) + "\nAS\n" + Body.Trim());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public SqlServerTriggerDefinition Clone()
	{
		return (SqlServerTriggerDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new trigger.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(SqlServerTriggerDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!SqlServerDefinitions._IsValidName(Name)) { return _Error("name", "The trigger needs a name of at most 128 characters."); }
		if(!(OnInsert || OnUpdate || OnDelete)) { return _Error("events", "The trigger needs at least one event: INSERT, UPDATE or DELETE."); }
		if(IsView && (!InsteadOf)) { return _Error("view", "Triggers of views run instead of the statement (INSTEAD OF)."); }
		if(string.IsNullOrWhiteSpace(Body)) { return _Error("body", "The trigger needs a body."); }
		return null;
	}


	/// <summary>Gets the statements that create the trigger or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new trigger.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes. In another database than the
	///          database of the connection, the first statement is <c>USE</c>.</returns>
	public IReadOnlyList<string> GetStatements(SqlServerTriggerDefinition? original)
	{
		List<string> rval = [];
		bool created = true;

		if(original is null) { rval.Add(_GetCreateStatement(Name, false)); }
		else if(Name != original.Name)
		{
			rval.Add(_GetCreateStatement(Name, false));
			rval.Add("DROP TRIGGER " + original.QualifiedName);
		}
		else if(_GetCreateStatement(Name, true) != original._GetCreateStatement(Name, true)) { rval.Add(_GetCreateStatement(Name, true)); }
		else { created = false; }

		if((!Enabled) && (created || (original?.Enabled == true))) { rval.Add("DISABLE TRIGGER " + QualifiedName + " ON " + QualifiedTable); }
		else if(Enabled && (original?.Enabled == false) && (Name == original.Name)) { rval.Add("ENABLE TRIGGER " + QualifiedName + " ON " + QualifiedTable); }
		return SqlServerDefinitions._InDatabase(Database, rval);
	}
}
