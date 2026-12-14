namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class describes an event of a server of the MySQL family, for the event editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new event.
///          <see cref="GetStatements"/> changes an event with one <c>ALTER EVENT</c> that holds the parts that have changed,
///          including the new name.</para>
///          <para>An event runs once (<see cref="ExecuteAt"/>) or again and again (<see cref="IntervalValue"/> and
///          <see cref="IntervalUnit"/>, optionally from <see cref="Starts"/> to <see cref="Ends"/>). Times are literals such as
///          <c>2030-01-01 12:00:00</c>, which are quoted, or expressions such as <c>CURRENT_TIMESTAMP + INTERVAL 1 HOUR</c>.
///          Events only run while the event scheduler runs (<see cref="GetSchedulerAsync"/>).</para></remarks>
public sealed class MySqlBaseEventDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>The event is enabled.</summary>
	public const string ENABLED = "ENABLED";

	/// <summary>The event is disabled.</summary>
	public const string DISABLED = "DISABLED";

	/// <summary>The event runs on the source server, not on replicas.</summary>
	public const string SLAVESIDE_DISABLED = "SLAVESIDE_DISABLED";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the units of intervals.</summary>
	public static readonly IReadOnlyList<string> UNITS = ["SECOND", "MINUTE", "HOUR", "DAY", "WEEK", "MONTH", "QUARTER", "YEAR", "MINUTE_SECOND", "HOUR_SECOND",
														 "HOUR_MINUTE", "DAY_SECOND", "DAY_MINUTE", "DAY_HOUR", "YEAR_MONTH"];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public MySqlBaseEventDefinition(MySqlBaseCatalog catalog, string database, string name)
	{
		ArgumentNullException.ThrowIfNull(catalog);

		_Catalog = catalog;
		Database = database;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of an event from the database.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such event.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no catalog of the MySQL family.</exception>
	public static async Task<MySqlBaseEventDefinition?> LoadAsync(ICatalog catalog, string database, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not MySqlBaseCatalog c) { throw new ArgumentException("The catalog is no catalog of the MySQL family.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(name);

		object?[]? row = (await c._QueryAsync("SELECT EVENT_TYPE, EXECUTE_AT, INTERVAL_VALUE, INTERVAL_FIELD, STARTS, ENDS, ON_COMPLETION, STATUS, EVENT_COMMENT, " +
											  "EVENT_DEFINITION, DEFINER FROM information_schema.EVENTS WHERE EVENT_SCHEMA = @d AND EVENT_NAME = @n",
											  cancellationToken, ("d", database), ("n", name)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		string interval = (MySqlBaseCatalog._String(row[2]) ?? string.Empty).Trim();
		if((interval.Length >= 2) && interval.StartsWith('\'') && interval.EndsWith('\'')) { interval = interval[1..^1]; }

		return new MySqlBaseEventDefinition(c, database, name)
		{
			IsRecurring = ((MySqlBaseCatalog._String(row[0]) ?? string.Empty).ToUpperInvariant() == "RECURRING"),
			ExecuteAt = _MySqlBaseDefinitions._TimeText(row[1]),
			IntervalValue = interval,
			IntervalUnit = (MySqlBaseCatalog._String(row[3]) ?? "DAY").ToUpperInvariant(),
			Starts = _MySqlBaseDefinitions._TimeText(row[4]),
			Ends = _MySqlBaseDefinitions._TimeText(row[5]),
			IsPreserved = ((MySqlBaseCatalog._String(row[6]) ?? string.Empty).ToUpperInvariant() == "PRESERVE"),
			Status = (MySqlBaseCatalog._String(row[7]) ?? ENABLED).ToUpperInvariant(),
			Comment = MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(row[8])),
			Body = (MySqlBaseCatalog._String(row[9]) ?? string.Empty),
			Definer = MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(row[10]))
		};
	}


	/// <summary>Gets the state of the event scheduler.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns <c>ON</c>, <c>OFF</c> or <c>DISABLED</c>; NULL if the state cannot be read.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no catalog of the MySQL family.</exception>
	public static async Task<string?> GetSchedulerAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		if(catalog is not MySqlBaseCatalog c) { throw new ArgumentException("The catalog is no catalog of the MySQL family.", nameof(catalog)); }

		object?[]? row = (await c._QueryAsync("SELECT @@GLOBAL.event_scheduler", cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		return MySqlBaseCatalog._String(row?[0])?.ToUpperInvariant();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key; the text is looked up with <c>mysqlbase:event.error.</c> and the key.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return ("mysqlbase:event.error." + key).LookUp(text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schedule as it is written after <c>ON SCHEDULE</c>.</summary>
	/// <returns>Returns <c>AT …</c> or <c>EVERY …</c> with STARTS and ENDS.</returns>
	private string _GetSchedule()
	{
		if(!IsRecurring) { return ("AT " + _MySqlBaseDefinitions._Time(ExecuteAt ?? string.Empty)); }

		string value = IntervalValue.Trim();
		string rval = ("EVERY " + (long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) ? value : MySqlBaseCatalog._Literal(value)) + " " +
					   IntervalUnit.Trim().ToUpperInvariant());
		if(!string.IsNullOrWhiteSpace(Starts)) { rval += (" STARTS " + _MySqlBaseDefinitions._Time(Starts)); }
		if(!string.IsNullOrWhiteSpace(Ends)) { rval += (" ENDS " + _MySqlBaseDefinitions._Time(Ends)); }
		return rval;
	}


	/// <summary>Gets the keyword of the status.</summary>
	/// <returns>Returns <c>ENABLE</c>, <c>DISABLE</c> or <c>DISABLE ON SLAVE</c>.</returns>
	private string _GetStatus()
	{
		return Status.Trim().ToUpperInvariant() switch
		{
			DISABLED => "DISABLE",
			SLAVESIDE_DISABLED => "DISABLE ON SLAVE",
			_ => "ENABLE"
		};
	}


	/// <summary>Gets the clause of the completion.</summary>
	/// <returns>Returns <c>ON COMPLETION PRESERVE</c> or <c>ON COMPLETION NOT PRESERVE</c>.</returns>
	private string _GetCompletion()
	{
		return (IsPreserved ? "ON COMPLETION PRESERVE" : "ON COMPLETION NOT PRESERVE");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, unquoted.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets if the event runs again and again; otherwise it runs once.</summary>
	public bool IsRecurring
	{
		get; set;
	} = true;


	/// <summary>Gets or sets when an event that runs once runs; NULL for recurring events.</summary>
	public string? ExecuteAt
	{
		get; set;
	}


	/// <summary>Gets or sets the interval of a recurring event, for example <c>1</c> or <c>1:30</c> for the unit
	///          <c>HOUR_MINUTE</c>.</summary>
	public string IntervalValue
	{
		get; set;
	} = "1";


	/// <summary>Gets or sets the unit of the interval, one of <see cref="UNITS"/>.</summary>
	public string IntervalUnit
	{
		get; set;
	} = "DAY";


	/// <summary>Gets or sets when a recurring event runs first; NULL for the time it is created.</summary>
	public string? Starts
	{
		get; set;
	}


	/// <summary>Gets or sets when a recurring event runs last; NULL for no end.</summary>
	public string? Ends
	{
		get; set;
	}


	/// <summary>Gets or sets if the event is kept after it has run for the last time; otherwise the server drops it.</summary>
	public bool IsPreserved
	{
		get; set;
	}


	/// <summary>Gets or sets the status: <see cref="ENABLED"/>, <see cref="DISABLED"/> or <see cref="SLAVESIDE_DISABLED"/>.</summary>
	public string Status
	{
		get; set;
	} = ENABLED;


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets or sets the statement that the event runs.</summary>
	public string Body
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets the definer as <c>user@host</c>; NULL for the current user.</summary>
	public string? Definer
	{
		get; set;
	}


	/// <summary>Gets the qualified name as it is written in SQL.</summary>
	public string QualifiedName
	{
		get { return _Catalog._Qualify(Database, Name.Trim()); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public MySqlBaseEventDefinition Clone()
	{
		return (MySqlBaseEventDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new event.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(MySqlBaseEventDefinition? original)
	{
		if(string.IsNullOrWhiteSpace(Name)) { return _Error("name", "The event needs a name."); }
		if(IsRecurring)
		{
			if(string.IsNullOrWhiteSpace(IntervalValue)) { return _Error("interval", "Enter how often the event runs."); }
			if(!UNITS.Contains(IntervalUnit.Trim().ToUpperInvariant())) { return _Error("unit", "The unit of the interval is not known."); }
		}
		else if(string.IsNullOrWhiteSpace(ExecuteAt)) { return _Error("at", "Enter when the event runs."); }

		if(Status.Trim().ToUpperInvariant() is not (ENABLED or DISABLED or SLAVESIDE_DISABLED)) { return _Error("status", "The status is ENABLED, DISABLED or SLAVESIDE_DISABLED."); }
		if(string.IsNullOrWhiteSpace(_MySqlBaseDefinitions._TrimStatement(Body))) { return _Error("body", "Enter the statement that the event runs."); }
		return _MySqlBaseDefinitions._GetDefinerError(Definer);
	}


	/// <summary>Gets the statements that create the event or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new event.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(MySqlBaseEventDefinition? original)
	{
		string body = _MySqlBaseDefinitions._TrimStatement(Body);
		if(original is null)
		{
			return ["CREATE " + _MySqlBaseDefinitions._GetDefinerClause(Definer) + "EVENT " + QualifiedName + "\n    ON SCHEDULE " + _GetSchedule() + "\n    " + _GetCompletion() +
					"\n    " + _GetStatus() + ((Comment is null) ? string.Empty : ("\n    COMMENT " + MySqlBaseCatalog._Literal(Comment))) + "\nDO\n" + body];
		}

		List<string> parts = [];
		if(_GetSchedule() != original._GetSchedule()) { parts.Add("ON SCHEDULE " + _GetSchedule()); }
		if(IsPreserved != original.IsPreserved) { parts.Add(_GetCompletion()); }
		if(Name.Trim() != original.Name) { parts.Add("RENAME TO " + QualifiedName); }
		if(_GetStatus() != original._GetStatus()) { parts.Add(_GetStatus()); }
		if(Comment != original.Comment) { parts.Add("COMMENT " + MySqlBaseCatalog._Literal(Comment ?? string.Empty)); }
		if(body != _MySqlBaseDefinitions._TrimStatement(original.Body)) { parts.Add("DO\n" + body); }

		bool definer = (!_MySqlBaseDefinitions._SameDefiner(Definer, original.Definer));
		if((parts.Count == 0) && (!definer)) { return []; }
		if(parts.Count == 0) { parts.Add(_GetStatus()); }

		return ["ALTER " + (definer ? _MySqlBaseDefinitions._GetDefinerClause(Definer) : string.Empty) + "EVENT " + original.QualifiedName + "\n    " + string.Join("\n    ", parts)];
	}
}
