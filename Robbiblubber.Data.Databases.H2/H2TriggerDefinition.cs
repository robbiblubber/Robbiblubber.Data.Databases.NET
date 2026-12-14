namespace Robbiblubber.Data.Databases.H2;

using System.Globalization;
using System.Text;



/// <summary>This class describes an H2 trigger, for the trigger editor.</summary>
/// <remarks><para>An H2 trigger runs Java code: either a class that implements <c>org.h2.api.Trigger</c> and is on the class path of
///          the host (<see cref="JavaClass"/>), or Java source that H2 compiles (<see cref="Source"/>).</para>
///          <para>H2 cannot change a trigger: any change drops it and creates it again.</para>
///          <para>Through the Java host of rqoon, H2 cannot compile Java source of triggers, because the H2 driver is not on the class
///          path of the compiler: a trigger with source that is new or changes is an error (<see cref="GetError"/>). The class
///          of a trigger can be in a jar in the <c>drivers</c> folder of the host.</para></remarks>
public sealed class H2TriggerDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Timing BEFORE.</summary>
	public const string BEFORE = "BEFORE";

	/// <summary>Timing AFTER.</summary>
	public const string AFTER = "AFTER";

	/// <summary>Timing INSTEAD OF, for views.</summary>
	public const string INSTEAD_OF = "INSTEAD OF";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="table">Table or view, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	public H2TriggerDefinition(string schema, string table, string name)
	{
		Schema = schema;
		Table = table;
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema of the trigger and its table, unquoted.</summary>
	public string Schema
	{
		get;
	}


	/// <summary>Gets the table or view, unquoted.</summary>
	public string Table
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets or sets the timing: <see cref="BEFORE"/>, <see cref="AFTER"/> or <see cref="INSTEAD_OF"/>.</summary>
	public string Timing
	{
		get; set;
	} = BEFORE;


	/// <summary>Gets or sets if the trigger fires on INSERT.</summary>
	public bool OnInsert
	{
		get; set;
	}


	/// <summary>Gets or sets if the trigger fires on UPDATE.</summary>
	public bool OnUpdate
	{
		get; set;
	}


	/// <summary>Gets or sets if the trigger fires on DELETE.</summary>
	public bool OnDelete
	{
		get; set;
	}


	/// <summary>Gets or sets if the trigger fires on SELECT (only for statements).</summary>
	public bool OnSelect
	{
		get; set;
	}


	/// <summary>Gets or sets if the trigger also fires on ROLLBACK.</summary>
	public bool OnRollback
	{
		get; set;
	}


	/// <summary>Gets or sets if the trigger fires for each row; otherwise once for each statement.</summary>
	public bool ForEachRow
	{
		get; set;
	} = true;


	/// <summary>Gets or sets the Java class that implements the trigger, NULL if <see cref="Source"/> is used.</summary>
	public string? JavaClass
	{
		get; set;
	}


	/// <summary>Gets or sets the Java source of the trigger, NULL if <see cref="JavaClass"/> is used.</summary>
	public string? Source
	{
		get; set;
	}


	/// <summary>Gets or sets the size of the queue, NULL for the default.</summary>
	public long? QueueSize
	{
		get; set;
	}


	/// <summary>Gets or sets if the trigger does not wait for other connections.</summary>
	public bool NoWait
	{
		get; set;
	}


	/// <summary>Gets or sets the comment, NULL for none.</summary>
	public string? Comment
	{
		get; set;
	}


	/// <summary>Gets the qualified name, quoted where needed.</summary>
	public string QualifiedName
	{
		get { return _H2Sql._Qualify(Schema, Name); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of a trigger.</summary>
	/// <param name="catalog">Catalog of the H2 connection.</param>
	/// <param name="schema">Schema, unquoted.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the trigger does not exist.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is not the catalog of an H2 connection.</exception>
	public static async Task<H2TriggerDefinition?> LoadAsync(ICatalog catalog, string schema, string name, CancellationToken cancellationToken = default)
	{
		H2Catalog c = _H2Sql._Catalog(catalog);
		List<_H2Row> rows = await c._QueryAsync("SELECT EVENT_OBJECT_TABLE, EVENT_MANIPULATION, ACTION_TIMING, ACTION_ORIENTATION, IS_ROLLBACK, JAVA_CLASS, QUEUE_SIZE, " +
												"NO_WAIT, REMARKS FROM INFORMATION_SCHEMA.TRIGGERS WHERE TRIGGER_SCHEMA = " + H2Catalog._Literal(schema) +
												" AND TRIGGER_NAME = " + H2Catalog._Literal(name), cancellationToken).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		_H2Row r = rows[0];
		HashSet<string> events = rows.Select(m => m._Text("EVENT_MANIPULATION")).OfType<string>().ToHashSet();
		H2TriggerDefinition rval = new(schema, (r._Text("EVENT_OBJECT_TABLE") ?? string.Empty), name)
		{
			Timing = (r._Text("ACTION_TIMING") ?? BEFORE),
			OnInsert = events.Contains("INSERT"),
			OnUpdate = events.Contains("UPDATE"),
			OnDelete = events.Contains("DELETE"),
			OnSelect = events.Contains("SELECT"),
			OnRollback = r._Bool("IS_ROLLBACK"),
			ForEachRow = (r._Text("ACTION_ORIENTATION") == "ROW"),
			JavaClass = r._Text("JAVA_CLASS"),
			QueueSize = r._Number("QUEUE_SIZE"),
			NoWait = r._Bool("NO_WAIT"),
			Comment = r._Text("REMARKS")
		};
		if(rval.JavaClass is null) { rval.Source = _GetSource(await c._ObjectSqlAsync("TRIGGER", schema, name, cancellationToken).ConfigureAwait(false)); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the Java source from a <c>CREATE TRIGGER … AS '…'</c> or <c>CREATE ALIAS … AS '…'</c> statement.</summary>
	/// <param name="sql">Statement, NULL for none.</param>
	/// <returns>Returns the source, NULL if the statement has none.</returns>
	internal static string? _GetSource(string? sql)
	{
		if((sql is null) || (!sql.TrimEnd().EndsWith('\''))) { return null; }

		int end = (sql.TrimEnd().Length - 1);
		for(int i = (end - 1); i >= 0; i--)
		{
			if(sql[i] != '\'') { continue; }
			if((i > 0) && (sql[i - 1] == '\'')) { i--; continue; }
			if(sql[..i].TrimEnd().EndsWith(" AS", StringComparison.Ordinal)) { return sql[(i + 1)..end].Replace("''", "'"); }
			return null;
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the definition.</summary>
	/// <returns>Returns the copy.</returns>
	public H2TriggerDefinition Clone()
	{
		return (H2TriggerDefinition) MemberwiseClone();
	}


	/// <summary>Gets the statement that creates the trigger.</summary>
	/// <returns>Returns the statement.</returns>
	public string GetCreateStatement()
	{
		List<string> events = [];
		if(OnInsert) { events.Add("INSERT"); }
		if(OnUpdate) { events.Add("UPDATE"); }
		if(OnDelete) { events.Add("DELETE"); }
		if(OnSelect) { events.Add("SELECT"); }
		if(OnRollback) { events.Add("ROLLBACK"); }

		StringBuilder rval = new("CREATE TRIGGER " + QualifiedName + " " + Timing + " " + string.Join(", ", events) + " ON " + _H2Sql._Qualify(Schema, Table));
		if(ForEachRow) { rval.Append(" FOR EACH ROW"); }
		if(QueueSize is long queue) { rval.Append(" QUEUE " + queue.ToString(CultureInfo.InvariantCulture)); }
		if(NoWait) { rval.Append(" NOWAIT"); }
		rval.Append(string.IsNullOrWhiteSpace(JavaClass) ? (" AS " + H2Catalog._Literal(Source ?? string.Empty)) : (" CALL " + H2Catalog._Literal(JavaClass.Trim())));
		return rval.ToString();
	}


	/// <summary>Gets why the definition cannot be applied.</summary>
	/// <param name="original">Definition in the database, NULL for a new trigger.</param>
	/// <returns>Returns the error text, NULL if the definition is valid.</returns>
	public string? GetError(H2TriggerDefinition? original)
	{
		if(string.IsNullOrWhiteSpace(Name)) { return _H2Sql._Error("trigger", "name", "The trigger needs a name."); }
		if(Timing is not (BEFORE or AFTER or INSTEAD_OF)) { return _H2Sql._Error("trigger", "timing", "The timing must be BEFORE, AFTER or INSTEAD OF."); }
		if(!(OnInsert || OnUpdate || OnDelete || OnSelect)) { return _H2Sql._Error("trigger", "events", "The trigger needs at least one of INSERT, UPDATE, DELETE and SELECT."); }
		if(OnSelect && ForEachRow) { return _H2Sql._Error("trigger", "select", "A SELECT trigger fires once for each statement, not for each row."); }
		if(string.IsNullOrWhiteSpace(JavaClass) && string.IsNullOrWhiteSpace(Source)) { return _H2Sql._Error("trigger", "code", "The trigger needs a Java class or Java source."); }
		if((!string.IsNullOrWhiteSpace(JavaClass)) && (!string.IsNullOrWhiteSpace(Source))) { return _H2Sql._Error("trigger", "both", "Enter either a Java class or Java source, not both."); }
		if(QueueSize is < 1) { return _H2Sql._Error("trigger", "queue", "The queue size must be at least 1."); }
		if((!string.IsNullOrWhiteSpace(Source)) && ((original is null) || (GetCreateStatement() != original.GetCreateStatement())))
		{
			return _H2Sql._Error("trigger", "source", "H2 cannot compile Java source of triggers through the Java host: put the trigger class into a jar in the drivers folder of the host and enter the class.");
		}
		return null;
	}


	/// <summary>Gets the statements that create the trigger or make the changes.</summary>
	/// <param name="original">Definition in the database, NULL for a new trigger.</param>
	/// <returns>Returns the statements; empty if nothing changes.</returns>
	/// <remarks>If anything but the comment changes, the trigger is dropped and created again.</remarks>
	public IReadOnlyList<string> GetStatements(H2TriggerDefinition? original)
	{
		List<string> rval = [];
		bool recreate = ((original is null) || (GetCreateStatement() != original.GetCreateStatement()));
		if(recreate)
		{
			if(original is not null) { rval.Add("DROP TRIGGER " + original.QualifiedName); }
			rval.Add(GetCreateStatement());
		}
		if((recreate && (Comment is not null)) || ((!recreate) && (Comment != original!.Comment)))
		{
			rval.Add("COMMENT ON TRIGGER " + QualifiedName + " IS " + _H2Sql._Literal(Comment));
		}
		return rval;
	}
}
