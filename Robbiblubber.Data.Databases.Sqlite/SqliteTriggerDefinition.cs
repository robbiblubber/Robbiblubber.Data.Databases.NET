namespace Robbiblubber.Data.Databases.Sqlite;

using System.Text;

using Robbiblubber.Localization;



/// <summary>This class describes an SQLite trigger, so it can be created or changed.</summary>
/// <remarks><para>SQLite cannot change a trigger; <see cref="GetStatements"/> drops the original trigger and creates it again.</para>
///          <para>A definition is read from the CREATE TRIGGER statement of a trigger with <see cref="Parse"/>. SQLite only has
///          row triggers, so FOR EACH ROW is always written.</para></remarks>
public sealed class SqliteTriggerDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Indentation of the statements in the body.</summary>
	private const string _INDENT = "    ";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema (database) of the table, NULL or "main" for the main database.</param>
	/// <param name="table">Table or view, unquoted.</param>
	public SqliteTriggerDefinition(string? schema, string table)
	{
		ArgumentNullException.ThrowIfNull(table);

		Schema = schema;
		Table = table;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the prefix of qualified names in a schema.</summary>
	/// <param name="schema">Schema, NULL for the main database.</param>
	/// <returns>Returns the quoted schema with a dot, empty for the main database.</returns>
	private static string _GetPrefix(string? schema)
	{
		if(string.IsNullOrEmpty(schema) || string.Equals(schema, "main", StringComparison.OrdinalIgnoreCase)) { return string.Empty; }
		return (SqliteLanguage.Instance.QuoteIdentifier(schema) + ".");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the prefix of the table in the ON clause of a temporary trigger.</summary>
	/// <returns>Returns the quoted schema with a dot ("main" if no schema is set), empty for tables of the "temp" database.</returns>
	/// <remarks>The name of a temporary trigger must not be qualified; its table is, unless it is a temporary table.</remarks>
	private string _GetTablePrefix()
	{
		if(string.Equals(Schema, "temp", StringComparison.OrdinalIgnoreCase)) { return string.Empty; }
		return (SqliteLanguage.Instance.QuoteIdentifier(string.IsNullOrEmpty(Schema) ? "main" : Schema) + ".");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema (database) of the table, NULL for the main database.</summary>
	public string? Schema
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
	} = string.Empty;


	/// <summary>Gets or sets if the trigger is temporary.</summary>
	/// <remarks>Temporary triggers belong to the "temp" database and are dropped when the connection is closed.</remarks>
	public bool IsTemporary
	{
		get; set;
	}


	/// <summary>Gets or sets when the trigger fires.</summary>
	public SqliteTriggerTiming Timing
	{
		get; set;
	}


	/// <summary>Gets or sets the change that fires the trigger.</summary>
	public SqliteTriggerEvent Event
	{
		get; set;
	}


	/// <summary>Gets the columns of an UPDATE trigger (UPDATE OF), empty for all columns.</summary>
	public List<string> UpdateColumns
	{
		get;
	} = [];


	/// <summary>Gets or sets the condition (without WHEN), NULL or empty if the trigger always fires.</summary>
	public string? When
	{
		get; set;
	}


	/// <summary>Gets or sets the statements between BEGIN and END.</summary>
	public string Body
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets the qualified name.</summary>
	/// <remarks>Temporary triggers are qualified with "temp". CREATE TRIGGER uses the unqualified name for them, DROP TRIGGER the
	///          qualified one.</remarks>
	public string QualifiedName
	{
		get { return ((IsTemporary ? _GetPrefix("temp") : _GetPrefix(Schema)) + SqliteLanguage.Instance.QuoteIdentifier(Name)); }
	}


	/// <summary>Gets the error that keeps the definition from being created, NULL if it is valid.</summary>
	/// <remarks>The texts are localized.</remarks>
	public string? Error
	{
		get
		{
			if(string.IsNullOrWhiteSpace(Name)) { return "sqlite:trigger.error.name".LookUp("Enter a name."); }
			if(string.IsNullOrWhiteSpace(Body)) { return "sqlite:trigger.error.body".LookUp("Enter the statements of the trigger."); }

			return null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a definition from a CREATE TRIGGER statement.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="schema">Schema (database) whose <c>sqlite_master</c> holds the trigger, NULL or "main" for the main database.
	///                      It is the schema of the table unless the ON clause qualifies the table; triggers in "temp" are
	///                      temporary (SQLite stores CREATE TEMP TRIGGER without TEMP).</param>
	/// <returns>Returns the definition.</returns>
	/// <exception cref="FormatException">Thrown when the statement is no CREATE TRIGGER statement.</exception>
	public static SqliteTriggerDefinition Parse(string sql, string? schema = null)
	{
		ArgumentNullException.ThrowIfNull(sql);

		SqlToken[] tokens = _SqliteDdl._Tokens(sql);
		int name = _SqliteDdl._FindName(sql, tokens, "TRIGGER");
		if((name < 0) || (!_SqliteDdl._Is(sql, tokens[0], "CREATE"))) { throw new FormatException("The statement is no CREATE TRIGGER statement."); }

		int i = (name + 1);
		bool Is(string word) { return ((i < tokens.Length) && _SqliteDdl._Is(sql, tokens[i], word)); }

		SqliteTriggerTiming timing = SqliteTriggerTiming.BEFORE;
		if(Is("BEFORE")) { i++; }
		else if(Is("AFTER")) { timing = SqliteTriggerTiming.AFTER; i++; }
		else if(Is("INSTEAD")) { timing = SqliteTriggerTiming.INSTEAD_OF; i += 2; }

		SqliteTriggerEvent ev;
		if(Is("DELETE")) { ev = SqliteTriggerEvent.DELETE; }
		else if(Is("INSERT")) { ev = SqliteTriggerEvent.INSERT; }
		else if(Is("UPDATE")) { ev = SqliteTriggerEvent.UPDATE; }
		else { throw new FormatException("The statement has no event."); }
		i++;

		List<string> columns = [];
		if((ev == SqliteTriggerEvent.UPDATE) && Is("OF"))
		{
			i++;
			while((i < tokens.Length) && (!Is("ON")))
			{
				if(tokens[i].GetText(sql) != ",") { columns.Add(_SqliteDdl._Unquote(tokens[i].GetText(sql))); }
				i++;
			}
		}
		if(!Is("ON")) { throw new FormatException("The statement has no table."); }
		i++;
		if(i >= tokens.Length) { throw new FormatException("The statement has no table."); }

		string table = _SqliteDdl._Unquote(tokens[i].GetText(sql));
		string? tableSchema = schema;
		if(((i + 2) < tokens.Length) && (tokens[i + 1].GetText(sql) == "."))
		{
			tableSchema = table;
			table = _SqliteDdl._Unquote(tokens[i + 2].GetText(sql));
			i += 2;
		}
		i++;

		if(Is("FOR")) { i += 3; }

		string? when = null;
		int begin = Array.FindIndex(tokens, i, m => _SqliteDdl._Is(sql, m, "BEGIN"));
		if(begin < 0) { throw new FormatException("The statement has no body."); }
		if(Is("WHEN")) { when = _SqliteDdl._Text(sql, tokens, i + 1, begin); }

		int end = Array.FindLastIndex(tokens, m => _SqliteDdl._Is(sql, m, "END"));
		if(end <= begin) { throw new FormatException("The body is not closed."); }

		SqliteTriggerDefinition rval = new(tableSchema, table)
		{
			Name = _SqliteDdl._Unquote(tokens[name].GetText(sql)),
			IsTemporary = (string.Equals(schema, "temp", StringComparison.OrdinalIgnoreCase) ||
						   tokens.Take(name).Any(m => _SqliteDdl._Is(sql, m, "TEMP") || _SqliteDdl._Is(sql, m, "TEMPORARY"))),
			Timing = timing,
			Event = ev,
			When = when,
			Body = _SqliteDdl._Dedent(sql[tokens[begin].End..tokens[end].Start])
		};
		rval.UpdateColumns.AddRange(columns);

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the CREATE TRIGGER statement.</summary>
	/// <returns>Returns the statement, without terminating semicolon; it has several lines with LF line breaks.</returns>
	public string GetCreateStatement()
	{
		SqliteLanguage lang = SqliteLanguage.Instance;
		StringBuilder rval = new("CREATE ");

		if(IsTemporary) { rval.Append("TEMP "); }
		rval.Append("TRIGGER ").Append(IsTemporary ? lang.QuoteIdentifier(Name) : QualifiedName).Append('\n');
		rval.Append(Timing switch { SqliteTriggerTiming.AFTER => "AFTER", SqliteTriggerTiming.INSTEAD_OF => "INSTEAD OF", _ => "BEFORE" }).Append(' ');
		rval.Append(Event switch { SqliteTriggerEvent.DELETE => "DELETE", SqliteTriggerEvent.INSERT => "INSERT", _ => "UPDATE" });
		if((Event == SqliteTriggerEvent.UPDATE) && (UpdateColumns.Count > 0)) { rval.Append(" OF ").Append(string.Join(", ", UpdateColumns.Select(lang.QuoteIdentifier))); }

		rval.Append(" ON ").Append(IsTemporary ? _GetTablePrefix() : string.Empty).Append(lang.QuoteIdentifier(Table)).Append('\n');
		rval.Append("FOR EACH ROW\n");
		if(!string.IsNullOrWhiteSpace(When)) { rval.Append("WHEN ").Append(When.Trim()).Append('\n'); }

		string body = _SqliteDdl._Dedent(Body);
		if((body.Length > 0) && (!body.EndsWith(';'))) { body += ";"; }
		rval.Append("BEGIN\n").Append(_SqliteDdl._Indent(body, _INDENT)).Append("\nEND");

		return rval.ToString();
	}


	/// <summary>Gets the statements that create the trigger or change an existing one.</summary>
	/// <param name="original">Definition of the existing trigger, NULL for a new trigger.</param>
	/// <returns>Returns the statements, without terminating semicolons; empty if the trigger does not change. An existing trigger
	///          is dropped and created again.</returns>
	public IReadOnlyList<string> GetStatements(SqliteTriggerDefinition? original = null)
	{
		string create = GetCreateStatement();
		if(original is null) { return [create]; }
		if(create == original.GetCreateStatement()) { return []; }

		return ["DROP TRIGGER " + original.QualifiedName, create];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return GetCreateStatement();
	}
}
