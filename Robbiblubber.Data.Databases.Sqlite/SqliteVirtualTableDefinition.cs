namespace Robbiblubber.Data.Databases.Sqlite;

using System.Text;

using Robbiblubber.Localization;



/// <summary>This class describes a virtual table of SQLite, a full-text search table (FTS5) or an R*Tree index, so it can be
///          created.</summary>
/// <remarks><para>An FTS5 table has text columns, some of them may be stored but not indexed (<see cref="UnindexedColumns"/>). It
///          stores its content itself, takes it from another table (<see cref="Content"/>, external content) or stores none
///          (contentless, <see cref="Content"/> empty). An external content table can be kept up to date with triggers on the
///          content table (<see cref="SyncTriggers"/>); the index is then built from the rows that are there.</para>
///          <para>An R*Tree has an integer id and one to five dimensions, each with a minimum and a maximum column
///          (<see cref="Columns"/>), and optional auxiliary columns.</para></remarks>
public sealed class SqliteVirtualTableDefinition
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Most dimensions of an R*Tree.</summary>
	private const int _MAX_DIMENSIONS = 5;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="schema">Schema (database) of the table, NULL or "main" for the main database.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <param name="module">Module.</param>
	public SqliteVirtualTableDefinition(string? schema, string name, SqliteVirtualTableModule module = SqliteVirtualTableModule.FTS5)
	{
		ArgumentNullException.ThrowIfNull(name);

		Schema = (string.Equals(schema, "main", StringComparison.OrdinalIgnoreCase) ? null : schema);
		Name = name;
		Module = module;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Quotes an identifier.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the quoted name.</returns>
	private static string _Quote(string name)
	{
		return SqliteLanguage.Instance.QuoteIdentifier(name.Trim());
	}


	/// <summary>Quotes a string.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the string literal.</returns>
	private static string _String(string text)
	{
		return ("'" + text.Replace("'", "''") + "'");
	}


	/// <summary>Gets the first name that occurs twice.</summary>
	/// <param name="names">Names.</param>
	/// <returns>Returns the name, NULL if every name occurs once.</returns>
	private static string? _Twice(IEnumerable<string> names)
	{
		return names.GroupBy(m => m.Trim(), StringComparer.OrdinalIgnoreCase).FirstOrDefault(m => m.Count() > 1)?.Key;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the prefix of qualified names in the schema of the table.</summary>
	private string _Prefix
	{
		get { return (string.IsNullOrEmpty(Schema) ? string.Empty : (_Quote(Schema) + ".")); }
	}


	/// <summary>Gets if the table is an FTS5 table.</summary>
	private bool _IsFts
	{
		get { return (Module == SqliteVirtualTableModule.FTS5); }
	}


	/// <summary>Gets if the FTS5 table has an external content table.</summary>
	private bool _HasExternalContent
	{
		get { return (_IsFts && (!string.IsNullOrWhiteSpace(Content))); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the column list of the trigger statements.</summary>
	/// <param name="prefix">Prefix of the values, <c>new.</c> or <c>old.</c>; NULL for the column names.</param>
	/// <returns>Returns the list, starting with the row id.</returns>
	private string _TriggerColumns(string? prefix)
	{
		string rowid = (string.IsNullOrWhiteSpace(ContentRowId) ? "rowid" : _Quote(ContentRowId));
		IEnumerable<string> columns = Columns.Select(_Quote);

		if(prefix is null) { return string.Join(", ", columns.Prepend("rowid")); }
		return string.Join(", ", columns.Prepend(rowid).Select(m => prefix + m));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the schema (database) of the table, NULL for the main database.</summary>
	public string? Schema
	{
		get;
	}


	/// <summary>Gets or sets the name, unquoted.</summary>
	public string Name
	{
		get; set;
	}


	/// <summary>Gets the qualified name.</summary>
	public string QualifiedName
	{
		get { return (_Prefix + _Quote(Name)); }
	}


	/// <summary>Gets or sets the module.</summary>
	public SqliteVirtualTableModule Module
	{
		get; set;
	}


	/// <summary>Gets the columns, unquoted: the text columns of an FTS5 table; the id and the minimum and maximum columns of the
	///          dimensions of an R*Tree, for example <c>id, min_x, max_x, min_y, max_y</c>.</summary>
	public List<string> Columns
	{
		get;
	} = [];


	/// <summary>Gets the columns of an FTS5 table that are stored but not indexed (<c>UNINDEXED</c>); they must be columns of
	///          <see cref="Columns"/>.</summary>
	public List<string> UnindexedColumns
	{
		get;
	} = [];


	/// <summary>Gets the auxiliary columns of an R*Tree, unquoted; they store values but are not indexed.</summary>
	public List<string> AuxiliaryColumns
	{
		get;
	} = [];


	/// <summary>Gets or sets the tokenizer of an FTS5 table, for example <c>porter unicode61</c> or <c>trigram</c>; NULL or empty
	///          for the default (<c>unicode61</c>).</summary>
	public string? Tokenizer
	{
		get; set;
	}


	/// <summary>Gets or sets the prefix lengths of an FTS5 table that get prefix indexes, separated by blanks, for example
	///          <c>2 3</c>; NULL or empty for none.</summary>
	public string? Prefix
	{
		get; set;
	}


	/// <summary>Gets or sets the detail of an FTS5 table: <c>full</c>, <c>column</c> or <c>none</c>; NULL or empty for the
	///          default (<c>full</c>).</summary>
	public string? Detail
	{
		get; set;
	}


	/// <summary>Gets or sets the content of an FTS5 table: NULL if it stores its content, the name of the content table (external
	///          content) or an empty string for a contentless table.</summary>
	public string? Content
	{
		get; set;
	}


	/// <summary>Gets or sets the integer primary key column of the external content table, NULL or empty for <c>rowid</c>.</summary>
	public string? ContentRowId
	{
		get; set;
	}


	/// <summary>Gets or sets if triggers on the external content table keep an FTS5 table up to date.</summary>
	/// <remarks>The triggers are called <c>&lt;name&gt;_ai</c>, <c>&lt;name&gt;_ad</c> and <c>&lt;name&gt;_au</c>; the index is built
	///          from the rows of the content table (<c>'rebuild'</c>).</remarks>
	public bool SyncTriggers
	{
		get; set;
	}


	/// <summary>Gets the error of the definition, NULL if it is valid.</summary>
	public string? Error
	{
		get
		{
			if(string.IsNullOrWhiteSpace(Name)) { return "sqlite:virtual.error.name".LookUp("Enter a name."); }
			if(Columns.Any(string.IsNullOrWhiteSpace) || UnindexedColumns.Any(string.IsNullOrWhiteSpace) || AuxiliaryColumns.Any(string.IsNullOrWhiteSpace))
			{
				return "sqlite:virtual.error.column".LookUp("A column name is empty.");
			}

			if(_Twice(Columns.Concat(_IsFts ? [] : AuxiliaryColumns)) is string twice) { return "sqlite:virtual.error.twice".LookUp("The column $NAME occurs twice.", ("NAME", twice)); }

			if(_IsFts)
			{
				if(Columns.Count == 0) { return "sqlite:virtual.error.nocolumns".LookUp("Enter at least one column."); }
				if(Columns.FirstOrDefault(m => m.Trim().Equals("rank", StringComparison.OrdinalIgnoreCase) || m.Trim().Equals("rowid", StringComparison.OrdinalIgnoreCase)) is string reserved)
				{
					return "sqlite:virtual.error.reserved".LookUp("The column name $NAME is reserved.", ("NAME", reserved.Trim()));
				}
				if(UnindexedColumns.FirstOrDefault(m => !Columns.Any(n => n.Trim().Equals(m.Trim(), StringComparison.OrdinalIgnoreCase))) is string missing)
				{
					return "sqlite:virtual.error.unindexed".LookUp("The unindexed column $NAME is no column of the table.", ("NAME", missing.Trim()));
				}
				if((!string.IsNullOrWhiteSpace(Prefix)) && Prefix.Split(' ', StringSplitOptions.RemoveEmptyEntries).Any(m => !(int.TryParse(m, out int n) && (n >= 1) && (n <= 999))))
				{
					return "sqlite:virtual.error.prefix".LookUp("The prefix lengths are numbers from 1 to 999, separated by blanks.");
				}
				if((!string.IsNullOrWhiteSpace(Detail)) && (Detail.Trim().ToLowerInvariant() is not ("full" or "column" or "none")))
				{
					return "sqlite:virtual.error.detail".LookUp("The detail is full, column or none.");
				}
				if(SyncTriggers && (!_HasExternalContent)) { return "sqlite:virtual.error.sync".LookUp("Triggers need a content table."); }
				return null;
			}

			int coordinates = (Columns.Count - 1);
			if((coordinates < 2) || ((coordinates % 2) != 0) || ((coordinates / 2) > _MAX_DIMENSIONS))
			{
				return "sqlite:virtual.error.rtree".LookUp("An R*Tree has an id column and a minimum and a maximum column for each of 1 to 5 dimensions.");
			}
			return null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the CREATE VIRTUAL TABLE statement.</summary>
	/// <returns>Returns the statement.</returns>
	public string GetCreateStatement()
	{
		StringBuilder rval = new("CREATE VIRTUAL TABLE ");
		rval.Append(QualifiedName).Append(" USING ");

		List<string> args = [];
		if(_IsFts)
		{
			rval.Append("fts5");
			foreach(string i in Columns)
			{
				bool unindexed = UnindexedColumns.Any(m => m.Trim().Equals(i.Trim(), StringComparison.OrdinalIgnoreCase));
				args.Add(_Quote(i) + (unindexed ? " UNINDEXED" : string.Empty));
			}
			if(Content is not null)
			{
				args.Add("content = " + _String(Content.Trim()));
				if(_HasExternalContent && (!string.IsNullOrWhiteSpace(ContentRowId))) { args.Add("content_rowid = " + _String(ContentRowId.Trim())); }
			}
			if(!string.IsNullOrWhiteSpace(Tokenizer)) { args.Add("tokenize = " + _String(Tokenizer.Trim())); }
			if(!string.IsNullOrWhiteSpace(Prefix)) { args.Add("prefix = " + _String(string.Join(' ', Prefix.Split(' ', StringSplitOptions.RemoveEmptyEntries)))); }
			if(!string.IsNullOrWhiteSpace(Detail)) { args.Add("detail = " + Detail.Trim().ToLowerInvariant()); }
		}
		else
		{
			rval.Append((Module == SqliteVirtualTableModule.RTREE_I32) ? "rtree_i32" : "rtree");
			args.AddRange(Columns.Select(_Quote));
			args.AddRange(AuxiliaryColumns.Select(m => "+" + _Quote(m)));
		}

		rval.Append('(').Append(string.Join(", ", args)).Append(')');
		return rval.ToString();
	}


	/// <summary>Gets the statements that create the table.</summary>
	/// <returns>Returns the CREATE VIRTUAL TABLE statement; for an FTS5 table with <see cref="SyncTriggers"/> also the triggers on
	///          the content table and the statement that builds the index.</returns>
	public IReadOnlyList<string> GetStatements()
	{
		List<string> rval = [GetCreateStatement()];
		if(!(SyncTriggers && _HasExternalContent)) { return rval; }

		string name = Name.Trim(), table = _Quote(name), content = _Quote(Content!);
		string names = _TriggerColumns(null), newValues = _TriggerColumns("new."), oldValues = _TriggerColumns("old.");
		string insert = $"INSERT INTO {table}({names}) VALUES ({newValues});";
		string delete = $"INSERT INTO {table}({table}, {names}) VALUES ('delete', {oldValues});";

		rval.Add($"CREATE TRIGGER {_Prefix}{_Quote(name + "_ai")} AFTER INSERT ON {content}\nBEGIN\n    {insert}\nEND");
		rval.Add($"CREATE TRIGGER {_Prefix}{_Quote(name + "_ad")} AFTER DELETE ON {content}\nBEGIN\n    {delete}\nEND");
		rval.Add($"CREATE TRIGGER {_Prefix}{_Quote(name + "_au")} AFTER UPDATE ON {content}\nBEGIN\n    {delete}\n    {insert}\nEND");
		rval.Add($"INSERT INTO {QualifiedName}({table}) VALUES ('rebuild')");
		return rval;
	}
}
