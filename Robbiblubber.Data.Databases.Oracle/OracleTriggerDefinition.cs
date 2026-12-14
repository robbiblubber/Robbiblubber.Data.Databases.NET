namespace Robbiblubber.Data.Databases.Oracle;

using System.Text.RegularExpressions;



/// <summary>This class describes an Oracle DML trigger on a table or a view, for the trigger editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new trigger. Changes are
///          written with <c>CREATE OR REPLACE TRIGGER</c>; if only the state changes, <c>ALTER TRIGGER … ENABLE</c> or
///          <c>DISABLE</c> is used. The table of an existing trigger cannot be changed.</para>
///          <para>Compound triggers, triggers on schemas, databases and nested tables, <c>CALL</c> triggers and triggers with
///          <c>PRECEDES</c> can only be viewed (<see cref="ReadOnlyReason"/>); <c>FOLLOWS</c> is kept.</para>
///          <para>Oracle creates triggers with compilation errors; the catalog then throws an
///          <see cref="OracleCompilationException"/>.</para></remarks>
public sealed class OracleTriggerDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constants                                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Timing before the statement or the row.</summary>
	public const string BEFORE = "BEFORE";

	/// <summary>Timing after the statement or the row.</summary>
	public const string AFTER = "AFTER";

	/// <summary>Timing instead of the statement, for views.</summary>
	public const string INSTEAD_OF = "INSTEAD OF";

	/// <summary>Pattern of a correlation name in <c>ALL_TRIGGERS.REFERENCING_NAMES</c>.</summary>
	private static readonly Regex _Referencing = new("\\b(OLD|NEW|PARENT)\\s+AS\\s+(\"[^\"]+\"|\\S+)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="owner">Owner as the data dictionary stores it.</param>
	/// <param name="name">Name as the data dictionary stores it.</param>
	/// <param name="tableOwner">Owner of the table or view.</param>
	/// <param name="table">Name of the table or view.</param>
	/// <param name="isView">Determines if the trigger belongs to a view.</param>
	public OracleTriggerDefinition(string owner, string name, string tableOwner, string table, bool isView = false)
	{
		Owner = owner;
		Name = name;
		TableOwner = tableOwner;
		Table = table;
		IsView = isView;
		Timing = (isView ? INSTEAD_OF : BEFORE);
		ForEachRow = isView;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the owner.</summary>
	public string Owner
	{
		get;
	}


	/// <summary>Gets or sets the name as the data dictionary stores it.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets the owner of the table or view.</summary>
	public string TableOwner
	{
		get;
	}


	/// <summary>Gets the name of the table or view.</summary>
	public string Table
	{
		get;
	}


	/// <summary>Gets if the trigger belongs to a view.</summary>
	public bool IsView
	{
		get;
	}


	/// <summary>Gets or sets the timing: <see cref="BEFORE"/>, <see cref="AFTER"/> or <see cref="INSTEAD_OF"/>.</summary>
	public string Timing
	{
		get; set;
	}


	/// <summary>Gets or sets if the trigger fires on <c>INSERT</c>.</summary>
	public bool OnInsert
	{
		get; set;
	} = true;


	/// <summary>Gets or sets if the trigger fires on <c>UPDATE</c>.</summary>
	public bool OnUpdate
	{
		get; set;
	}


	/// <summary>Gets or sets if the trigger fires on <c>DELETE</c>.</summary>
	public bool OnDelete
	{
		get; set;
	}


	/// <summary>Gets or sets the columns of <c>UPDATE OF</c> as the data dictionary stores them; empty for all columns.</summary>
	public List<string> UpdateColumns
	{
		get; set;
	} = [];


	/// <summary>Gets or sets if the trigger fires for each row (<c>FOR EACH ROW</c>).</summary>
	public bool ForEachRow
	{
		get; set;
	}


	/// <summary>Gets or sets the correlation name of the old row, as it is written in SQL; <c>OLD</c> by default.</summary>
	public string OldName
	{
		get; set;
	} = "OLD";


	/// <summary>Gets or sets the correlation name of the new row, as it is written in SQL; <c>NEW</c> by default.</summary>
	public string NewName
	{
		get; set;
	} = "NEW";


	/// <summary>Gets or sets the condition of <c>WHEN</c>, without parentheses; NULL for none.</summary>
	public string? When
	{
		get; set;
	}


	/// <summary>Gets or sets the PL/SQL block, from <c>DECLARE</c> or <c>BEGIN</c> to <c>END;</c>.</summary>
	public string Body
	{
		get; set;
	} = "BEGIN\n    NULL;\nEND;";


	/// <summary>Gets or sets if the trigger is enabled.</summary>
	public bool Enabled
	{
		get; set;
	} = true;


	/// <summary>Gets the triggers this trigger follows, as they are written in SQL; they are kept.</summary>
	public IReadOnlyList<string> Follows
	{
		get; private set;
	} = [];


	/// <summary>Gets why the trigger can only be viewed, NULL if it can be changed.</summary>
	public string? ReadOnlyReason
	{
		get; private set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return _OracleDefinitions._Qualify(Owner, Name); }
	}


	/// <summary>Gets the qualified name of the table or view as it is written in SQL.</summary>
	public string QualifiedTable
	{
		get { return _OracleDefinitions._Qualify(TableOwner, Table); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a trigger from the database.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such trigger.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public static async Task<OracleTriggerDefinition?> LoadAsync(ICatalog catalog, string owner, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not OracleCatalog c) { throw new ArgumentException("The catalog is no Oracle catalog.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(owner);
		ArgumentNullException.ThrowIfNull(name);

		List<object?[]> rows = await c._QueryAsync("SELECT trigger_type, triggering_event, base_object_type, table_owner, table_name, referencing_names, when_clause, " +
												   "status, action_type, trigger_body, crossedition FROM all_triggers WHERE owner = :o AND trigger_name = :n",
												   cancellationToken, ("o", owner), ("n", name)).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		object?[] row = rows[0];
		string type = (OracleCatalog._String(row[0]) ?? string.Empty);
		string events = (OracleCatalog._String(row[1]) ?? string.Empty);
		string baseType = (OracleCatalog._String(row[2]) ?? string.Empty).Trim();
		OracleTriggerDefinition rval = new(owner, name, (OracleCatalog._String(row[3]) ?? string.Empty).Trim(), (OracleCatalog._String(row[4]) ?? string.Empty).Trim(), (baseType == "VIEW"))
		{
			Timing = (type.StartsWith(INSTEAD_OF, StringComparison.Ordinal) ? INSTEAD_OF : (type.StartsWith(AFTER, StringComparison.Ordinal) ? AFTER : BEFORE)),
			OnInsert = events.Contains("INSERT", StringComparison.Ordinal),
			OnUpdate = events.Contains("UPDATE", StringComparison.Ordinal),
			OnDelete = events.Contains("DELETE", StringComparison.Ordinal),
			ForEachRow = (type.Contains("EACH ROW", StringComparison.Ordinal) || type.StartsWith(INSTEAD_OF, StringComparison.Ordinal)),
			When = OracleCatalog._String(row[6])?.Trim() is string when && (when.Length > 0) ? when : null,
			Body = (OracleCatalog._String(row[9]) ?? string.Empty).TrimEnd('\0').Trim(),
			Enabled = (OracleCatalog._String(row[7]) == "ENABLED")
		};

		foreach(Match i in _Referencing.Matches(OracleCatalog._String(row[5]) ?? string.Empty))
		{
			string value = i.Groups[2].Value;
			if(i.Groups[1].Value.Equals("OLD", StringComparison.OrdinalIgnoreCase)) { rval.OldName = value; }
			else if(i.Groups[1].Value.Equals("NEW", StringComparison.OrdinalIgnoreCase)) { rval.NewName = value; }
		}

		if(rval.OnUpdate)
		{
			rval.UpdateColumns = (await c._QueryAsync("SELECT column_name FROM all_trigger_cols WHERE trigger_owner = :o AND trigger_name = :n AND column_list = 'YES' " +
													  "ORDER BY column_name", cancellationToken, ("o", owner), ("n", name)).ConfigureAwait(false))
								 .Select(m => OracleCatalog._String(m[0]) ?? string.Empty).Where(m => m.Length > 0).ToList();
		}

		List<object?[]> ordering = await c._QueryAsync("SELECT referenced_trigger_owner, referenced_trigger_name, ordering_type FROM all_trigger_ordering " +
													   "WHERE trigger_owner = :o AND trigger_name = :n", cancellationToken, ("o", owner), ("n", name)).ConfigureAwait(false);
		rval.Follows = ordering.Where(m => OracleCatalog._String(m[2]) == "FOLLOWS")
							   .Select(m => _OracleDefinitions._Qualify(OracleCatalog._String(m[0]) ?? string.Empty, OracleCatalog._String(m[1]) ?? string.Empty)).ToList();

		if(baseType is not ("TABLE" or "VIEW"))
		{
			rval.ReadOnlyReason = _OracleDefinitions._Error("trigger", "readonly.base", "Triggers on $type cannot be edited here.", ("type", baseType));
		}
		else if(type == "COMPOUND")
		{
			rval.ReadOnlyReason = _OracleDefinitions._Error("trigger", "readonly.compound", "Compound triggers cannot be edited here.");
		}
		else if(OracleCatalog._String(row[8]) == "CALL")
		{
			rval.ReadOnlyReason = _OracleDefinitions._Error("trigger", "readonly.call", "Triggers with CALL cannot be edited here.");
		}
		else if((ordering.Count > rval.Follows.Count) || (OracleCatalog._String(row[10]) is string cross && (cross != "NO")))
		{
			rval.ReadOnlyReason = _OracleDefinitions._Error("trigger", "readonly.edition", "Crossedition triggers and triggers with PRECEDES cannot be edited here.");
		}
		else if(events.Split(" OR ").Any(m => m is not ("INSERT" or "UPDATE" or "DELETE")))
		{
			rval.ReadOnlyReason = _OracleDefinitions._Error("trigger", "readonly.events", "The trigger fires on events that cannot be edited here.");
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public OracleTriggerDefinition Clone()
	{
		OracleTriggerDefinition rval = (OracleTriggerDefinition) MemberwiseClone();
		rval.UpdateColumns = [.. UpdateColumns];
		return rval;
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new trigger.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(OracleTriggerDefinition? original)
	{
		if(original?.ReadOnlyReason is string reason) { return reason; }
		if(!_OracleDefinitions._IsValidName(Name)) { return _OracleDefinitions._Error("trigger", "name", "The trigger needs a name of at most 128 bytes, without double quotes."); }
		if((original is not null) && ((TableOwner != original.TableOwner) || (Table != original.Table)))
		{
			return _OracleDefinitions._Error("trigger", "table", "The table of a trigger cannot be changed.");
		}
		if(Timing is not (BEFORE or AFTER or INSTEAD_OF)) { return _OracleDefinitions._Error("trigger", "timing", "The timing is not valid."); }
		if(IsView != (Timing == INSTEAD_OF))
		{
			return (IsView ? _OracleDefinitions._Error("trigger", "viewtiming", "Triggers on views fire INSTEAD OF the statement.")
						   : _OracleDefinitions._Error("trigger", "insteadof", "Only triggers on views can fire INSTEAD OF the statement."));
		}
		if(!(OnInsert || OnUpdate || OnDelete)) { return _OracleDefinitions._Error("trigger", "events", "The trigger needs at least one event."); }
		if((UpdateColumns.Count > 0) && (!OnUpdate)) { return _OracleDefinitions._Error("trigger", "columns", "Columns can only be given for UPDATE."); }
		if((UpdateColumns.Count > 0) && IsView) { return _OracleDefinitions._Error("trigger", "viewcolumns", "Triggers on views cannot fire on the update of columns."); }
		if(UpdateColumns.Any(m => m.Trim().Length == 0)) { return _OracleDefinitions._Error("trigger", "column", "A column is empty."); }
		if(IsView && (!ForEachRow)) { return _OracleDefinitions._Error("trigger", "viewrow", "Triggers on views fire for each row."); }
		if((When is not null) && (!ForEachRow || IsView))
		{
			return _OracleDefinitions._Error("trigger", "when", "A condition can only be given for row triggers on tables.");
		}
		if((OldName.Trim().Length == 0) || (NewName.Trim().Length == 0))
		{
			return _OracleDefinitions._Error("trigger", "referencing", "The correlation names must not be empty.");
		}
		if(Body.Trim().Length == 0) { return _OracleDefinitions._Error("trigger", "body", "The trigger needs a PL/SQL block."); }
		return null;
	}


	/// <summary>Gets the statement that creates the trigger.</summary>
	/// <returns>Returns the statement.</returns>
	public string GetCreateStatement()
	{
		return _GetCreateStatement(QualifiedName, true);
	}


	/// <summary>Gets the statements that create the trigger or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new trigger.</param>
	/// <returns>Returns the statements; empty if nothing changes.</returns>
	/// <remarks>The trigger is renamed last, so a failing change leaves its name as it was.</remarks>
	public IReadOnlyList<string> GetStatements(OracleTriggerDefinition? original)
	{
		if(original is null) { return [GetCreateStatement()]; }

		List<string> rval = [];
		if(_GetCreateStatement(original.QualifiedName, false) != original._GetCreateStatement(original.QualifiedName, false))
		{
			rval.Add(_GetCreateStatement(original.QualifiedName, true));
		}
		else if(Enabled != original.Enabled)
		{
			rval.Add("ALTER TRIGGER " + original.QualifiedName + (Enabled ? " ENABLE" : " DISABLE"));
		}
		if(Name != original.Name) { rval.Add("ALTER TRIGGER " + original.QualifiedName + " RENAME TO " + _OracleDefinitions._Quote(Name)); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement that creates the trigger.</summary>
	/// <param name="name">Qualified name of the trigger.</param>
	/// <param name="state">Determines if <c>DISABLE</c> is written for a disabled trigger.</param>
	/// <returns>Returns the statement.</returns>
	private string _GetCreateStatement(string name, bool state)
	{
		List<string> events = [];
		if(OnInsert) { events.Add("INSERT"); }
		if(OnUpdate) { events.Add("UPDATE" + ((UpdateColumns.Count == 0) ? string.Empty : (" OF " + string.Join(", ", UpdateColumns.Select(m => _OracleDefinitions._Quote(m.Trim())))))); }
		if(OnDelete) { events.Add("DELETE"); }

		string old = OldName.Trim();
		string @new = NewName.Trim();
		string referencing = (((!old.Equals("OLD", StringComparison.OrdinalIgnoreCase)) || (!@new.Equals("NEW", StringComparison.OrdinalIgnoreCase)))
							  ? ("\nREFERENCING OLD AS " + old + " NEW AS " + @new) : string.Empty);

		return ("CREATE OR REPLACE TRIGGER " + name + "\n" + Timing + " " + string.Join(" OR ", events) + " ON " + QualifiedTable + referencing +
				((ForEachRow && (!IsView)) ? "\nFOR EACH ROW" : string.Empty) + ((Follows.Count == 0) ? string.Empty : ("\nFOLLOWS " + string.Join(", ", Follows))) +
				((Enabled || (!state)) ? string.Empty : "\nDISABLE") + ((When is null) ? string.Empty : ("\nWHEN (" + When.Trim() + ")")) + "\n" + Body.Trim());
	}
}
