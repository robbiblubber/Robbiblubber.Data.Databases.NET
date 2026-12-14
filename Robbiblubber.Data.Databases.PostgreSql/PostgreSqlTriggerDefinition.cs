namespace Robbiblubber.Data.Databases.PostgreSql;

using Robbiblubber.Localization;



/// <summary>This class describes a PostgreSQL trigger, for the trigger editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new trigger.
///          <see cref="GetStatements"/> renames the trigger and changes its comment with ALTER TRIGGER and COMMENT; any other
///          change drops the trigger and creates it again, disabled again if it was disabled.</para>
///          <para>Constraint triggers and triggers that partitions inherit from their partitioned table are read-only
///          (<see cref="ReadOnlyReason"/>).</para></remarks>
public sealed class PostgreSqlTriggerDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema of the table, unquoted.</param>
	/// <param name="table">Table or view, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="view">Determines if the trigger belongs to a view.</param>
	public PostgreSqlTriggerDefinition(string schema, string table, string name, bool view = false)
	{
		Schema = schema;
		Table = table;
		Name = name;
		IsView = view;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema of the table, unquoted.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets the table or view, unquoted.</summary>
	public string Table
	{
		get;
	}


	/// <summary>Gets if the trigger belongs to a view.</summary>
	public bool IsView
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets when the trigger fires.</summary>
	public PostgreSqlTriggerTiming Timing
	{
		get; set;
	}


	/// <summary>Gets or sets the events.</summary>
	public PostgreSqlTriggerEvents Events
	{
		get; set;
	} = PostgreSqlTriggerEvents.INSERT;


	/// <summary>Gets the columns of <c>UPDATE OF</c>, unquoted; empty if every update fires the trigger.</summary>
	public List<string> UpdateColumns
	{
		get; private set;
	} = [];


	/// <summary>Gets or sets if the trigger fires for each row, otherwise once for each statement.</summary>
	public bool ForEachRow
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the condition (WHEN), NULL for none.</summary>
	public string? When
	{
		get; set;
	}


	/// <summary>Gets or sets the trigger function as it is written in SQL.</summary>
	public string Function
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the arguments of the function as they are written in SQL, separated by commas; NULL for none.</summary>
	public string? Arguments
	{
		get; set;
	}


	/// <summary>Gets or sets the name of the transition table with the old rows (REFERENCING OLD TABLE), NULL for none.</summary>
	public string? OldTable
	{
		get; set;
	}


	/// <summary>Gets or sets the name of the transition table with the new rows (REFERENCING NEW TABLE), NULL for none.</summary>
	public string? NewTable
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets why the trigger cannot be changed with the editor, NULL if it can.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name of the table as it is written in SQL.</summary>
	public string QualifiedTable
	{
		get { return PostgreSqlCatalog._Qualify(Schema, Table); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the state of the trigger in the database (<c>tgenabled</c>): <c>O</c> enabled, <c>D</c> disabled,
	///          <c>R</c> replica, <c>A</c> always.</summary>
	internal string _Enabled
	{
		get; set;
	} = "O";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a trigger from the database.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="schema">Schema of the table, unquoted.</param>
	/// <param name="table">Table or view, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such trigger.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no PostgreSQL catalog.</exception>
	public static async Task<PostgreSqlTriggerDefinition?> LoadAsync(ICatalog catalog, string schema, string table, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not PostgreSqlCatalog c) { throw new ArgumentException("The catalog is no PostgreSQL catalog.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(schema);
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(name);

		object?[]? row = (await c._QueryAsync("SELECT t.tgtype::int, pg_get_triggerdef(t.oid, true), t.tgenabled::text, quote_ident(pn.nspname) || '.' || quote_ident(p.proname), " +
											  "obj_description(t.oid, 'pg_trigger'), t.tgoldtable::text, t.tgnewtable::text, (t.tgconstraint <> 0), c.relkind::text, " +
											  "(SELECT array_agg(a.attname::text ORDER BY x.n) FROM unnest(t.tgattr::int2[]) WITH ORDINALITY x(a, n) " +
											  "JOIN pg_attribute a ON a.attrelid = t.tgrelid AND a.attnum = x.a), (t.tgparentid <> 0) " +
											  "FROM pg_trigger t JOIN pg_class c ON c.oid = t.tgrelid JOIN pg_namespace s ON s.oid = c.relnamespace " +
											  "JOIN pg_proc p ON p.oid = t.tgfoid JOIN pg_namespace pn ON pn.oid = p.pronamespace " +
											  "WHERE s.nspname = @s AND c.relname = @t AND t.tgname = @n AND NOT t.tgisinternal", cancellationToken,
											  ("s", schema), ("t", table), ("n", name)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		int type = (int) PostgreSqlCatalog._Long(row[0]);
		PostgreSqlTriggerDefinition rval = new(schema, table, name, (PostgreSqlCatalog._String(row[8]) == "v"))
		{
			Timing = (((type & 64) != 0) ? PostgreSqlTriggerTiming.INSTEAD_OF : ((type & 2) != 0) ? PostgreSqlTriggerTiming.BEFORE : PostgreSqlTriggerTiming.AFTER),
			Events = ((((type & 4) != 0) ? PostgreSqlTriggerEvents.INSERT : PostgreSqlTriggerEvents.NONE) | (((type & 16) != 0) ? PostgreSqlTriggerEvents.UPDATE : PostgreSqlTriggerEvents.NONE) |
					  (((type & 8) != 0) ? PostgreSqlTriggerEvents.DELETE : PostgreSqlTriggerEvents.NONE) | (((type & 32) != 0) ? PostgreSqlTriggerEvents.TRUNCATE : PostgreSqlTriggerEvents.NONE)),
			ForEachRow = ((type & 1) != 0),
			Function = (PostgreSqlCatalog._String(row[3]) ?? string.Empty),
			Comment = PostgreSqlCatalog._String(row[4]),
			OldTable = PostgreSqlCatalog._String(row[5]),
			NewTable = PostgreSqlCatalog._String(row[6]),
			_Enabled = (PostgreSqlCatalog._String(row[2]) ?? "O")
		};
		rval.UpdateColumns.AddRange(PostgreSqlCatalog._Strings(row[9]));
		_ReadDefinition(rval, (PostgreSqlCatalog._String(row[1]) ?? string.Empty));

		if(PostgreSqlCatalog._Bool(row[7])) { rval.ReadOnlyReason = "postgresql:trigger.readonly.constraint".LookUp("Constraint triggers are changed with SQL."); }
		else if(PostgreSqlCatalog._Bool(row[10]))
		{
			rval.ReadOnlyReason = "postgresql:trigger.readonly.partition".LookUp("The trigger belongs to the trigger of the partitioned table; change that one.");
		}
		return rval;
	}


	/// <summary>Gets the trigger functions of the database.</summary>
	/// <param name="catalog">Catalog of a PostgreSQL connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the qualified names of the functions that return <c>trigger</c>, outside the system schemas.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no PostgreSQL catalog.</exception>
	public static async Task<IReadOnlyList<string>> GetFunctionsAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		if(catalog is not PostgreSqlCatalog c) { throw new ArgumentException("The catalog is no PostgreSQL catalog.", nameof(catalog)); }

		return (await c._QueryAsync("SELECT quote_ident(n.nspname) || '.' || quote_ident(p.proname) FROM pg_proc p JOIN pg_namespace n ON n.oid = p.pronamespace " +
									"WHERE p.prorettype = 'trigger'::regtype AND n.nspname NOT IN ('pg_catalog', 'information_schema') AND n.nspname NOT LIKE 'pg\\_%' ORDER BY 1",
									cancellationToken).ConfigureAwait(false)).Select(m => PostgreSqlCatalog._String(m[0])!).Distinct().ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the condition and the arguments from the definition of a trigger.</summary>
	/// <param name="definition">Trigger.</param>
	/// <param name="sql">Result of <c>pg_get_triggerdef</c>.</param>
	private static void _ReadDefinition(PostgreSqlTriggerDefinition definition, string sql)
	{
		int execute = Math.Max(sql.LastIndexOf(" EXECUTE FUNCTION ", StringComparison.Ordinal), sql.LastIndexOf(" EXECUTE PROCEDURE ", StringComparison.Ordinal));
		if(execute < 0) { return; }

		string tail = sql[execute..];
		int open = tail.IndexOf('('), close = tail.LastIndexOf(')');
		if((open >= 0) && (close > open) && (tail[(open + 1)..close].Trim() is string args) && (args.Length > 0)) { definition.Arguments = args; }

		string head = sql[..execute];
		foreach(string i in new[] { " FOR EACH ROW WHEN ", " FOR EACH STATEMENT WHEN " })
		{
			int n = head.IndexOf(i, StringComparison.Ordinal);
			if(n >= 0) { definition.When = _PostgreSqlSql._Unwrap(head[(n + i.Length)..]); }
		}
	}


	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key; the text is looked up with <c>postgresql:trigger.error.</c> and the key.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return ("postgresql:trigger.error." + key).LookUp(text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the CREATE TRIGGER statement.</summary>
	/// <param name="name">Name as it is written in SQL.</param>
	/// <returns>Returns the statement.</returns>
	private string _GetCreateStatement(string name)
	{
		List<string> events = [];
		if(Events.HasFlag(PostgreSqlTriggerEvents.INSERT)) { events.Add("INSERT"); }
		if(Events.HasFlag(PostgreSqlTriggerEvents.UPDATE))
		{
			events.Add((UpdateColumns.Count == 0) ? "UPDATE" : ("UPDATE OF " + string.Join(", ", UpdateColumns.Select(PostgreSqlCatalog._Quote))));
		}
		if(Events.HasFlag(PostgreSqlTriggerEvents.DELETE)) { events.Add("DELETE"); }
		if(Events.HasFlag(PostgreSqlTriggerEvents.TRUNCATE)) { events.Add("TRUNCATE"); }

		string timing = Timing switch { PostgreSqlTriggerTiming.AFTER => "AFTER", PostgreSqlTriggerTiming.INSTEAD_OF => "INSTEAD OF", _ => "BEFORE" };
		string rval = ("CREATE TRIGGER " + name + " " + timing + " " + string.Join(" OR ", events) + " ON " + QualifiedTable);

		List<string> referencing = [];
		if(!string.IsNullOrWhiteSpace(OldTable)) { referencing.Add("OLD TABLE AS " + PostgreSqlCatalog._Quote(OldTable.Trim())); }
		if(!string.IsNullOrWhiteSpace(NewTable)) { referencing.Add("NEW TABLE AS " + PostgreSqlCatalog._Quote(NewTable.Trim())); }
		if(referencing.Count > 0) { rval += ("\nREFERENCING " + string.Join(" ", referencing)); }

		rval += (ForEachRow ? "\nFOR EACH ROW" : "\nFOR EACH STATEMENT");
		if(!string.IsNullOrWhiteSpace(When)) { rval += (" WHEN (" + When.Trim() + ")"); }
		rval += ("\nEXECUTE FUNCTION " + Function.Trim() + "(" + (Arguments?.Trim() ?? string.Empty) + ")");

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public PostgreSqlTriggerDefinition Clone()
	{
		PostgreSqlTriggerDefinition rval = (PostgreSqlTriggerDefinition) MemberwiseClone();
		rval.UpdateColumns = UpdateColumns.ToList();
		return rval;
	}


	/// <summary>Gets the CREATE TRIGGER statement.</summary>
	/// <returns>Returns the statement, without terminating semicolon.</returns>
	public string GetCreateStatement()
	{
		return _GetCreateStatement(PostgreSqlCatalog._Quote(Name));
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new trigger.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(PostgreSqlTriggerDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(string.IsNullOrWhiteSpace(Name)) { return _Error("name", "The trigger needs a name."); }
		if(Events == PostgreSqlTriggerEvents.NONE) { return _Error("events", "The trigger needs at least one event."); }
		if(string.IsNullOrWhiteSpace(Function)) { return _Error("function", "The trigger needs a trigger function."); }

		if(Timing == PostgreSqlTriggerTiming.INSTEAD_OF)
		{
			if(!IsView) { return _Error("insteadof", "INSTEAD OF triggers are only for views."); }
			if((!ForEachRow) || (When is not null) || (UpdateColumns.Count > 0) || Events.HasFlag(PostgreSqlTriggerEvents.TRUNCATE))
			{
				return _Error("insteadofrow", "INSTEAD OF triggers fire for each row, without condition, columns or TRUNCATE.");
			}
		}
		else if(IsView && ForEachRow) { return _Error("viewrow", "Row triggers of views are INSTEAD OF triggers."); }

		if(Events.HasFlag(PostgreSqlTriggerEvents.TRUNCATE) && ForEachRow) { return _Error("truncate", "TRUNCATE triggers fire for each statement."); }
		if((!string.IsNullOrWhiteSpace(OldTable)) || (!string.IsNullOrWhiteSpace(NewTable)))
		{
			if(Timing != PostgreSqlTriggerTiming.AFTER) { return _Error("transitiontiming", "Transition tables are only for AFTER triggers."); }
			if((!string.IsNullOrWhiteSpace(OldTable)) && (!Events.HasFlag(PostgreSqlTriggerEvents.UPDATE)) && (!Events.HasFlag(PostgreSqlTriggerEvents.DELETE)))
			{
				return _Error("oldtable", "The table of the old rows needs UPDATE or DELETE.");
			}
			if((!string.IsNullOrWhiteSpace(NewTable)) && (!Events.HasFlag(PostgreSqlTriggerEvents.INSERT)) && (!Events.HasFlag(PostgreSqlTriggerEvents.UPDATE)))
			{
				return _Error("newtable", "The table of the new rows needs INSERT or UPDATE.");
			}
		}
		return null;
	}


	/// <summary>Gets the statements that create the trigger or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new trigger.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(PostgreSqlTriggerDefinition? original)
	{
		List<string> rval = [];
		string name = PostgreSqlCatalog._Quote(Name);
		bool comment = ((original is null) ? (Comment is not null) : (Comment != original.Comment));

		if((original is not null) && (original._GetCreateStatement("x") != _GetCreateStatement("x")))
		{
			rval.Add("DROP TRIGGER " + PostgreSqlCatalog._Quote(original.Name) + " ON " + QualifiedTable);
			rval.Add(GetCreateStatement());
			if(original._Enabled != "O")
			{
				rval.Add("ALTER TABLE " + QualifiedTable + original._Enabled switch { "D" => " DISABLE", "R" => " ENABLE REPLICA", _ => " ENABLE ALWAYS" } + " TRIGGER " + name);
			}
			comment = (Comment is not null);
		}
		else if(original is null) { rval.Add(GetCreateStatement()); }
		else if(Name != original.Name) { rval.Add("ALTER TRIGGER " + PostgreSqlCatalog._Quote(original.Name) + " ON " + QualifiedTable + " RENAME TO " + name); }

		if(comment) { rval.Add("COMMENT ON TRIGGER " + name + " ON " + QualifiedTable + " IS " + ((Comment is null) ? "NULL" : PostgreSqlCatalog._Literal(Comment))); }
		return rval;
	}
}
