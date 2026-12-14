namespace Robbiblubber.Data.Databases.MySqlBase;

using Robbiblubber.Localization;



/// <summary>This class describes a trigger of a table of a server of the MySQL family, for the trigger editor.</summary>
/// <remarks><para>A definition is read from the database (<see cref="LoadAsync"/>) or created for a new trigger.
///          Triggers cannot be changed: <see cref="GetStatements"/> drops the trigger and creates it again. MariaDB replaces a
///          trigger whose name stays the same with <c>CREATE OR REPLACE TRIGGER</c>.</para>
///          <para>A trigger that is created again runs after the other triggers of the table for the same timing and
///          event.</para></remarks>
public sealed class MySqlBaseTriggerDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>The trigger runs before the row is changed.</summary>
	public const string BEFORE = "BEFORE";

	/// <summary>The trigger runs after the row has been changed.</summary>
	public const string AFTER = "AFTER";

	/// <summary>The trigger runs for inserted rows.</summary>
	public const string INSERT = "INSERT";

	/// <summary>The trigger runs for changed rows.</summary>
	public const string UPDATE = "UPDATE";

	/// <summary>The trigger runs for deleted rows.</summary>
	public const string DELETE = "DELETE";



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
	/// <param name="table">Table, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public MySqlBaseTriggerDefinition(MySqlBaseCatalog catalog, string database, string table, string name)
	{
		ArgumentNullException.ThrowIfNull(catalog);

		_Catalog = catalog;
		Database = database;
		Table = table;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a trigger from the database.</summary>
	/// <param name="catalog">Catalog of a connection of the MySQL family.</param>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if there is no such trigger.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no catalog of the MySQL family.</exception>
	public static async Task<MySqlBaseTriggerDefinition?> LoadAsync(ICatalog catalog, string database, string name, CancellationToken cancellationToken = default)
	{
		if(catalog is not MySqlBaseCatalog c) { throw new ArgumentException("The catalog is no catalog of the MySQL family.", nameof(catalog)); }
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(name);

		object?[]? row = (await c._QueryAsync("SELECT EVENT_OBJECT_TABLE, ACTION_TIMING, EVENT_MANIPULATION, ACTION_STATEMENT, DEFINER FROM information_schema.TRIGGERS " +
											  "WHERE TRIGGER_SCHEMA = @d AND TRIGGER_NAME = @n", cancellationToken, ("d", database), ("n", name)).ConfigureAwait(false)).FirstOrDefault();
		if(row is null) { return null; }

		return new MySqlBaseTriggerDefinition(c, database, (MySqlBaseCatalog._String(row[0]) ?? string.Empty), name)
		{
			Timing = (MySqlBaseCatalog._String(row[1]) ?? BEFORE).ToUpperInvariant(),
			Event = (MySqlBaseCatalog._String(row[2]) ?? INSERT).ToUpperInvariant(),
			Body = (MySqlBaseCatalog._String(row[3]) ?? string.Empty),
			Definer = MySqlBaseDatabaseItem._NullIfEmpty(MySqlBaseCatalog._String(row[4]))
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an error text.</summary>
	/// <param name="key">Key; the text is looked up with <c>mysqlbase:trigger.error.</c> and the key.</param>
	/// <param name="text">Default text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Error(string key, string text)
	{
		return ("mysqlbase:trigger.error." + key).LookUp(text);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement that creates the trigger.</summary>
	/// <param name="replace">Determines if <c>CREATE OR REPLACE</c> is written.</param>
	/// <returns>Returns the statement.</returns>
	private string _GetCreate(bool replace)
	{
		return ("CREATE " + (replace ? "OR REPLACE " : string.Empty) + _MySqlBaseDefinitions._GetDefinerClause(Definer) + "TRIGGER " + QualifiedName + " " +
				Timing.Trim().ToUpperInvariant() + " " + Event.Trim().ToUpperInvariant() + " ON " + QualifiedTable + " FOR EACH ROW\n" + _MySqlBaseDefinitions._TrimStatement(Body));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database, unquoted.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the table, unquoted.</summary>
	public string Table
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets when the trigger runs: <see cref="BEFORE"/> or <see cref="AFTER"/>.</summary>
	public string Timing
	{
		get; set;
	} = BEFORE;


	/// <summary>Gets or sets for which rows the trigger runs: <see cref="INSERT"/>, <see cref="UPDATE"/> or
	///          <see cref="DELETE"/>.</summary>
	public string Event
	{
		get; set;
	} = INSERT;


	/// <summary>Gets or sets the statement that the trigger runs, for example <c>BEGIN … END</c>.</summary>
	/// <remarks><c>NEW</c> is the new row (INSERT, UPDATE), <c>OLD</c> the old row (UPDATE, DELETE).</remarks>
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


	/// <summary>Gets the qualified name of the table as it is written in SQL.</summary>
	public string QualifiedTable
	{
		get { return _Catalog._Qualify(Database, Table); }
	}


	/// <summary>Gets the text that auto completion analyzes before the body, so that <c>NEW</c> and <c>OLD</c> are suggested
	///          and the columns of the table follow them.</summary>
	public string CompletionPrefix
	{
		get { return ("CREATE TRIGGER t " + Timing.Trim().ToUpperInvariant() + " " + Event.Trim().ToUpperInvariant() + " ON " + QualifiedTable + " FOR EACH ROW\n"); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public MySqlBaseTriggerDefinition Clone()
	{
		return (MySqlBaseTriggerDefinition) MemberwiseClone();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new trigger.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(MySqlBaseTriggerDefinition? original)
	{
		if(string.IsNullOrWhiteSpace(Name)) { return _Error("name", "The trigger needs a name."); }
		if(Timing.Trim().ToUpperInvariant() is not (BEFORE or AFTER)) { return _Error("timing", "The timing is BEFORE or AFTER."); }
		if(Event.Trim().ToUpperInvariant() is not (INSERT or UPDATE or DELETE)) { return _Error("event", "The event is INSERT, UPDATE or DELETE."); }
		if(string.IsNullOrWhiteSpace(_MySqlBaseDefinitions._TrimStatement(Body))) { return _Error("body", "Enter the statement that the trigger runs."); }
		return _MySqlBaseDefinitions._GetDefinerError(Definer);
	}


	/// <summary>Gets the statements that create the trigger or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new trigger.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if nothing changes.</returns>
	public IReadOnlyList<string> GetStatements(MySqlBaseTriggerDefinition? original)
	{
		if(original is null) { return [_GetCreate(false)]; }
		if((Name.Trim() == original.Name) && (_GetCreate(false) == original._GetCreate(false))) { return []; }

		if((_Catalog.Features.Flavor == MySqlBaseFlavor.MARIADB) && (Name.Trim() == original.Name)) { return [_GetCreate(true)]; }
		return ["DROP TRIGGER " + original.QualifiedName, _GetCreate(false)];
	}
}
