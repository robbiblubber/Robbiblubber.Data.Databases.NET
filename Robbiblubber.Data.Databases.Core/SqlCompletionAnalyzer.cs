namespace Robbiblubber.Data.Databases;



/// <summary>This class finds out what is expected at a position of an SQL script, for auto completion.</summary>
/// <remarks><para>The analyzer works on the tokens of an <see cref="SqlDocument"/> and needs no database. It determines the
///          clause at the position (for example the select list, the FROM clause or a join condition) and the tables in scope with
///          their aliases, even if the FROM clause follows the position. Common table expressions and subqueries in the FROM
///          clause are tables with the columns of their column or select lists; tables of enclosing queries are in scope of
///          correlated subqueries. In the body of a trigger, <c>NEW</c> and <c>OLD</c> refer to the table of the trigger.</para>
///          <para>Nothing is expected in strings, comments, numbers and parameters. The result names the kinds of items that fit and
///          the keywords that fit; looking up tables, columns and other objects is up to the caller.</para></remarks>
/// <example><code>
/// SqlCompletionContext context = SqlCompletionAnalyzer.Analyze(document, editor.SelectionStart);
/// if(context.Kinds.HasFlag(SqlCompletionKinds.COLUMNS)) { ... }
/// </code></example>
public sealed class SqlCompletionAnalyzer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>No token.</summary>
	private const int _NONE = -1;

	/// <summary>Kinds of items that fit in an expression.</summary>
	private const SqlCompletionKinds _EXPRESSION = (SqlCompletionKinds.COLUMNS | SqlCompletionKinds.FUNCTIONS | SqlCompletionKinds.ALIASES |
													 SqlCompletionKinds.KEYWORDS);

	/// <summary>Kinds of items that fit where a table or view is expected.</summary>
	private const SqlCompletionKinds _OBJECTS = (SqlCompletionKinds.TABLES | SqlCompletionKinds.VIEWS | SqlCompletionKinds.SCHEMAS);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords that cannot be names of tables or aliases.</summary>
	private static readonly HashSet<string> _Reserved = new(
	[
		"ALL", "AND", "AS", "BY", "CASE", "CROSS", "DISTINCT", "ELSE", "END", "EXCEPT", "FROM", "FULL", "GROUP", "HAVING", "IN", "INNER",
		"INTERSECT", "INTO", "IS", "JOIN", "LEFT", "LIMIT", "NATURAL", "NOT", "OFFSET", "ON", "OR", "ORDER", "OUTER", "RETURNING",
		"RIGHT", "SELECT", "SET", "THEN", "UNION", "USING", "VALUES", "WHEN", "WHERE", "WINDOW", "WITH", "INDEXED"
	], StringComparer.OrdinalIgnoreCase);

	/// <summary>Keywords that start a clause; the clause at a position is the last one before it.</summary>
	private static readonly HashSet<string> _Clauses = new(
	[
		"SELECT", "FROM", "JOIN", "ON", "USING", "WHERE", "BY", "HAVING", "LIMIT", "OFFSET", "SET", "INTO", "VALUES", "UPDATE", "DELETE",
		"INSERT", "CREATE", "DROP", "ALTER", "RETURNING", "WITH", "WINDOW", "UNION", "EXCEPT", "INTERSECT", "BEGIN", "PRAGMA",
		"EXPLAIN", "ATTACH", "DETACH", "VACUUM", "ANALYZE", "REINDEX", "COMMIT", "ROLLBACK", "SAVEPOINT", "RELEASE", "END"
	], StringComparer.OrdinalIgnoreCase);

	/// <summary>Keywords that start an expression.</summary>
	private static readonly string[] _ExpressionStart =
	[
		"CASE", "CAST", "NOT", "EXISTS", "NULL", "TRUE", "FALSE", "CURRENT_DATE", "CURRENT_TIME", "CURRENT_TIMESTAMP"
	];

	/// <summary>Keywords that follow an operand.</summary>
	private static readonly string[] _ExpressionFollow =
	[
		"AND", "OR", "IS NULL", "IS NOT NULL", "IS", "IN", "NOT IN", "LIKE", "NOT LIKE", "BETWEEN", "NOT BETWEEN", "GLOB", "COLLATE"
	];

	/// <summary>Keywords that end an unclosed parenthesis that is no subquery, for example the parenthesis of a function call that
	///          is being typed before FROM.</summary>
	private static readonly HashSet<string> _GroupEnd = new(
	[
		"FROM", "WHERE", "GROUP", "HAVING", "ORDER", "LIMIT", "WINDOW", "UNION", "EXCEPT", "INTERSECT", "RETURNING", "VALUES", "SELECT", "SET"
	], StringComparer.Ordinal);

	/// <summary>Functions whose arguments may contain FROM, for example <c>EXTRACT(YEAR FROM d)</c>.</summary>
	private static readonly HashSet<string> _FromFunctions = new(["EXTRACT", "SUBSTRING", "TRIM", "OVERLAY", "POSITION"], StringComparer.Ordinal);

	/// <summary>Modifiers of the kind of an object in DDL statements and the words that follow them, for example
	///          <c>MATERIALIZED VIEW</c>.</summary>
	private static readonly Dictionary<string, string[]> _KindFollowing = new(StringComparer.OrdinalIgnoreCase)
	{
		["PUBLIC"] = ["SYNONYM", "DATABASE LINK"],
		["GLOBAL"] = ["TEMPORARY TABLE"],
		["PRIVATE"] = ["TEMPORARY TABLE"],
		["MATERIALIZED"] = ["VIEW"],
		["BITMAP"] = ["INDEX"],
		["PACKAGE"] = ["BODY"],
		["TYPE"] = ["BODY"],
		["DATABASE"] = ["LINK"],
		["FORCE"] = ["VIEW"],
		["NOFORCE"] = ["VIEW"],
		["EDITIONABLE"] = ["PROCEDURE", "FUNCTION", "PACKAGE", "PACKAGE BODY", "TRIGGER", "TYPE", "TYPE BODY", "VIEW", "SYNONYM"],
		["NONEDITIONABLE"] = ["PROCEDURE", "FUNCTION", "PACKAGE", "PACKAGE BODY", "TRIGGER", "TYPE", "TYPE BODY", "VIEW", "SYNONYM"]
	};

	/// <summary>Kinds of PL/SQL units after <c>CREATE [OR REPLACE]</c> that are procedural blocks.</summary>
	/// <summary>Constraints that may follow the data type of a column in <c>CREATE TABLE</c>.</summary>
	private static readonly string[] _ColumnConstraints =
	[
		"PRIMARY KEY", "NOT NULL", "UNIQUE", "DEFAULT", "CHECK", "REFERENCES", "COLLATE", "AUTOINCREMENT", "GENERATED ALWAYS AS"
	];

	/// <summary>Clauses that may follow the referenced table or columns of a foreign key.</summary>
	private static readonly string[] _ReferencesFollow = ["ON DELETE", "ON UPDATE", "MATCH", "DEFERRABLE", "NOT DEFERRABLE"];

	/// <summary>Actions of <c>ON DELETE</c> and <c>ON UPDATE</c>.</summary>
	private static readonly string[] _ReferentialActions = ["CASCADE", "SET NULL", "SET DEFAULT", "RESTRICT", "NO ACTION"];

	private static readonly string[] _BlockUnits = ["PROCEDURE", "FUNCTION", "PACKAGE", "TRIGGER"];

	/// <summary>Keywords that start a statement in the declaration section of a procedural block.</summary>
	private static readonly string[] _DeclarationStart = ["CURSOR", "TYPE", "SUBTYPE", "PRAGMA", "PROCEDURE", "FUNCTION", "BEGIN", "END"];

	/// <summary>SQL statements in the body of a procedural block.</summary>
	private static readonly string[] _BlockStatements =
	[
		"SELECT", "INSERT INTO", "UPDATE", "DELETE FROM", "MERGE INTO", "WITH", "COMMIT", "ROLLBACK", "SAVEPOINT", "DECLARE", "BEGIN", "END",
		"END IF", "END LOOP", "END CASE"
	];

	/// <summary>Keywords that follow keywords which are always followed by certain keywords.</summary>
	private static readonly Dictionary<string, string[]> _Following = new(StringComparer.OrdinalIgnoreCase)
	{
		["GROUP"] = ["BY"],
		["ORDER"] = ["BY"],
		["PARTITION"] = ["BY"],
		["LEFT"] = ["JOIN", "OUTER JOIN"],
		["RIGHT"] = ["JOIN", "OUTER JOIN"],
		["FULL"] = ["JOIN", "OUTER JOIN"],
		["INNER"] = ["JOIN"],
		["CROSS"] = ["JOIN"],
		["OUTER"] = ["JOIN"],
		["NATURAL"] = ["JOIN", "LEFT JOIN", "INNER JOIN", "CROSS JOIN"],
		["UNION"] = ["ALL", "SELECT"],
		["EXCEPT"] = ["SELECT"],
		["INTERSECT"] = ["SELECT"],
		["IS"] = ["NULL", "NOT NULL", "NOT", "TRUE", "FALSE", "DISTINCT FROM", "NOT DISTINCT FROM"],
		["NULLS"] = ["FIRST", "LAST"],
		["PRIMARY"] = ["KEY"],
		["FOREIGN"] = ["KEY"],
		["DELETE"] = ["FROM"],
		["INSERT"] = ["INTO", "OR REPLACE INTO", "OR IGNORE INTO"],
		["IF"] = ["NOT EXISTS", "EXISTS"],
		["DEFAULT"] = ["VALUES"],
		["EXPLAIN"] = ["QUERY PLAN", "SELECT"]
	};



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Text of the script.</summary>
	private readonly string _Text;

	/// <summary>Language.</summary>
	private readonly ISqlLanguage _Language;

	/// <summary>Dialect of the language.</summary>
	private readonly SqlCompletionDialect _Dialect;

	/// <summary>Significant tokens of the statement (no white space, no comments), without the word at the position.</summary>
	private readonly List<SqlToken> _Tokens = [];

	/// <summary>Upper case text of the tokens.</summary>
	private readonly List<string> _Upper = [];

	/// <summary>Index of the opening parenthesis that encloses each token, <see cref="_NONE"/> at top level.</summary>
	private int[] _Open = [];

	/// <summary>Index of the partner of each parenthesis, the number of tokens for an opening parenthesis without partner.</summary>
	private int[] _Match = [];

	/// <summary>Common table expressions by the index of their WITH keyword.</summary>
	private readonly Dictionary<int, List<SqlTableReference>> _CommonTables = [];

	/// <summary>Tables by the index of the first token of the query part.</summary>
	private readonly Dictionary<int, List<SqlTableReference>> _TableCache = [];

	/// <summary>Context that is filled.</summary>
	private readonly SqlCompletionContext _Context;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="document">Document.</param>
	/// <param name="position">Position.</param>
	private SqlCompletionAnalyzer(SqlDocument document, int position)
	{
		_Text = document.Text;
		_Language = document.Language;
		_Dialect = _Language.CompletionDialect;
		_Context = new(position);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds out what is expected at a position of a script.</summary>
	/// <param name="document">Document with the script.</param>
	/// <param name="position">Position, usually the cursor position.</param>
	/// <returns>Returns the context.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the document is NULL.</exception>
	public static SqlCompletionContext Analyze(SqlDocument document, int position)
	{
		ArgumentNullException.ThrowIfNull(document);

		position = Math.Clamp(position, 0, document.Text.Length);
		SqlCompletionAnalyzer analyzer = new(document, position);
		analyzer._Analyze(document, position);
		analyzer._Context.Database = _GetDatabase(document, position);

		return analyzer._Context;
	}


	/// <summary>Finds out what is expected at a position of a script.</summary>
	/// <param name="language">Language.</param>
	/// <param name="script">Script.</param>
	/// <param name="position">Position, usually the cursor position.</param>
	/// <returns>Returns the context.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the language or the script is NULL.</exception>
	public static SqlCompletionContext Analyze(ISqlLanguage language, string script, int position)
	{
		return Analyze(new SqlDocument(language, script), position);
	}


	/// <summary>Removes the quotes from an identifier.</summary>
	/// <param name="name">Identifier, quoted or unquoted.</param>
	/// <returns>Returns the identifier without quotes; doubled closing quotes become single ones.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the name is NULL.</exception>
	public static string Unquote(string name)
	{
		ArgumentNullException.ThrowIfNull(name);
		if(name.Length == 0) { return name; }

		char open = name[0];
		char close = ((open == '[') ? ']' : open);
		if((open != '"') && (open != '[') && (open != '`')) { return name; }

		string rval = ((name.Length > 1) && (name[^1] == close)) ? name[1..^1] : name[1..];
		return rval.Replace(new string(close, 2), close.ToString());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database that the last <c>USE</c> statement before a position selects.</summary>
	/// <param name="document">Document.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the name of the database, unquoted; NULL if no <c>USE</c> statement precedes the position.</returns>
	/// <remarks>Only statements that end before the position count, so a <c>USE</c> statement that is being typed does not.</remarks>
	private static string? _GetDatabase(SqlDocument document, int position)
	{
		string? rval = null;

		foreach(SqlStatement i in document.Statements)
		{
			if(i.Start >= position) { break; }
			if((i.Start + i.Length >= position) || (!string.Equals(i.Verb, "USE", StringComparison.Ordinal))) { continue; }

			bool verb = false;
			for(int k = Math.Max(0, document.GetTokenIndexAt(i.Start)); k < document.Tokens.Count; k++)
			{
				SqlToken t = document.Tokens[k];
				if(t.Start >= i.Start + i.Length) { break; }
				if((t.Start < i.Start) || (t.Kind == SqlTokenKind.WHITESPACE) || (t.Kind == SqlTokenKind.COMMENT)) { continue; }
				if(!verb) { verb = true; continue; }

				if((t.Kind == SqlTokenKind.IDENTIFIER) || (t.Kind == SqlTokenKind.QUOTED_IDENTIFIER) || (t.Kind == SqlTokenKind.KEYWORD))
				{
					rval = Unquote(t.GetText(document.Text));
				}
				break;
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods: tokens                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if a token is a keyword or an unquoted identifier with a text.</summary>
	/// <param name="i">Token index.</param>
	/// <param name="word">Text in upper case.</param>
	/// <returns>Returns TRUE if the token is the word, otherwise returns FALSE.</returns>
	private bool _Is(int i, string word)
	{
		if((i < 0) || (i >= _Tokens.Count)) { return false; }
		return (((_Tokens[i].Kind == SqlTokenKind.KEYWORD) || (_Tokens[i].Kind == SqlTokenKind.IDENTIFIER)) && (_Upper[i] == word));
	}


	/// <summary>Returns if a token is one of several words.</summary>
	/// <param name="i">Token index.</param>
	/// <param name="words">Texts in upper case.</param>
	/// <returns>Returns TRUE if the token is one of the words, otherwise returns FALSE.</returns>
	private bool _IsAny(int i, params string[] words)
	{
		foreach(string w in words)
		{
			if(_Is(i, w)) { return true; }
		}
		return false;
	}


	/// <summary>Returns if a token is an operator.</summary>
	/// <param name="i">Token index.</param>
	/// <param name="op">Operator.</param>
	/// <returns>Returns TRUE if the token is the operator, otherwise returns FALSE.</returns>
	private bool _IsOp(int i, string op)
	{
		if((i < 0) || (i >= _Tokens.Count)) { return false; }
		return ((_Tokens[i].Kind == SqlTokenKind.OPERATOR) && (_Upper[i] == op));
	}


	/// <summary>Returns if a token combines queries: <c>UNION</c>, <c>EXCEPT</c>, <c>INTERSECT</c> and, if the dialect has it,
	///          <c>MINUS</c>.</summary>
	/// <param name="i">Index of the token.</param>
	/// <returns>Returns TRUE if the token combines queries, otherwise returns FALSE.</returns>
	private bool _IsSetOperator(int i)
	{
		return (_IsAny(i, "UNION", "EXCEPT", "INTERSECT") || (_Is(i, "MINUS") && _Dialect.QueryEnd.Contains("MINUS")));
	}


	/// <summary>Gets the clauses of hierarchical queries if the dialect has them.</summary>
	private IEnumerable<string> _Hierarchy
	{
		get { return (_Dialect.HasHierarchicalQueries ? ["CONNECT BY", "START WITH"] : []); }
	}


	/// <summary>Returns if the dialect limits rows with <c>FETCH FIRST</c>.</summary>
	private bool _HasFetch
	{
		get { return _Dialect.RowLimit.Contains("FETCH FIRST"); }
	}


	/// <summary>Returns if a token can be a name.</summary>
	/// <param name="i">Token index.</param>
	/// <returns>Returns TRUE for identifiers, quoted identifiers and keywords that are not reserved.</returns>
	private bool _IsName(int i)
	{
		if((i < 0) || (i >= _Tokens.Count)) { return false; }

		return _Tokens[i].Kind switch
		{
			SqlTokenKind.IDENTIFIER or SqlTokenKind.QUOTED_IDENTIFIER => true,
			SqlTokenKind.KEYWORD => (!_Reserved.Contains(_Upper[i])),
			_ => false
		};
	}


	/// <summary>Returns if a token can be an alias without AS.</summary>
	/// <param name="i">Token index.</param>
	/// <returns>Returns TRUE for identifiers and quoted identifiers.</returns>
	private bool _IsAlias(int i)
	{
		if((i < 0) || (i >= _Tokens.Count)) { return false; }
		return ((_Tokens[i].Kind == SqlTokenKind.IDENTIFIER) || (_Tokens[i].Kind == SqlTokenKind.QUOTED_IDENTIFIER));
	}


	/// <summary>Gets the name of a token, unquoted.</summary>
	/// <param name="i">Token index.</param>
	/// <returns>Returns the name.</returns>
	private string _Name(int i)
	{
		string rval = _Tokens[i].GetText(_Text);
		return ((_Tokens[i].Kind == SqlTokenKind.QUOTED_IDENTIFIER) ? Unquote(rval) : rval);
	}


	/// <summary>Gets the next token at the same level, skipping parenthesized groups.</summary>
	/// <param name="i">Token index.</param>
	/// <returns>Returns the index of the next token.</returns>
	private int _Next(int i)
	{
		if(!_IsOp(i, "(")) { return (i + 1); }
		if(_Match[i] >= _Tokens.Count) { return _Tokens.Count; }

		return (_IsOp(_Match[i], ")") ? (_Match[i] + 1) : _Match[i]);
	}


	/// <summary>Gets the previous token at the same level, skipping parenthesized groups.</summary>
	/// <param name="i">Token index.</param>
	/// <param name="group">Index of the opening parenthesis of the level, <see cref="_NONE"/> for the top level.</param>
	/// <returns>Returns the index of the previous token, <see cref="_NONE"/> at the start of the level. A group is returned as
	///          the index of its opening parenthesis.</returns>
	private int _Previous(int i, int group)
	{
		int rval = (i - 1);

		if(rval <= group) { return _NONE; }
		if(_IsOp(rval, ")") && (_Match[rval] < rval) && (_Match[rval] > group)) { rval = _Match[rval]; }
		while((_Open[rval] > group) && (_Match[_Open[rval]] == i)) { rval = _Open[rval]; }

		return rval;
	}


	/// <summary>Returns if a token is the opening parenthesis of a complete group, as returned by <see cref="_Previous"/>.</summary>
	/// <param name="i">Token index.</param>
	/// <returns>Returns TRUE if the token is an opening parenthesis with a partner, otherwise returns FALSE.</returns>
	private bool _IsGroup(int i)
	{
		return (_IsOp(i, "(") && (_Match[i] < _Tokens.Count));
	}


	/// <summary>Returns if a parenthesized group contains a query.</summary>
	/// <param name="group">Index of the opening parenthesis, <see cref="_NONE"/> for the top level.</param>
	/// <returns>Returns TRUE if the group starts with SELECT, WITH or VALUES, or is the top level.</returns>
	private bool _IsQuery(int group)
	{
		return ((group == _NONE) || _IsAny(group + 1, "SELECT", "WITH", "VALUES"));
	}


	/// <summary>Gets the end of a level.</summary>
	/// <param name="group">Index of the opening parenthesis, <see cref="_NONE"/> for the top level.</param>
	/// <returns>Returns the index of the closing parenthesis, or the number of tokens.</returns>
	private int _End(int group)
	{
		return ((group == _NONE) ? _Tokens.Count : Math.Min(_Match[group], _Tokens.Count));
	}


	/// <summary>Gets the part of a level that contains a token: compound queries and trigger bodies consist of several
	///          parts.</summary>
	/// <param name="group">Index of the opening parenthesis, <see cref="_NONE"/> for the top level.</param>
	/// <param name="index">Token index.</param>
	/// <returns>Returns the start and end of the part.</returns>
	private (int Start, int End) _GetPart(int group, int index)
	{
		int start = (group + 1), end = _End(group);

		for(int i = start; i < end; i = _Next(i))
		{
			if(!(_IsSetOperator(i) || _Is(i, "BEGIN") || (_Tokens[i].Kind == SqlTokenKind.DELIMITER))) { continue; }

			if(i < index) { start = (i + 1); }
			else
			{
				end = i;
				break;
			}
		}
		return (start, end);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods: tables                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a name that can be qualified.</summary>
	/// <param name="i">Index of the first token.</param>
	/// <param name="parts">Receives the parts.</param>
	/// <returns>Returns the index after the name, the same index if there is no name.</returns>
	private int _ReadName(int i, out List<string> parts)
	{
		parts = [];

		while(_IsName(i))
		{
			parts.Add(_Name(i));
			if(!_IsOp(i + 1, ".") || (!_IsName(i + 2))) { return (i + 1); }
			i += 2;
		}
		return i;
	}


	/// <summary>Reads an alias.</summary>
	/// <param name="i">Index of the token after the table.</param>
	/// <param name="alias">Receives the alias, NULL if there is none.</param>
	/// <returns>Returns the index after the alias.</returns>
	private int _ReadAlias(int i, out string? alias)
	{
		alias = null;

		if(_Is(i, "AS") && _IsName(i + 1) && (_Dialect.HasTableAliasAs || (!_Is(i + 1, "OF"))))
		{
			alias = _Name(i + 1);
			return (i + 2);
		}
		if(_IsAlias(i))
		{
			alias = _Name(i);
			return (i + 1);
		}
		return i;
	}


	/// <summary>Gets the common table expressions that are visible in a level.</summary>
	/// <param name="group">Index of the opening parenthesis of the level, <see cref="_NONE"/> for the top level.</param>
	/// <returns>Returns the common table expressions, inner ones first.</returns>
	private List<SqlTableReference> _GetCommonTables(int group)
	{
		List<SqlTableReference> rval = [];

		for(int g = group; ; g = _Open[g])
		{
			if(_Is(g + 1, "WITH")) { rval.AddRange(_ReadCommonTables(g + 1)); }
			if(g == _NONE) { break; }
		}
		return rval;
	}


	/// <summary>Reads the common table expressions of a WITH clause.</summary>
	/// <param name="with">Index of the WITH keyword.</param>
	/// <returns>Returns the common table expressions.</returns>
	private List<SqlTableReference> _ReadCommonTables(int with)
	{
		if(_CommonTables.TryGetValue(with, out List<SqlTableReference>? rval)) { return rval; }

		rval = [];
		_CommonTables.Add(with, rval);

		int i = (with + 1);
		if(_Is(i, "RECURSIVE")) { i++; }

		while(_IsName(i))
		{
			int name = i++;
			List<string>? columns = null;

			if(_IsOp(i, "("))
			{
				columns = [];
				for(int j = i + 1; j < _End(i); j = _Next(j))
				{
					if(_IsName(j)) { columns.Add(_Name(j)); }
				}
				i = _Next(i);
			}

			if(!_Is(i, "AS")) { break; }
			i++;
			if(_Is(i, "NOT")) { i++; }
			if(_Is(i, "MATERIALIZED")) { i++; }
			if(!_IsOp(i, "(")) { break; }

			List<SqlTableReference> stars = [];
			columns ??= _GetSelectColumns(i, stars);
			rval.Add(new([_Name(name)], null, SqlTableSource.CTE, _Tokens[name].Start, columns, stars));

			i = _Next(i);
			if(!_IsOp(i, ",")) { break; }
			i++;
		}
		return rval;
	}


	/// <summary>Gets the columns of the select list of a query in parentheses.</summary>
	/// <param name="group">Index of the opening parenthesis.</param>
	/// <param name="stars">Receives the tables whose columns are all selected.</param>
	/// <returns>Returns the names of the columns that can be determined.</returns>
	private List<string> _GetSelectColumns(int group, List<SqlTableReference> stars)
	{
		List<string> rval = [];
		int end = _End(group);
		int select = _NONE;

		for(int i = group + 1; i < end; i = _Next(i))
		{
			if(_IsSetOperator(i)) { break; }
			if(_Is(i, "SELECT"))
			{
				select = i;
				break;
			}
		}
		if(select == _NONE) { return rval; }

		(int partStart, int partEnd) = _GetPart(group, select);
		int start = (select + 1);
		if(_IsAny(start, "DISTINCT", "ALL")) { start++; }

		for(int i = start; i <= end; )
		{
			int stop = i;
			while((stop < partEnd) && (!_IsOp(stop, ",")) && (!_Is(stop, "FROM"))) { stop = _Next(stop); }

			_AddSelectColumn(i, stop, group, partStart, partEnd, rval, stars);
			if((stop >= partEnd) || _Is(stop, "FROM")) { break; }
			i = (stop + 1);
		}
		return rval;
	}


	/// <summary>Adds the column of an item of a select list.</summary>
	/// <param name="start">Index of the first token of the item.</param>
	/// <param name="end">Index after the item.</param>
	/// <param name="group">Index of the opening parenthesis of the query.</param>
	/// <param name="partStart">Start of the query part.</param>
	/// <param name="partEnd">End of the query part.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="stars">Tables whose columns are all selected.</param>
	private void _AddSelectColumn(int start, int end, int group, int partStart, int partEnd, List<string> columns, List<SqlTableReference> stars)
	{
		if(end <= start) { return; }

		int last = (end - 1);
		if(_IsOp(last, "*"))
		{
			List<SqlTableReference> tables = _GetTables(group, partStart, partEnd);

			if(last == start) { stars.AddRange(tables); }
			else if(_IsOp(last - 1, ".") && _IsName(last - 2))
			{
				string qualifier = _Name(last - 2);
				stars.AddRange(tables.Where(m => m.IsReferencedBy(qualifier)));
			}
			return;
		}

		if(!_IsName(last)) { return; }
		if((last == start) || _IsOp(last - 1, ".") || _Is(last - 1, "AS") || (_Tokens[last - 1].Kind != SqlTokenKind.OPERATOR) ||
		   _IsOp(last - 1, ")"))
		{
			columns.Add(_Name(last));
		}
	}


	/// <summary>Gets the tables of a query part.</summary>
	/// <param name="group">Index of the opening parenthesis of the level, <see cref="_NONE"/> for the top level.</param>
	/// <param name="start">Start of the part.</param>
	/// <param name="end">End of the part.</param>
	/// <returns>Returns the tables.</returns>
	private List<SqlTableReference> _GetTables(int group, int start, int end)
	{
		if(_TableCache.TryGetValue(start, out List<SqlTableReference>? rval)) { return rval; }

		rval = [];
		_TableCache.Add(start, rval);

		bool from = false;
		bool create = _Is(start, "CREATE") || ((group == _NONE) && _Is(0, "CREATE"));
		int header = (((group == _NONE) && _InTrigger(0)) ? _GetTriggerHeaderEnd() : 0);

		for(int i = start; i < end; )
		{
			if(i < header)
			{
				i = _Next(i);
				continue;
			}
			if(_IsAny(i, "FROM", "JOIN") || (from && _IsOp(i, ",")))
			{
				from = true;
				i = _ReadTables(i + 1, end, rval, true);
				continue;
			}
			if(_Is(i, "USING") && _Is(0, "MERGE") && (group == _NONE))
			{
				i = _ReadTables(i + 1, end, rval, true);
				continue;
			}
			if(_IsVariableInto(i))
			{
				i++;
				continue;
			}
			if(_IsAny(i, "UPDATE", "INTO") || (_Is(i, "TABLE") && _Is(i - 1, "ALTER")))
			{
				int j = (i + 1);
				if(_Is(i, "UPDATE") && _Is(j, "OR")) { j += 2; }
				i = _ReadTables(j, end, rval, false);
				continue;
			}
			if(create && _Is(i, "ON"))
			{
				i = _ReadTables(i + 1, end, rval, false);
				continue;
			}
			if(_IsAny(i, "WHERE", "GROUP", "HAVING", "ORDER", "LIMIT", "WINDOW", "RETURNING", "SET", "VALUES", "SELECT") ||
			   (_Dialect.HasHierarchicalQueries && _IsAny(i, "CONNECT", "START")) || (_HasFetch && _IsAny(i, "FETCH", "OFFSET")))
			{
				from = false;
			}

			i = _Next(i);
		}
		return rval;
	}


	/// <summary>Reads a table reference and adds it.</summary>
	/// <param name="i">Index of the first token.</param>
	/// <param name="end">End of the query part.</param>
	/// <param name="tables">Tables.</param>
	/// <param name="from">Determines if the table is in a FROM clause, where parenthesized joins and subqueries are
	///                    allowed.</param>
	/// <returns>Returns the index after the reference.</returns>
	private int _ReadTables(int i, int end, List<SqlTableReference> tables, bool from)
	{
		if(i >= end) { return end; }

		if(from && _IsOp(i, "("))
		{
			int close = _End(i);
			string? alias;

			if(_IsQuery(i))
			{
				List<SqlTableReference> stars = [];
				List<string> columns = _GetSelectColumns(i, stars);
				int next = _ReadAlias(close + 1, out alias);

				tables.Add(new([alias ?? string.Empty], alias, SqlTableSource.SUBQUERY, _Tokens[i].Start, columns, stars));
				return next;
			}

			tables.AddRange(_GetTables(i, i + 1, close));
			return Math.Min(close + 1, end);
		}

		int after = _ReadName(i, out List<string> parts);
		if(parts.Count == 0) { return (i + 1); }

		SqlTableSource source = SqlTableSource.TABLE;
		IReadOnlyList<string>? cols = null;
		IReadOnlyList<SqlTableReference>? starTables = null;

		if(from && _IsOp(after, "("))
		{
			source = SqlTableSource.FUNCTION;
			after = _Next(after);
		}
		else if(parts.Count == 1)
		{
			SqlTableReference? cte = _GetCommonTables(_Open[i]).FirstOrDefault(m => string.Equals(m.Name, parts[0], StringComparison.OrdinalIgnoreCase));
			if(cte is not null)
			{
				source = SqlTableSource.CTE;
				cols = cte.Columns;
				starTables = cte.StarTables;
			}
		}

		after = _ReadAlias(after, out string? a);
		tables.Add(new(parts, a, source, _Tokens[i].Start, cols, starTables));

		return after;
	}


	/// <summary>Gets the tables of a trigger: its table with the aliases NEW and OLD.</summary>
	/// <returns>Returns the tables, empty if the statement does not create a trigger.</returns>
	private List<SqlTableReference> _GetTriggerTables()
	{
		List<SqlTableReference> rval = [];
		if(!_Is(0, "CREATE")) { return rval; }

		int i = 1;
		while(_IsAny(i, "TEMP", "TEMPORARY") || (_Dialect.HasBlocks && _IsAny(i, "OR", "REPLACE", "EDITIONABLE", "NONEDITIONABLE"))) { i++; }
		if(!_Is(i, "TRIGGER")) { return rval; }

		HashSet<string> events = [];
		for(; i < _Tokens.Count; i = _Next(i))
		{
			if(_IsAny(i, "BEGIN", "WHEN") || (_Dialect.HasBlocks && _Is(i, "DECLARE"))) { break; }
			if(_IsAny(i, "INSERT", "UPDATE", "DELETE")) { events.Add(_Upper[i]); }
			if(!_Is(i, "ON")) { continue; }

			_ReadName(i + 1, out List<string> parts);
			if(parts.Count == 0) { break; }

			int pos = _Tokens[i + 1].Start;
			if(!events.SetEquals(["DELETE"])) { rval.Add(new(parts, "NEW", SqlTableSource.TABLE, pos)); }
			if(!events.SetEquals(["INSERT"])) { rval.Add(new(parts, "OLD", SqlTableSource.TABLE, pos)); }
			break;
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods: analysis                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if a token starts a statement.</summary>
	/// <param name="i">Token index.</param>
	/// <returns>Returns TRUE if the token is the first of the statement, follows a delimiter or BEGIN in a trigger body,
	///          follows EXPLAIN or the common table expressions of a WITH clause.</returns>
	private bool _IsStatementStart(int i)
	{
		if(i == 0) { return true; }
		if((_Open[i] != _NONE) && (i == _Open[i] + 1)) { return true; }
		if((_Tokens[i - 1].Kind == SqlTokenKind.DELIMITER) || _IsAny(i - 1, "BEGIN", "EXPLAIN", "PLAN")) { return true; }
		if((_Language.CompoundStatementKeywords.Count > 0) && (_IsAny(i - 1, "THEN", "ELSE", "DO", "LOOP", "REPEAT") || (_Is(i - 1, "ROW") && _Is(i - 2, "EACH"))))
		{
			return true;
		}

		return (_IsOp(i - 1, ")") && (_Open[i - 1] == _Open[i]) && (_Match[i - 1] < i) && _Is(_Match[i - 1] - 1, "AS"));
	}


	/// <summary>Adds the pseudo table <c>excluded</c> of an upsert (<c>INSERT … ON CONFLICT … DO UPDATE</c>).</summary>
	/// <param name="tables">Tables in scope.</param>
	private void _AddExcluded(List<SqlTableReference> tables)
	{
		if(!_IsAny(0, "INSERT", "REPLACE", "WITH")) { return; }

		for(int i = 0; i < _Tokens.Count; i++)
		{
			if(!(_Is(i, "CONFLICT") && _Is(i - 1, "ON"))) { continue; }

			SqlTableReference? target = tables.FirstOrDefault(m => (m.Source == SqlTableSource.TABLE) && (!m.IsOuter));
			if(target is not null) { tables.Add(new(target.Parts, "excluded", SqlTableSource.TABLE, target.Position)); }
			return;
		}
	}


	/// <summary>Gets the opening parenthesis of the group that contains a position in the token list.</summary>
	/// <param name="index">Index where a token would be inserted.</param>
	/// <returns>Returns the index of the opening parenthesis, <see cref="_NONE"/> at top level.</returns>
	private int _GetGroupAt(int index)
	{
		int rval = ((index > 0) ? _Open[index - 1] : _NONE);

		if((index > 0) && _IsOp(index - 1, "(")) { return (index - 1); }
		if((index > 0) && _IsOp(index - 1, ")") && (_Match[index - 1] < index - 1)) { return _Open[_Match[index - 1]]; }

		return rval;
	}


	/// <summary>Sets the keywords of the context.</summary>
	/// <param name="keywords">Keywords; entries whose words are not keywords of the language are left out.</param>
	private void _AddKeywords(params IEnumerable<string>[] keywords)
	{
		List<string> rval = [.. _Context.Keywords];

		foreach(IEnumerable<string> i in keywords)
		{
			foreach(string j in i)
			{
				if(rval.Contains(j)) { continue; }
				if(j.Split(' ').All(m => _Language.Keywords.Contains(m) || _Language.DataTypes.Contains(m) || _Dialect.Words.Contains(m))) { rval.Add(j); }
			}
		}
		_Context.Keywords = rval;
		if(rval.Count > 0) { _Context.Kinds |= SqlCompletionKinds.KEYWORDS; }
	}


	/// <summary>Determines the word at the position.</summary>
	/// <param name="document">Document.</param>
	/// <param name="position">Position.</param>
	/// <param name="wordToken">Receives the index of the token of the word in the document, <see cref="_NONE"/> if
	///                         none.</param>
	/// <returns>Returns FALSE if nothing fits at the position, otherwise returns TRUE.</returns>
	private bool _ReadWord(SqlDocument document, int position, out int wordToken)
	{
		wordToken = _NONE;
		if(position == 0) { return true; }

		int index = document.GetTokenIndexAt(position - 1);
		if(index < 0) { return true; }

		SqlToken t = document.Tokens[index];
		if((t.Start >= position) || (t.End < position)) { return true; }

		string text = t.GetText(_Text);
		switch(t.Kind)
		{
			case SqlTokenKind.COMMENT:
				if((position < t.End) || text.StartsWith("--", StringComparison.Ordinal) || (!text.EndsWith("*/", StringComparison.Ordinal)) ||
				   (text.Length < 4))
				{
					return false;
				}
				return true;
			case SqlTokenKind.STRING:
			case SqlTokenKind.BLOB:
				return (position == t.End);
			case SqlTokenKind.NUMBER:
			case SqlTokenKind.PARAMETER:
				return false;
			case SqlTokenKind.UNKNOWN:
				if((text[0] != '"') && (text[0] != '[') && (text[0] != '`')) { return false; }
				_SetQuotedWord(t, position, position);
				wordToken = index;
				return true;
			case SqlTokenKind.QUOTED_IDENTIFIER:
				if(position == t.End) { return true; }
				_SetQuotedWord(t, position, t.End);
				wordToken = index;
				return true;
			case SqlTokenKind.KEYWORD:
			case SqlTokenKind.IDENTIFIER:
				_Context.ReplaceStart = t.Start;
				_Context.ReplaceLength = (position - t.Start);
				_Context.Prefix = _Text[t.Start..position];
				wordToken = index;
				return true;
		}
		return true;
	}


	/// <summary>Sets a quoted word.</summary>
	/// <param name="t">Token.</param>
	/// <param name="position">Position.</param>
	/// <param name="end">End of the text that is replaced.</param>
	private void _SetQuotedWord(SqlToken t, int position, int end)
	{
		_Context.ReplaceStart = t.Start;
		_Context.ReplaceLength = (end - t.Start);
		_Context.Prefix = Unquote(_Text[t.Start..position]);
		_Context.IsQuoted = true;
	}


	/// <summary>Analyzes the position.</summary>
	/// <param name="document">Document.</param>
	/// <param name="position">Position.</param>
	private void _Analyze(SqlDocument document, int position)
	{
		SqlStatement? statement = document.GetStatementAt(position);

		if((statement is not null) && (position > statement.Start + statement.Length))
		{
			int from = document.GetTokenIndexAt(statement.Start + statement.Length);
			for(int i = Math.Max(0, from); i < document.Tokens.Count; i++)
			{
				SqlToken t = document.Tokens[i];
				if(t.Start >= position) { break; }
				if((t.Kind == SqlTokenKind.DELIMITER) && (t.Start >= statement.Start + statement.Length))
				{
					statement = null;
					break;
				}
			}
		}
		_Context.Statement = statement;

		int start = (statement?.Start ?? position);
		bool expression = false;
		if(statement?.Kind == SqlStatementKind.CLIENT_COMMAND)
		{
			if((statement.SqlOffset < 0) || (position < statement.Start + statement.SqlOffset))
			{
				_AnalyzeClientCommand(statement, position);
				return;
			}
			start = (statement.Start + statement.SqlOffset);
			expression = true;
		}

		if(!_ReadWord(document, position, out int wordToken)) { return; }

		int end = Math.Max(position, (statement is null) ? 0 : (statement.Start + statement.Length));
		int k = 0;

		for(int i = Math.Max(0, document.GetTokenIndexAt(start)); (i >= 0) && (i < document.Tokens.Count); i++)
		{
			SqlToken t = document.Tokens[i];
			if(t.Start >= end) { break; }
			if((t.End <= start) || (i == wordToken) || (t.Kind == SqlTokenKind.WHITESPACE) || (t.Kind == SqlTokenKind.COMMENT)) { continue; }

			_Tokens.Add(t);
			_Upper.Add(((t.Kind == SqlTokenKind.KEYWORD) || (t.Kind == SqlTokenKind.IDENTIFIER) || (t.Kind == SqlTokenKind.OPERATOR)) ?
					   t.GetText(_Text).ToUpperInvariant() : string.Empty);
			if(t.End <= _Context.ReplaceStart) { k = _Tokens.Count; }
		}
		if(_Context.ReplaceStart == position) { _Context.ReplaceLength = 0; }

		bool empty = (k == 0);
		if(expression && ((_Tokens.Count == 0) || (!_IsAny(0, "SELECT", "WITH", "VALUES"))))
		{
			_Tokens.Insert(0, new SqlToken(SqlTokenKind.KEYWORD, start, 0));
			_Upper.Insert(0, "SELECT");
			k++;
		}

		_MatchGroups(false);
		_MatchGroups(true);

		_AnalyzeAt(k);
		if(expression && empty) { _AddKeywords(["SELECT", "WITH", "VALUES"]); }
	}


	/// <summary>Matches the parentheses.</summary>
	/// <param name="close">Determines if unclosed parentheses which are no subqueries end before clause keywords.</param>
	/// <remarks>While a function call or a list is typed before FROM, WHERE and so on, its parenthesis is not closed yet; the
	///          clause belongs to the statement, not to the parenthesis. Such a group covers the tokens up to the keyword, as
	///          if it was closed there, and its partner is the keyword.</remarks>
	private void _MatchGroups(bool close)
	{
		int[] match = _Match;
		_Open = new int[_Tokens.Count];
		_Match = new int[_Tokens.Count];
		Stack<int> stack = new();

		for(int i = 0; i < _Tokens.Count; i++)
		{
			if(close && (_Tokens[i].Kind == SqlTokenKind.KEYWORD) && _GroupEnd.Contains(_Upper[i]) && (!_IsReferentialSet(i)))
			{
				while((stack.Count > 0) && (match[stack.Peek()] >= _Tokens.Count) && (!_IsQuery(stack.Peek())) &&
					  (!((_Upper[i] == "FROM") && (stack.Peek() > 0) && _FromFunctions.Contains(_Upper[stack.Peek() - 1]))))
				{
					_Match[stack.Pop()] = i;
				}
			}

			_Open[i] = ((stack.Count > 0) ? stack.Peek() : _NONE);
			_Match[i] = _Tokens.Count;

			if(_IsOp(i, "(")) { stack.Push(i); }
			else if(_IsOp(i, ")") && (stack.Count > 0))
			{
				int open = stack.Pop();
				_Match[open] = i;
				_Match[i] = open;
				_Open[i] = ((stack.Count > 0) ? stack.Peek() : _NONE);
			}
		}
	}


	/// <summary>Analyzes a position in a client command.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="position">Position.</param>
	private void _AnalyzeClientCommand(SqlStatement statement, int position)
	{
		int nameStart = (statement.Start + _Language.ClientCommandPrefix.Length);
		int nameEnd = nameStart;

		while((nameEnd < _Text.Length) && (char.IsLetterOrDigit(_Text[nameEnd]) || (_Text[nameEnd] == '_'))) { nameEnd++; }
		if((position < nameStart) || (position > nameEnd)) { return; }

		_Context.ReplaceStart = nameStart;
		_Context.ReplaceLength = (position - nameStart);
		_Context.Prefix = _Text[nameStart..position];
		_Context.Kinds = SqlCompletionKinds.CLIENT_COMMANDS;
	}


	/// <summary>Analyzes the position at a token index.</summary>
	/// <param name="k">Index where the word is (or would be) in the token list.</param>
	private void _AnalyzeAt(int k)
	{
		// qualifier

		int q = k;
		List<string> qualifier = [];

		while(_IsOp(q - 1, ".") && _IsName(q - 2) && (_Tokens[q - 1].Start == _Tokens[q - 2].End))
		{
			qualifier.Insert(0, _Name(q - 2));
			q -= 2;
		}
		if(_Dialect.HasBlocks && (qualifier.Count == 0) && _IsOp(q - 1, ".") && (q >= 2) && (_Tokens[q - 2].Kind == SqlTokenKind.PARAMETER) &&
		   (_Tokens[q - 1].Start == _Tokens[q - 2].End) && _Tokens[q - 2].GetText(_Text).StartsWith(':'))
		{
			qualifier.Add(_Tokens[q - 2].GetText(_Text)[1..]);
			q -= 2;
		}
		_Context.Qualifier = qualifier;

		// scope

		int group = _GetGroupAt(q);
		int query = group;
		while(!_IsQuery(query)) { query = _Open[query]; }

		List<SqlTableReference> tables = [];
		int anchor = q;
		int wordStart = ((q < _Tokens.Count) ? _Tokens[q].Start : int.MaxValue);

		for(int g = query; ; g = _Open[g])
		{
			if(_IsQuery(g))
			{
				(int s, int e) = _GetPart(g, anchor);
				foreach(SqlTableReference i in _GetTables(g, s, e))
				{
					if((qualifier.Count > 0) && (i.Position == wordStart)) { continue; }
					tables.Add((g == query) ? i : i._AsOuter());
				}
				anchor = g;
			}
			if(g == _NONE) { break; }
		}
		foreach(SqlTableReference i in _GetTriggerTables()) { tables.Add((query == _NONE) ? i : i._AsOuter()); }
		foreach(SqlTableReference i in _GetBlockTables()) { tables.Add(i._AsOuter()); }
		_AddExcluded(tables);

		_Context.Tables = tables;
		_Context.CommonTables = _GetCommonTables(group);

		if(qualifier.Count == 1)
		{
			_Context.QualifierTable = tables.FirstOrDefault(m => (!m.IsOuter) && m.IsReferencedBy(qualifier[0])) ??
									  tables.FirstOrDefault(m => m.IsReferencedBy(qualifier[0]));
		}

		// clause

		_AnalyzeClause(q, group);

		if(qualifier.Count > 0)
		{
			if(_Context.QualifierTable is not null)
			{
				_Context.Kinds = (((_Context.Kinds & _EXPRESSION) != 0) ? SqlCompletionKinds.COLUMNS : (_Context.Kinds & (_OBJECTS | SqlCompletionKinds.COLUMNS)));
				_Context.Kinds &= ~SqlCompletionKinds.SCHEMAS;
			}
			else if((_Context.Kinds & SqlCompletionKinds.COLUMNS) != 0)
			{
				_Context.Kinds = (_Context.Kinds & (SqlCompletionKinds.COLUMNS | SqlCompletionKinds.FUNCTIONS | SqlCompletionKinds.PROCEDURES)) |
								 SqlCompletionKinds.TABLES | SqlCompletionKinds.VIEWS;
			}
			else
			{
				_Context.Kinds &= (SqlCompletionKinds.TABLES | SqlCompletionKinds.VIEWS | SqlCompletionKinds.FUNCTIONS | SqlCompletionKinds.PROCEDURES);
			}
			_Context.Keywords = [];
		}
	}


	/// <summary>Determines what is expected in a statement of the compound statement of a trigger body, if the language has
	///          compound statements (<see cref="ISqlLanguage.CompoundStatementKeywords"/>).</summary>
	/// <param name="k">Index where the word (or its qualifier) is in the token list.</param>
	/// <param name="group">Index of the opening parenthesis of the level, <see cref="_NONE"/> for the top level.</param>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="p2">Index of the token before.</param>
	/// <returns>Returns TRUE if the position has been analyzed, FALSE if the statement is analyzed like any other, for example
	///          an <c>UPDATE</c> statement or a subquery.</returns>
	private bool _AnalyzeCompound(int k, int group, int p1, int p2)
	{
		IReadOnlyList<string> keywords = _Language.CompoundStatementKeywords;
		if((keywords.Count == 0) || (p1 == _NONE) || (!_InTrigger(0))) { return false; }

		int s = _GetBodyStatementStart(k);
		if(s == _NONE) { return false; }

		if(s >= k)
		{
			if(group != _NONE) { return false; }

			_AddKeywords(["SELECT", "INSERT INTO", "UPDATE", "DELETE FROM", "REPLACE INTO", "WITH"], keywords);
			return true;
		}

		int c = _FindClause(k, group, out int _);
		if((c != _NONE) && (c > s)) { return false; }

		bool operand = ((p1 != s) && _IsOperandEnd(p1, p2));
		switch(_Upper[s])
		{
			case "SET":
				int assign = _NONE;
				for(int i = s + 1; i < k; i = _Next(i))
				{
					if(_IsOp(i, ",")) { assign = _NONE; }
					else if((assign == _NONE) && (_IsOp(i, "=") || _IsOp(i, ":="))) { assign = i; }
				}
				if(assign != _NONE) { _AnalyzeBodyExpression(operand, group); }
				else if((group == _NONE) && (!operand)) { _Context.Kinds = SqlCompletionKinds.ALIASES; }
				return true;
			case "IF":
			case "ELSEIF":
			case "WHEN":
				_AnalyzeBodyExpression(operand, group, ["THEN"]);
				return true;
			case "WHILE":
				_AnalyzeBodyExpression(operand, group, ["DO"]);
				return true;
			case "UNTIL":
				_AnalyzeBodyExpression(operand, group, ["END REPEAT"]);
				return true;
			case "CASE":
			case "RETURN":
				_AnalyzeBodyExpression(operand, group, (_Upper[s] == "CASE") ? ["WHEN"] : []);
				return true;
			case "DECLARE":
				if(_Is(p1, "DEFAULT") || ((p1 > s) && _InDefault(s, k))) { _AnalyzeBodyExpression(operand, group); }
				else if((group == _NONE) && _IsName(p1) && (p2 == s)) { _Context.Kinds = SqlCompletionKinds.DATA_TYPES; }
				return true;
			case "ELSE":
			case "END":
			case "LEAVE":
			case "ITERATE":
			case "SIGNAL":
			case "RESIGNAL":
				return true;
		}
		return false;
	}


	/// <summary>Determines what is expected in an expression of a statement of a trigger body.</summary>
	/// <param name="operand">Determines if the previous token ends an operand.</param>
	/// <param name="group">Index of the opening parenthesis of the level.</param>
	/// <param name="follow">Keywords that follow the expression.</param>
	/// <remarks>The only tables in scope are <c>NEW</c> and <c>OLD</c>, whose columns are offered after <c>NEW.</c> and
	///          <c>OLD.</c>; a column without them is no valid reference.</remarks>
	private void _AnalyzeBodyExpression(bool operand, int group, params IEnumerable<string>[] follow)
	{
		_AnalyzeExpression(operand, group, follow);
		_Context.Kinds &= ~SqlCompletionKinds.COLUMNS;
	}


	/// <summary>Returns if a position in a <c>DECLARE</c> statement follows <c>DEFAULT</c>.</summary>
	/// <param name="s">Index of <c>DECLARE</c>.</param>
	/// <param name="k">Index where the word is in the token list.</param>
	/// <returns>Returns TRUE if <c>DEFAULT</c> is between the indexes at top level, otherwise returns FALSE.</returns>
	private bool _InDefault(int s, int k)
	{
		for(int i = s + 1; i < k; i = _Next(i))
		{
			if(_Is(i, "DEFAULT")) { return true; }
		}
		return false;
	}


	/// <summary>Gets the first token of the statement of a trigger body that contains a position.</summary>
	/// <param name="k">Index where the word is in the token list.</param>
	/// <returns>Returns the index of the first token, <paramref name="k"/> if the word starts the statement, <see cref="_NONE"/> if
	///          the position is not in the body.</returns>
	/// <remarks>A statement of the body follows <c>FOR EACH ROW</c>, <c>BEGIN</c>, a delimiter, the <c>THEN</c> of
	///          <c>IF</c>, <c>ELSEIF</c> and <c>WHEN</c>, the <c>DO</c> of <c>WHILE</c> and a statement that starts with
	///          <c>ELSE</c>, <c>LOOP</c> or <c>REPEAT</c>.</remarks>
	private int _GetBodyStatementStart(int k)
	{
		int rval = _NONE;

		for(int i = 0; i < k; i = _Next(i))
		{
			bool next;
			if(rval == _NONE) { next = (_Is(i, "ROW") && _Is(i - 1, "EACH")) || (_Is(i, "BEGIN") && (i > 0)); }
			else if(_Tokens[i].Kind == SqlTokenKind.DELIMITER) { next = true; }
			else if(_Is(rval, "END")) { next = false; }
			else if(_Is(i, "THEN")) { next = _IsAny(rval, "IF", "ELSEIF", "WHEN", "CASE"); }
			else if(_Is(i, "DO")) { next = _Is(rval, "WHILE"); }
			else { next = ((i == rval) && _IsAny(i, "BEGIN", "ELSE", "LOOP", "REPEAT")); }

			if(next) { rval = (i + 1); }
		}
		return rval;
	}


	/// <summary>Determines what is expected in the clause at a position.</summary>
	/// <param name="k">Index where the word (or its qualifier) is in the token list.</param>
	/// <param name="group">Index of the opening parenthesis of the level, <see cref="_NONE"/> for the top level.</param>
	private void _AnalyzeClause(int k, int group)
	{
		int p1 = _Previous(k, group);
		int p2 = ((p1 == _NONE) ? _NONE : _Previous(p1, group));

		// start of a statement or a group

		if((group != _NONE) && _HandleColumnList(group, k)) { return; }
		if((group != _NONE) && _AnalyzeExtract(k, group, p1, p2)) { return; }
		if(_AnalyzeBlock(k, group, p1, p2)) { return; }
		if((!_Dialect.HasBlocks) && _AnalyzeCompound(k, group, p1, p2)) { return; }
		if(p1 == _NONE)
		{
			if(group == _NONE)
			{
				_AddKeywords(_Language.StatementKeywords);
				return;
			}
			if(_AnalyzeGroupStart(k, group)) { return; }
		}
		else if((group == _NONE) && ((_Tokens[p1].Kind == SqlTokenKind.DELIMITER) || _Is(p1, "BEGIN")) && _InTrigger(p1) && (!_Dialect.HasBlocks))
		{
			_AddKeywords(["SELECT", "INSERT INTO", "UPDATE", "DELETE FROM", "REPLACE INTO", "WITH", "END"]);
			return;
		}

		// procedure calls, privileges and comments

		if((group == _NONE) && (p1 == 0) && _Dialect.CallVerbs.Any(m => _Is(0, m)))
		{
			_Context.Kinds = (SqlCompletionKinds.PROCEDURES | SqlCompletionKinds.SCHEMAS | ((_Context.Qualifier.Count > 0) ? SqlCompletionKinds.FUNCTIONS : SqlCompletionKinds.NONE));
			return;
		}
		if((group == _NONE) && (p1 != _NONE) && _IsAny(0, "GRANT", "REVOKE") && (_Dialect.Privileges.Count > 0))
		{
			_AnalyzeGrant(p1, p2);
			return;
		}
		if((group == _NONE) && (p1 != _NONE) && _Is(0, "COMMENT") && _Is(1, "ON") && (_Dialect.CommentKinds.Count > 0))
		{
			_AnalyzeComment(p1, p2);
			return;
		}
		if(_Is(p1, "NOT") && _Is(p2, "WHEN") && _Is(0, "MERGE"))
		{
			_AddKeywords(["MATCHED THEN"]);
			return;
		}

		// client command prefix

		if((group == _NONE) && (p1 == 0) && (_Upper[0] == _Language.ClientCommandPrefix) && (_Language.ClientCommandPrefix.Length > 0) &&
		   (_Tokens[0].End == _Context.ReplaceStart))
		{
			_Context.Kinds = SqlCompletionKinds.CLIENT_COMMANDS;
			return;
		}

		// keywords that are followed by certain keywords

		if((p1 != _NONE) && (_Dialect.Following.TryGetValue(_Upper[p1], out string[]? next) || _Following.TryGetValue(_Upper[p1], out next)) &&
		   ((_Tokens[p1].Kind == SqlTokenKind.KEYWORD) || _Dialect.Following.ContainsKey(_Upper[p1])))
		{
			bool skip = (_IsAny(p1, "INSERT", "DELETE") && (!_IsStatementStart(p1))) ||
						(_Is(p1, "DEFAULT") && (!_IsAny(0, "INSERT", "REPLACE")));
			if(!skip)
			{
				_AddKeywords(next);
				return;
			}
		}
		if(_Is(p1, "NOT"))
		{
			if(_Is(p2, "IF"))
			{
				_AddKeywords(["EXISTS"]);
				return;
			}
			_SetExpression();
			_AddKeywords(["NULL", "IN", "LIKE", "BETWEEN", "EXISTS", "GLOB"]);
			return;
		}

		// special groups

		if((group != _NONE) && _Is(group - 1, "CAST") && _Is(p1, "AS"))
		{
			_Context.Kinds = SqlCompletionKinds.DATA_TYPES;
			return;
		}
		if((p1 != _NONE) && _IsCreateTableGroup(group))
		{
			if(_IsOp(p1, ",")) { _AddKeywords(["CONSTRAINT", "PRIMARY KEY", "FOREIGN KEY", "UNIQUE", "CHECK"]); }
			else if(_IsName(p1) && ((p2 == _NONE) || _IsOp(p2, ","))) { _Context.Kinds = SqlCompletionKinds.DATA_TYPES; }
			else if(_AnalyzeReferences(k, group, p1, p2)) {}
			else if(!_IsAny(p1, "CONSTRAINT", "DEFAULT", "COLLATE")) { _AddKeywords(_ColumnConstraints); }
			return;
		}

		// object references in statements of other databases (PostgreSQL)

		if((group == _NONE) && _AnalyzeObjectReference(p1, p2)) { return; }

		// clause

		int c = _FindClause(k, group, out int level);
		string clause = ((c == _NONE) ? string.Empty : _Upper[c]);
		bool after = ((p1 == c) && (level == group));
		bool operand = _IsOperandEnd(p1, p2);

		switch(clause)
		{
			case "SELECT":
			case "RETURNING":
				if(after || (_IsAny(p1, "DISTINCT", "ALL") && (p2 == c))) { _SetExpression(clause == "SELECT"); }
				else if(_Is(p1, "AS")) {}
				else if(_IsName(p1) && _Is(p2, "AS")) { _AddKeywords(["FROM"], _Dialect.QueryEnd); }
				else if(operand && _IsInCase(group)) { _AddKeywords(["WHEN", "THEN", "ELSE", "END"], _ExpressionFollow); }
				else if(operand && _IsOp(p1, "*")) { _AddKeywords(["FROM"], _Dialect.QueryEnd); }
				else if(operand) { _AddKeywords(["AS", "FROM"], _ExpressionFollow, _Dialect.QueryEnd); }
				else { _SetExpression(); }
				break;
			case "FROM":
			case "JOIN":
				_AnalyzeFrom(k, c, p1, p2, clause == "JOIN");
				break;
			case "ON":
				if(_Is(0, "MERGE") && (level == _NONE))
				{
					if(_Is(p1, "WHEN")) { _AddKeywords(["MATCHED THEN", "NOT MATCHED THEN"]); }
					else if(_Is(p1, "MATCHED")) { _AddKeywords(["THEN"]); }
					else if(_Is(p1, "THEN")) { _AddKeywords(["UPDATE SET", "INSERT", "DELETE"]); }
					else if(operand && (group == _NONE)) { _AddKeywords(["WHEN MATCHED THEN", "WHEN NOT MATCHED THEN"]); }
					else { _AnalyzeExpression(operand, group); }
					break;
				}
				if(_InCreate(c))
				{
					if(after) { _Context.Kinds = _OBJECTS; }
					else if(_IsName(p1) && _InTrigger(c)) { _AddKeywords(["FOR EACH ROW", "WHEN", "BEGIN"]); }
					break;
				}

				SqlTableReference? join = _GetJoinTable(c);
				if((join is null) && _IsAny(0, "INSERT", "REPLACE", "WITH"))
				{
					if(after) { _AddKeywords(["CONFLICT"]); }
					break;
				}
				if(after && (join is not null))
				{
					_Context.JoinTable = join;
					_Context.Kinds |= SqlCompletionKinds.JOINS;
				}
				_AnalyzeExpression(operand, group, _Dialect.FromFollow, ["GROUP BY", "ORDER BY"], _Dialect.RowLimit, _Dialect.QueryEnd);
				break;
			case "WHERE":
			case "HAVING":
				_AnalyzeExpression(operand, group, _Is(c, "WHERE") ? _Hierarchy : [], ["GROUP BY", "ORDER BY"], _Dialect.RowLimit, ["RETURNING"], _Dialect.QueryEnd);
				break;
			case "BY":
				if(_Is(c - 1, "CONNECT") || (_Is(c - 1, "NOCYCLE") && _Is(c - 2, "CONNECT")))
				{
					if(operand) { _AnalyzeExpression(true, group, ["START WITH", "GROUP BY", "ORDER BY", "ORDER SIBLINGS BY"], _Dialect.RowLimit, _Dialect.QueryEnd); }
					else
					{
						_SetExpression();
						_AddKeywords(after ? ["PRIOR", "NOCYCLE"] : ["PRIOR"]);
					}
				}
				else if(after || _IsOp(p1, ",")) { _SetExpression(); }
				else if(operand)
				{
					if(_IsAny(c - 1, "ORDER", "SIBLINGS")) { _AddKeywords(["ASC", "DESC", "NULLS FIRST", "NULLS LAST", "COLLATE"], _Dialect.RowLimit, _Dialect.QueryEnd); }
					else if(_Is(c - 1, "GROUP")) { _AddKeywords(["HAVING", "ORDER BY"], _Dialect.RowLimit, ["COLLATE"], _Dialect.QueryEnd); }
					else { _AddKeywords(["ORDER BY", "ASC", "DESC", "ROWS", "RANGE", "GROUPS"]); }
				}
				else { _SetExpression(); }
				break;
			case "SET":
				if(_Is(0, "ALTER") && _IsAny(1, "SESSION", "SYSTEM"))
				{
					if(after) { _AddKeywords(["CURRENT_SCHEMA", "NLS_DATE_FORMAT", "NLS_TIMESTAMP_FORMAT", "NLS_LANGUAGE", "NLS_TERRITORY", "TIME_ZONE", "EDITION"]); }
					break;
				}
				if(after || _IsOp(p1, ","))
				{
					_Context.Kinds = SqlCompletionKinds.COLUMNS;
					SqlTableReference? target = _Context.Tables.FirstOrDefault(m => !m.IsOuter);
					_Context.Tables = ((target is null) ? [] : [target]);
				}
				else { _AnalyzeExpression(operand, group, ["WHERE", "FROM", "RETURNING"]); }
				break;
			case "INTO":
				if(_IsVariableInto(c))
				{
					if(after || _IsOp(p1, ",")) { _Context.Kinds = SqlCompletionKinds.ALIASES; }
					else if(operand && _IsInto(c, "SELECT")) { _AddKeywords(["FROM"]); }
					break;
				}
				if(_Is(0, "MERGE"))
				{
					if(after) { _Context.Kinds = _OBJECTS; }
					else if(_IsName(p1)) { _AddKeywords(["USING"]); }
					break;
				}
				if(after) { _Context.Kinds = _OBJECTS; }
				else if(_IsName(p1)) { _AddKeywords(["VALUES", "SELECT", "DEFAULT VALUES", "AS"]); }
				else if(_IsOp(p1, "(") && (p1 > c) && (_Match[p1] < k) && _IsName(p2)) { _AddKeywords(["VALUES", "SELECT"]); }
				break;
			case "UPDATE":
				if(after) { _Context.Kinds = _OBJECTS; _AddKeywords(["OR REPLACE", "OR IGNORE"]); }
				else if(_Is(p1, "OR")) { _AddKeywords(["ABORT", "FAIL", "IGNORE", "REPLACE", "ROLLBACK"]); }
				else if(_IsAny(p1, "ABORT", "FAIL", "IGNORE", "REPLACE", "ROLLBACK") && _Is(p2, "OR")) { _Context.Kinds = _OBJECTS; }
				else if(_IsName(p1)) { _AddKeywords(["SET", "AS"]); }
				break;
			case "DELETE":
				if(after) { _AddKeywords(["FROM"]); }
				break;
			case "INSERT":
				if(after) { _AddKeywords(["INTO", "OR REPLACE INTO", "OR IGNORE INTO"]); }
				break;
			case "REPLACE":
				if(after) { _AddKeywords(["INTO"]); }
				break;
			case "VALUES":
				if(level != group)
				{
					_AnalyzeExpression(operand, group);
					if(!_Is(0, "MERGE")) { _Context.Kinds &= ~(_InTrigger(c) ? SqlCompletionKinds.COLUMNS : (SqlCompletionKinds.COLUMNS | SqlCompletionKinds.ALIASES)); }
				}
				else if(operand) { _AddKeywords(["ON CONFLICT", "RETURNING"]); }
				break;
			case "LIMIT":
				if(operand) { _AddKeywords(["OFFSET"]); }
				break;
			case "FETCH":
				if(_HasFetch) { _AnalyzeFetch(c, p1, p2); }
				break;
			case "CREATE":
				_AnalyzeCreate(c, p1, p2);
				break;
			case "DROP":
				_AnalyzeDrop(c, p1, p2);
				break;
			case "ALTER":
				_AnalyzeAlter(c, p1, p2, k);
				break;
			case "WITH":
				if(_Is(c - 1, "START") && _Dialect.HasHierarchicalQueries)
				{
					_AnalyzeExpression(operand, group, ["CONNECT BY", "GROUP BY", "ORDER BY"], _Dialect.RowLimit, _Dialect.QueryEnd);
					if(!operand) { _AddKeywords(["PRIOR"]); }
				}
				else if(after) { _AddKeywords(["RECURSIVE"]); }
				else if(_IsName(p1) && (_Is(p2, "WITH") || _IsOp(p2, ",") || _Is(p2, "RECURSIVE"))) { _AddKeywords(["AS"]); }
				else if(_IsOp(p1, "(") && (p1 > c)) { _AddKeywords(["SELECT", "INSERT INTO", "UPDATE", "DELETE FROM", "REPLACE INTO", "VALUES"]); }
				break;
			case "UNION":
			case "EXCEPT":
			case "INTERSECT":
				if(after) { _AddKeywords(_Is(c, "UNION") ? ["ALL", "SELECT"] : ["SELECT"]); }
				break;
			case "OFFSET":
				if(operand && _HasFetch) { _AddKeywords(_Is(p1, "ROWS") || _Is(p1, "ROW") ? ["FETCH NEXT", "FETCH FIRST"] : ["ROWS"], _Dialect.QueryEnd); }
				break;
			case "WINDOW":
				if(operand && !_Is(p1, "AS")) { _AddKeywords(["AS"]); }
				break;
			case "USING":
				if(_Is(0, "MERGE") && (level == _NONE))
				{
					if(after) { _Context.Kinds = _OBJECTS; }
					else if(_IsName(p1) || _IsGroup(p1)) { _AddKeywords(["ON"]); }
					break;
				}
				_Context.Kinds = SqlCompletionKinds.COLUMNS;
				break;
			case "BEGIN":
				if(after && (!_InTrigger(c))) { _AddKeywords(_Dialect.BeginKeywords); }
				break;
			case "COMMIT":
			case "END":
				if(after) { _AddKeywords(["TRANSACTION"]); }
				break;
			case "ROLLBACK":
				if(after) { _AddKeywords(["TRANSACTION", "TO SAVEPOINT", "TO"]); }
				else if(_Is(p1, "TRANSACTION") && (p2 == c)) { _AddKeywords(["TO SAVEPOINT", "TO"]); }
				else if(_Is(p1, "TO")) { _AddKeywords(["SAVEPOINT"]); }
				break;
			case "RELEASE":
				if(after) { _AddKeywords(["SAVEPOINT"]); }
				break;
			case "":
				if(group != _NONE) { _AnalyzeExpression(operand, group); }
				break;
		}

		if((p1 == _NONE) && (group != _NONE) && (!_IsName(group - 1)) && ((_Context.Kinds & SqlCompletionKinds.FUNCTIONS) != 0))
		{
			_AddKeywords(["SELECT"]);
		}
	}


	/// <summary>Determines what is expected at the start of a parenthesized group.</summary>
	/// <param name="k">Index where the word is in the token list.</param>
	/// <param name="group">Index of the opening parenthesis.</param>
	/// <returns>Returns TRUE if the group has been handled, FALSE if the clause before it applies.</returns>
	private bool _AnalyzeGroupStart(int k, int group)
	{
		if(_IsCreateTableGroup(group))
		{
			_AddKeywords(["CONSTRAINT", "PRIMARY KEY", "FOREIGN KEY", "UNIQUE", "CHECK"]);
			return true;
		}
		if(_Is(group - 1, "OVER"))
		{
			_AddKeywords(["PARTITION BY", "ORDER BY"]);
			return true;
		}
		if(_Is(group - 1, "GROUP") && _Is(group - 2, "WITHIN"))
		{
			_AddKeywords(["ORDER BY"]);
			return true;
		}
		if(_Is(group - 1, "TABLE") && _InFromClause(group - 1))
		{
			_SetExpression();
			return true;
		}
		if(_IsAny(group - 1, "FROM", "JOIN") || (_IsOp(group - 1, ",") && _InFromClause(group - 1)))
		{
			_AddKeywords(["SELECT", "WITH", "VALUES"]);
			return true;
		}
		if(_IsAny(group - 1, "AS", "MATERIALIZED", "EXISTS", "IN"))
		{
			_AddKeywords(["SELECT", "WITH", "VALUES"]);
			if(_IsAny(group - 1, "IN")) { _SetExpression(); }
			return true;
		}
		return false;
	}


	/// <summary>Handles a column list: INSERT INTO t (…), CREATE INDEX … ON t (…) and REFERENCES t (…).</summary>
	/// <param name="group">Index of the opening parenthesis.</param>
	/// <param name="k">Index where the word is in the token list.</param>
	/// <returns>Returns TRUE if the group is a column list, otherwise returns FALSE.</returns>
	private bool _HandleColumnList(int group, int k)
	{
		int i = (group - 1);
		int nameStart = i;

		while(_IsName(nameStart) && _IsOp(nameStart - 1, ".") && _IsName(nameStart - 2)) { nameStart -= 2; }
		if(!_IsName(i)) { return false; }

		bool insert = _Is(nameStart - 1, "INTO");
		bool index = (_Is(nameStart - 1, "ON") && _InCreate(nameStart - 1) && (!_InTrigger(nameStart - 1)));
		bool references = _Is(nameStart - 1, "REFERENCES");
		SqlTableReference? merge = ((_Is(i, "INSERT") && _Is(0, "MERGE")) ? _Context.Tables.FirstOrDefault(m => !m.IsOuter) : null);

		if(!(insert || index || references || (merge is not null))) { return false; }

		_ReadName(nameStart, out List<string> parts);
		SqlTableReference target = merge ?? new(parts, null, SqlTableSource.TABLE, _Tokens[nameStart].Start);

		if((parts.Count == 1) && (merge is null))
		{
			SqlTableReference? cte = _Context.CommonTables.FirstOrDefault(m => string.Equals(m.Name, parts[0], StringComparison.OrdinalIgnoreCase));
			if(cte is not null) { target = cte; }
		}

		int p1 = _Previous(k, group);
		if((p1 != _NONE) && (!_IsOp(p1, ",")))
		{
			if(index && _IsOperandEnd(p1, _Previous(p1, group))) { _AddKeywords(["ASC", "DESC", "COLLATE"]); }
			return true;
		}

		HashSet<string> excluded = new(StringComparer.OrdinalIgnoreCase);
		for(int j = group + 1; j < _End(group); j = _Next(j))
		{
			if(_IsName(j)) { excluded.Add(_Name(j)); }
		}

		_Context.Tables = [target];
		_Context.ExcludedColumns = excluded;
		_Context.Kinds = SqlCompletionKinds.COLUMNS;
		return true;
	}


	/// <summary>Determines what is expected in the arguments of <c>EXTRACT</c>: a date and time field, <c>FROM</c> and then an
	///          expression.</summary>
	/// <param name="k">Index of the token at the cursor.</param>
	/// <param name="group">Index of the opening parenthesis of <c>EXTRACT</c>.</param>
	/// <param name="p1">Index of the previous token, <see cref="_NONE"/> if none.</param>
	/// <param name="p2">Index of the token before the previous one, <see cref="_NONE"/> if none.</param>
	/// <returns>Returns TRUE if the position has been analyzed, FALSE if the group is not the argument list of <c>EXTRACT</c> or does
	///          not have its form (for example the XML variant of Oracle).</returns>
	private bool _AnalyzeExtract(int k, int group, int p1, int p2)
	{
		IReadOnlyList<string> fields = _Dialect.DateTimeFields;
		if((fields.Count == 0) || (!_Is(group - 1, "EXTRACT"))) { return false; }

		if(p1 == _NONE)
		{
			_Context.Keywords = [.. fields];
			_Context.Kinds = SqlCompletionKinds.KEYWORDS;
			return true;
		}
		if((p2 == _NONE) && fields.Contains(_Upper[p1], StringComparer.OrdinalIgnoreCase))
		{
			_AddKeywords(["FROM"]);
			return true;
		}

		for(int i = group + 1; i < k; i = _Next(i))
		{
			if(!_Is(i, "FROM")) { continue; }

			if(p1 == i) { _SetExpression(); }
			else { _AnalyzeExpression(_IsOperandEnd(p1, p2), group); }
			return true;
		}
		return false;
	}


	/// <summary>Determines what is expected in the <c>REFERENCES</c> clause of a foreign key in <c>CREATE TABLE</c>.</summary>
	/// <param name="k">Index of the token at the cursor.</param>
	/// <param name="group">Index of the opening parenthesis of the column definitions.</param>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="p2">Index of the token before the previous one, <see cref="_NONE"/> if none.</param>
	/// <returns>Returns TRUE if the position is part of a <c>REFERENCES</c> clause and has been analyzed, otherwise returns
	///          FALSE.</returns>
	/// <remarks>The referenced columns (<c>REFERENCES t (|</c>) are handled by <see cref="_HandleColumnList"/>.</remarks>
	private bool _AnalyzeReferences(int k, int group, int p1, int p2)
	{
		int start = (group + 1), references = _NONE;

		for(int i = start; i < k; i = _Next(i))
		{
			if(_IsOp(i, ",")) { start = (i + 1); references = _NONE; }
			else if(_Is(i, "REFERENCES")) { references = i; }
			else if((references != _NONE) && _IsConstraintStart(i)) { references = _NONE; }
		}
		if(references == _NONE) { return false; }

		if(p1 == references)
		{
			_Context.Kinds = (SqlCompletionKinds.TABLES | SqlCompletionKinds.SCHEMAS);
			return true;
		}

		bool column = !_IsAny(start, "CONSTRAINT", "FOREIGN", "PRIMARY", "UNIQUE", "CHECK");
		if(_Is(p1, "ON")) { _AddKeywords(["DELETE", "UPDATE"]); }
		else if(_IsAny(p1, "DELETE", "UPDATE") && _Is(p2, "ON")) { _AddKeywords(_ReferentialActions); }
		else if(_Is(p1, "SET") && _IsAny(p2, "DELETE", "UPDATE")) { _AddKeywords(["NULL", "DEFAULT"]); }
		else if(_Is(p1, "NO")) { _AddKeywords(["ACTION"]); }
		else if(_Is(p1, "MATCH")) { _AddKeywords(["SIMPLE", "FULL", "PARTIAL"]); }
		else if(_Is(p1, "DEFERRABLE")) { _AddKeywords(["INITIALLY DEFERRED", "INITIALLY IMMEDIATE"], column ? _ColumnConstraints : []); }
		else if(_Is(p1, "INITIALLY")) { _AddKeywords(["DEFERRED", "IMMEDIATE"]); }
		else if(_IsOperandEnd(p1, p2) || _IsAny(p1, "CASCADE", "RESTRICT", "ACTION", "NULL", "DEFAULT", "DEFERRED", "IMMEDIATE"))
		{
			_AddKeywords(_ReferencesFollow, column ? _ColumnConstraints : []);
		}
		return true;
	}


	/// <summary>Returns if a token is the <c>SET</c> of <c>ON DELETE SET</c> or <c>ON UPDATE SET</c> in a foreign key, which does not
	///          end an unclosed group.</summary>
	/// <param name="i">Index.</param>
	/// <returns>Returns TRUE if the token is the <c>SET</c> of a referential action, otherwise returns FALSE.</returns>
	private bool _IsReferentialSet(int i)
	{
		return (_Is(i, "SET") && _IsAny(i - 1, "DELETE", "UPDATE") && _Is(i - 2, "ON"));
	}


	/// <summary>Returns if a token starts another column constraint, which ends a <c>REFERENCES</c> clause.</summary>
	/// <param name="i">Index.</param>
	/// <returns>Returns TRUE if the token starts a constraint, otherwise returns FALSE.</returns>
	private bool _IsConstraintStart(int i)
	{
		if(_IsAny(i, "PRIMARY", "UNIQUE", "CHECK", "COLLATE", "GENERATED", "CONSTRAINT", "AUTOINCREMENT")) { return true; }
		if(_Is(i, "DEFAULT")) { return !_Is(i - 1, "SET"); }
		if(_Is(i, "NOT")) { return _Is(i + 1, "NULL"); }
		return false;
	}


	/// <summary>Returns if a group holds the column definitions of CREATE TABLE.</summary>
	/// <param name="group">Index of the opening parenthesis.</param>
	/// <returns>Returns TRUE if the group holds column definitions, otherwise returns FALSE.</returns>
	private bool _IsCreateTableGroup(int group)
	{
		if((group == _NONE) || (_Open[group] != _NONE) || (!_Is(0, "CREATE"))) { return false; }

		for(int i = 1; i < group; i++)
		{
			if(_Is(i, "TABLE")) { return true; }
			if(!_IsAny(i, "TEMP", "TEMPORARY", "VIRTUAL")) { return false; }
		}
		return false;
	}


	/// <summary>Returns if a token is part of CREATE INDEX or CREATE TRIGGER.</summary>
	/// <param name="i">Token index.</param>
	/// <returns>Returns TRUE if the statement creates an index or a trigger and the token is part of its header.</returns>
	private bool _InCreate(int i)
	{
		if(!_Is(0, "CREATE")) { return false; }

		for(int j = 1; (j < i) && (j < 5); j++)
		{
			if(_Is(j, "INDEX")) { return true; }
			if(_Is(j, "TRIGGER")) { return !_InTriggerBody(i); }
		}
		return false;
	}


	/// <summary>Returns if a token is part of a CREATE TRIGGER statement.</summary>
	/// <param name="i">Token index.</param>
	/// <returns>Returns TRUE if the statement creates a trigger, otherwise returns FALSE.</returns>
	private bool _InTrigger(int i)
	{
		if(!_Is(0, "CREATE")) { return false; }

		for(int j = 1; (j < _Tokens.Count) && (j < 4); j++)
		{
			if(_Is(j, "TRIGGER")) { return true; }
		}
		return false;
	}


	/// <summary>Gets the end of the head of a trigger, whose table is no table in scope; the body refers to it as <c>NEW</c> and
	///          <c>OLD</c>.</summary>
	/// <returns>Returns the index of the first token after <c>FOR EACH ROW</c>, or of <c>WHEN</c> or <c>BEGIN</c>.</returns>
	private int _GetTriggerHeaderEnd()
	{
		for(int i = 0; i < _Tokens.Count; i = _Next(i))
		{
			if(_IsAny(i, "BEGIN", "WHEN") || (_Dialect.HasBlocks && _Is(i, "DECLARE"))) { return i; }
			if(_Is(i, "ROW") && _Is(i - 1, "EACH")) { return (i + 1); }
		}
		return _Tokens.Count;
	}


	/// <summary>Returns if a token is in the body of a trigger.</summary>
	/// <param name="i">Token index.</param>
	/// <returns>Returns TRUE if a BEGIN precedes the token at top level, otherwise returns FALSE.</returns>
	private bool _InTriggerBody(int i)
	{
		for(int j = 0; (j < i) && (j < _Tokens.Count); j = _Next(j))
		{
			if(_Is(j, "BEGIN")) { return true; }
		}
		return false;
	}


	/// <summary>Returns if a token is in a FROM clause.</summary>
	/// <param name="i">Token index.</param>
	/// <returns>Returns TRUE if the last clause before the token is FROM or JOIN.</returns>
	private bool _InFromClause(int i)
	{
		int c = _FindClause(i, _Open[i], out int level);
		return ((c != _NONE) && (level == _Open[i]) && _IsAny(c, "FROM", "JOIN"));
	}


	/// <summary>Finds the clause keyword before a position.</summary>
	/// <param name="k">Index where the word is in the token list.</param>
	/// <param name="group">Index of the opening parenthesis of the level.</param>
	/// <param name="level">Receives the level of the clause keyword.</param>
	/// <returns>Returns the index of the clause keyword, <see cref="_NONE"/> if there is none.</returns>
	private int _FindClause(int k, int group, out int level)
	{
		level = group;

		for(int i = _Previous(k, group); ; i = _Previous(i, level))
		{
			if(i == _NONE)
			{
				if((level == _NONE) || _IsQuery(level)) { return _NONE; }

				// a group without query: function arguments, IN lists, CASE parts and the like belong to the enclosing clause
				i = level;
				level = _Open[level];
				continue;
			}

			if(_Tokens[i].Kind == SqlTokenKind.DELIMITER) { return _NONE; }
			if((_Tokens[i].Kind != SqlTokenKind.KEYWORD) && (_Tokens[i].Kind != SqlTokenKind.IDENTIFIER)) { continue; }
			if(_Is(i, "BEGIN") && (i != 0)) { return _NONE; }
			if(_Is(i, "REPLACE") && _IsStatementStart(i)) { return i; }
			if(!(_Clauses.Contains(_Upper[i]) || (_Is(i, "FETCH") && _HasFetch && (!_IsStatementStart(i))))) { continue; }
			if(_Is(i, "FROM") && (level > 0) && _FromFunctions.Contains(_Upper[level - 1])) { continue; }

			if(_Is(i, "BY") && (!_IsAny(i - 1, "GROUP", "ORDER", "PARTITION")) &&
			   !(_Dialect.HasHierarchicalQueries && (_IsAny(i - 1, "CONNECT", "SIBLINGS") || (_Is(i - 1, "NOCYCLE") && _Is(i - 2, "CONNECT")))))
			{
				continue;
			}
			if(_IsAny(i, "CREATE", "DROP", "ALTER", "DELETE", "INSERT", "PRAGMA", "EXPLAIN", "ATTACH", "DETACH", "VACUUM", "ANALYZE",
					  "REINDEX", "COMMIT", "ROLLBACK", "SAVEPOINT", "RELEASE", "END") && (!_IsStatementStart(i)))
			{
				continue;
			}
			if(_Is(i, "UPDATE") && (!_IsStatementStart(i)) && (!_Is(i - 1, "DO"))) { continue; }
			if(_Is(i, "SET") && (i > 0) && (!_IsName(i - 1)) && (!_Is(i - 1, "UPDATE")) && (!_IsOp(i - 1, ")"))) { continue; }

			return i;
		}
	}


	/// <summary>Returns if a token ends an operand.</summary>
	/// <param name="p1">Token index.</param>
	/// <param name="p2">Index of the token before.</param>
	/// <returns>Returns TRUE if an operator or a keyword can follow, FALSE if an operand can follow.</returns>
	private bool _IsOperandEnd(int p1, int p2)
	{
		if(p1 == _NONE) { return false; }

		switch(_Tokens[p1].Kind)
		{
			case SqlTokenKind.IDENTIFIER:
			case SqlTokenKind.QUOTED_IDENTIFIER:
			case SqlTokenKind.STRING:
			case SqlTokenKind.NUMBER:
			case SqlTokenKind.BLOB:
			case SqlTokenKind.PARAMETER:
				return true;
			case SqlTokenKind.KEYWORD:
				return (_IsAny(p1, "NULL", "TRUE", "FALSE", "END", "CURRENT_DATE", "CURRENT_TIME", "CURRENT_TIMESTAMP", "ASC", "DESC") ||
						(!_Reserved.Contains(_Upper[p1]) && !_Clauses.Contains(_Upper[p1]) && !_Following.ContainsKey(_Upper[p1]) &&
						 !_Dialect.Following.ContainsKey(_Upper[p1]) &&
						 !_IsAny(p1, "CAST", "EXISTS", "LIKE", "GLOB", "BETWEEN", "ESCAPE", "COLLATE", "DEFAULT", "REFERENCES", "TABLE",
								 "VIEW", "INDEX", "TRIGGER", "IF", "RECURSIVE", "MATERIALIZED", "TEMP", "TEMPORARY", "UNIQUE", "VIRTUAL",
								 "COLUMN", "ADD", "RENAME", "TO", "REGEXP", "MATCH", "ISNULL", "NOTNULL")));
			case SqlTokenKind.OPERATOR:
				if(_IsGroup(p1) || _IsOp(p1, ")")) { return true; }
				if(_IsOp(p1, "*")) { return ((p2 == _NONE) || _IsOp(p2, ",") || _IsOp(p2, ".") || _IsAny(p2, "SELECT", "DISTINCT", "ALL")); }
				return false;
		}
		return false;
	}


	/// <summary>Sets an expression context: columns, functions, aliases and keywords that start an expression.</summary>
	/// <param name="distinct">Determines if DISTINCT and ALL fit, at the start of a select list.</param>
	private void _SetExpression(bool distinct = false)
	{
		_Context.Kinds |= (SqlCompletionKinds.COLUMNS | SqlCompletionKinds.FUNCTIONS | SqlCompletionKinds.ALIASES);
		_AddKeywords(_ExpressionStart, _Dialect.ExpressionStart);
		if(distinct) { _AddKeywords(["DISTINCT", "ALL"]); }
	}


	/// <summary>Determines what is expected in an expression.</summary>
	/// <param name="operand">Determines if the previous token ends an operand.</param>
	/// <param name="group">Index of the opening parenthesis of the level.</param>
	/// <param name="follow">Keywords that follow the expression.</param>
	private void _AnalyzeExpression(bool operand, int group, params IEnumerable<string>[] follow)
	{
		if(operand)
		{
			_AddKeywords(_ExpressionFollow);
			if((group == _NONE) || _IsQuery(group)) { _AddKeywords(follow); }
			if(_IsInCase(group)) { _AddKeywords(["WHEN", "THEN", "ELSE", "END"]); }
			return;
		}
		_SetExpression();
	}


	/// <summary>Returns if the position is in a CASE expression of a level.</summary>
	/// <param name="group">Index of the opening parenthesis of the level.</param>
	/// <returns>Returns TRUE if a CASE without END precedes the position.</returns>
	private bool _IsInCase(int group)
	{
		int depth = 0;

		for(int i = group + 1; i < _Tokens.Count; i = _Next(i))
		{
			if(_Tokens[i].End > _Context.ReplaceStart) { break; }
			if(_Is(i, "CASE")) { depth++; }
			else if(_Is(i, "END") && (depth > 0)) { depth--; }
		}
		return (depth > 0);
	}


	/// <summary>Gets the table of the JOIN before an ON keyword.</summary>
	/// <param name="on">Index of the ON keyword.</param>
	/// <returns>Returns the table, NULL if there is none.</returns>
	private SqlTableReference? _GetJoinTable(int on)
	{
		int group = _Open[on];

		for(int i = _Previous(on, group); i != _NONE; i = _Previous(i, group))
		{
			if(!_Is(i, "JOIN")) { continue; }

			int start = _Tokens[Math.Min(i + 1, _Tokens.Count - 1)].Start;
			return _Context.Tables.FirstOrDefault(m => (!m.IsOuter) && (m.Position == start));
		}
		return null;
	}


	/// <summary>Determines what is expected in a FROM clause.</summary>
	/// <param name="k">Index where the word is in the token list.</param>
	/// <param name="c">Index of FROM or JOIN.</param>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="p2">Index of the token before.</param>
	/// <param name="join">Determines if the clause is a JOIN.</param>
	private void _AnalyzeFrom(int k, int c, int p1, int p2, bool join)
	{
		if((p1 == c) || ((!join) && _IsOp(p1, ",")))
		{
			_Context.Kinds = _OBJECTS;
			_Context.IsJoinTarget = (join && (p1 == c) && (!_IsAny(c - 1, "CROSS", "NATURAL")) && (!_Is(c - 2, "NATURAL")));
			return;
		}
		if(_Is(p1, "AS")) { return; }
		if(_IsOp(p1, ".")) { return; }
		if((!_Dialect.HasTableAliasAs) && _Is(p1, "OF") && _Is(p2, "AS"))
		{
			_AddKeywords(["TIMESTAMP", "SCN"]);
			return;
		}
		if((!_Dialect.HasTableAliasAs) && _IsAny(p1, "TIMESTAMP", "SCN") && _Is(p2, "OF") && _Is(p2 - 1, "AS"))
		{
			_SetExpression();
			return;
		}

		if(_IsName(p1) || _IsGroup(p1))
		{
			if(join) { _AddKeywords(["ON", "USING"]); }
			if(!(_IsName(p1) && (_IsName(p2) || _Is(p2, "AS") || _IsGroup(p2))))
			{
				_AddKeywords(_Dialect.HasTableAliasAs ? ["AS"] : ["AS OF TIMESTAMP", "AS OF SCN"]);
			}
			_AddKeywords(_Dialect.FromFollow, _Hierarchy, ["GROUP BY", "ORDER BY"], _Dialect.RowLimit, _Dialect.QueryEnd);
			if(_Is(0, "UPDATE") || _Is(0, "DELETE")) { _AddKeywords(["RETURNING"]); }
		}
	}


	/// <summary>Determines if an object name is expected after keywords that the clauses do not cover: tables after <c>TABLE</c>
	///          in lists (<c>FOR TABLE</c> of publications, <c>TRUNCATE TABLE</c>, <c>LOCK TABLE</c>) and after <c>TRUNCATE</c>,
	///          schemas after <c>TABLES IN SCHEMA</c>, databases after <c>USE</c> (MySQL, MariaDB), functions after <c>HANDLER</c>, <c>VALIDATOR</c> and <c>EXECUTE FUNCTION</c>,
	///          and the keywords of publications and foreign data wrappers.</summary>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="p2">Index of the token before.</param>
	/// <returns>Returns TRUE if the position has been analyzed, otherwise returns FALSE.</returns>
	/// <remarks><c>CREATE TABLE</c>, <c>ALTER TABLE</c> and <c>DROP TABLE</c> are left to the clauses.</remarks>
	private bool _AnalyzeObjectReference(int p1, int p2)
	{
		if(p1 == _NONE) { return false; }

		bool publication = (_IsAny(0, "CREATE", "ALTER") && _Is(1, "PUBLICATION"));
		bool wrapper = (_IsAny(0, "CREATE", "ALTER") && _Is(1, "FOREIGN") && _Is(2, "DATA") && _Is(3, "WRAPPER"));

		if(_Is(p1, "TABLE") && (p2 != _NONE) && (_IsAny(p2, "FOR", "ADD", "SET", "DROP", "TRUNCATE", "LOCK") || _IsOp(p2, ",")) && !_Is(p2 - 1, "IF") &&
		   !((p2 == 0) && _Is(p2, "DROP")))
		{
			_Context.Kinds = (SqlCompletionKinds.TABLES | SqlCompletionKinds.SCHEMAS);
			return true;
		}
		if(_Is(p1, "TRUNCATE") && (p1 == 0))
		{
			_Context.Kinds = (SqlCompletionKinds.TABLES | SqlCompletionKinds.SCHEMAS);
			_AddKeywords(["TABLE", "ONLY"]);
			return true;
		}
		if(_Is(p1, "USE") && (p1 == 0))
		{
			_Context.Kinds = SqlCompletionKinds.SCHEMAS;
			return true;
		}
		if(_Is(p1, "SCHEMA") && _Is(p2, "IN") && _Is(p2 - 1, "TABLES"))
		{
			_Context.Kinds = SqlCompletionKinds.SCHEMAS;
			return true;
		}
		if(_IsAny(p1, "HANDLER", "VALIDATOR") && wrapper)
		{
			_Context.Kinds = SqlCompletionKinds.FUNCTIONS;
			return true;
		}
		if(_IsAny(p1, "FUNCTION", "PROCEDURE") && _Is(p2, "EXECUTE"))
		{
			_Context.Kinds = (SqlCompletionKinds.FUNCTIONS | SqlCompletionKinds.SCHEMAS);
			return true;
		}

		if(publication)
		{
			if(_Is(p1, "FOR")) { _AddKeywords(["TABLE", "ALL TABLES", "TABLES IN SCHEMA"]); return true; }
			if(_IsAny(p1, "ADD", "SET", "DROP") && (p1 > 2)) { _AddKeywords(["TABLE", "TABLES IN SCHEMA"]); return true; }
			if(_IsOp(p1, ",") && _InList(p1, "TABLE"))
			{
				_Context.Kinds = (SqlCompletionKinds.TABLES | SqlCompletionKinds.SCHEMAS);
				_AddKeywords(["TABLE", "TABLES IN SCHEMA"]);
				return true;
			}
			if(_IsOp(p1, ",") && _InList(p1, "SCHEMA"))
			{
				_Context.Kinds = SqlCompletionKinds.SCHEMAS;
				_AddKeywords(["TABLE", "TABLES IN SCHEMA"]);
				return true;
			}
			if(_IsName(p1) && (p2 == 1)) { _AddKeywords(_Is(0, "CREATE") ? ["FOR", "WITH"] : ["ADD", "SET", "DROP", "RENAME TO", "OWNER TO"]); return true; }
			if((_IsName(p1) || _IsGroup(p1)) && (_InList(p1, "TABLE") || _InList(p1, "SCHEMA") || _Is(p1, "TABLES")) && _Is(0, "CREATE"))
			{
				_AddKeywords(["WITH", "WHERE"]);
				return true;
			}
			return false;
		}
		if(wrapper && (_IsName(p1) || _IsGroup(p1)) && (p1 >= 4) && !_IsAny(p1, "HANDLER", "VALIDATOR", "OPTIONS"))
		{
			_AddKeywords(["HANDLER", "NO HANDLER", "VALIDATOR", "NO VALIDATOR", "OPTIONS"]);
			return true;
		}
		return false;
	}


	/// <summary>Determines if a token is part of a list that starts with a keyword: names, dots, commas, groups and
	///          <c>WHERE</c> back to the keyword.</summary>
	/// <param name="i">Index of the token.</param>
	/// <param name="keyword">Keyword that starts the list.</param>
	/// <returns>Returns TRUE if the list starts with the keyword, otherwise returns FALSE.</returns>
	private bool _InList(int i, string keyword)
	{
		for(int j = i; j >= 0; j = _Previous(j, _NONE))
		{
			if(_Is(j, keyword)) { return true; }
			if(!(_IsName(j) || _IsOp(j, ".") || _IsOp(j, ",") || _IsGroup(j) || _Is(j, "WHERE"))) { return false; }
		}
		return false;
	}


	/// <summary>Determines what is expected in a CREATE statement.</summary>
	/// <param name="c">Index of CREATE.</param>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="p2">Index of the token before.</param>
	private void _AnalyzeCreate(int c, int p1, int p2)
	{
		if(p1 == c)
		{
			_AddKeywords(_Dialect.CreateKinds);
			return;
		}
		if(_IsAny(p1, "REPLACE", "ALTER") && _Is(p2, "OR") && (p2 == c + 1) && (_Dialect.CreateOrReplaceKinds.Count > 0))
		{
			_AddKeywords(_Dialect.CreateOrReplaceKinds);
			return;
		}
		if((p1 != _NONE) && _KindFollowing.TryGetValue(_Upper[p1], out string[]? kinds) && _IsKindStart(c, p1))
		{
			_AddKeywords(kinds);
			return;
		}
		if(_IsAny(p1, "TEMP", "TEMPORARY")) { _AddKeywords(["TABLE", "VIEW", "TRIGGER"]); return; }
		if(_Is(p1, "UNIQUE")) { _AddKeywords(["INDEX"]); return; }
		if(_Is(p1, "VIRTUAL")) { _AddKeywords(["TABLE"]); return; }
		if(_IsAny(p1, "TABLE", "VIEW", "INDEX", "TRIGGER")) { _AddKeywords(["IF NOT EXISTS"]); return; }
		if(_Is(p1, "EXISTS")) { return; }

		bool table = false, view = false, index = false, trigger = false, unit = false, sequence = false, synonym = false;
		int kind = _NONE;
		for(int i = c + 1; i < p1; i++)
		{
			kind = i;
			if(_Is(i, "TABLE")) { table = true; break; }
			if(_Is(i, "VIEW")) { view = true; break; }
			if(_Is(i, "INDEX")) { index = true; break; }
			if(_Is(i, "TRIGGER")) { trigger = true; break; }
			if(_Dialect.HasBlocks && (_IsAny(i, "PACKAGE", "BODY") || (_Is(i, "TYPE") && (!_Is(i + 1, "BODY"))))) { unit = true; break; }
			if(_Dialect.HasBlocks && _Is(i, "SEQUENCE")) { sequence = true; break; }
			if(_Dialect.HasBlocks && _Is(i, "SYNONYM")) { synonym = true; break; }
		}

		if(_IsGroup(p1) && table && (_Open[p1] == _NONE)) { _AddKeywords(["WITHOUT ROWID", "STRICT"]); return; }
		if(synonym && _Is(p1, "FOR"))
		{
			_Context.Kinds = (_OBJECTS | SqlCompletionKinds.PROCEDURES);
			return;
		}
		if(!_IsName(p1)) { return; }

		if(unit && (p1 == kind + 1)) { _AddKeywords(_Is(kind, "TYPE") ? ["AS OBJECT", "AS", "IS"] : ["IS", "AS"]); return; }
		if(synonym && (p1 == kind + 1)) { _AddKeywords(["FOR"]); return; }
		if(sequence && (p1 >= kind + 1))
		{
			_AddKeywords(["START WITH", "INCREMENT BY", "MINVALUE", "MAXVALUE", "CACHE", "NOCACHE", "CYCLE", "NOCYCLE"]);
			return;
		}

		if(table && !_Is(p2, "AS")) { _AddKeywords(["AS SELECT"]); }
		else if(view && !_Is(p2, "AS")) { _AddKeywords(["AS SELECT", "AS"]); }
		else if(index) { _AddKeywords(["ON"]); }
		else if(trigger)
		{
			if(_IsAny(p1, "INSERT", "DELETE") || (_IsName(p1) && _IsAny(p2, "OF", ","))) { _AddKeywords(["ON"]); }
			else if(_Is(p1, "UPDATE")) { _AddKeywords(["ON", "OF"]); }
			else if(_IsAny(p1, "BEFORE", "AFTER")) { _AddKeywords(["INSERT", "UPDATE", "DELETE"]); }
			else if(_Is(p1, "INSTEAD")) { _AddKeywords(["OF"]); }
			else if(_Is(p1, "OF") && _Is(p2, "INSTEAD")) { _AddKeywords(["INSERT", "UPDATE", "DELETE"]); }
			else { _AddKeywords(["BEFORE", "AFTER", "INSTEAD OF"]); }
		}
	}


	/// <summary>Determines what is expected in a DROP statement.</summary>
	/// <param name="c">Index of DROP.</param>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="p2">Index of the token before.</param>
	private void _AnalyzeDrop(int c, int p1, int p2)
	{
		if(p1 == c)
		{
			_AddKeywords(_Dialect.DropKinds);
			return;
		}
		if((p1 == c + 1) && _KindFollowing.TryGetValue(_Upper[p1], out string[]? kinds) && (!_IsAny(p1, "EDITIONABLE", "NONEDITIONABLE", "FORCE", "NOFORCE")))
		{
			_AddKeywords(kinds);
			if(_Is(p1, "PACKAGE") && _Dialect.HasBlocks) { _Context.Kinds = (SqlCompletionKinds.PROCEDURES | SqlCompletionKinds.SCHEMAS); }
			if(!_IsAny(p1, "PACKAGE", "TYPE")) { return; }
		}

		int kind = (c + 1);
		if(_KindFollowing.ContainsKey(_Upper[kind]) && _IsAny(kind + 1, "VIEW", "SYNONYM", "BODY", "LINK", "TABLE", "INDEX")) { kind++; }
		bool exists = _Is(p1, "EXISTS") && _Is(p2, "IF");

		if((p1 == kind) || (exists && (p2 == kind + 1)))
		{
			if(_Is(kind, "TABLE")) { _Context.Kinds = (SqlCompletionKinds.TABLES | SqlCompletionKinds.SCHEMAS); }
			else if(_Is(kind, "VIEW")) { _Context.Kinds = (SqlCompletionKinds.VIEWS | SqlCompletionKinds.SCHEMAS); }
			else if(_Dialect.HasBlocks && (_IsAny(kind, "PROCEDURE", "PACKAGE") || (_Is(kind, "BODY") && _Is(kind - 1, "PACKAGE"))))
			{
				_Context.Kinds = (SqlCompletionKinds.PROCEDURES | SqlCompletionKinds.SCHEMAS);
			}
			if(!exists) { _AddKeywords(["IF EXISTS"]); }
		}
		else if(_Is(kind, "TABLE") && _IsName(p1) && (p1 > kind))
		{
			_AddKeywords(_Dialect.DropTableKeywords);
		}
	}


	/// <summary>Determines what is expected in an ALTER statement.</summary>
	/// <param name="c">Index of ALTER.</param>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="p2">Index of the token before.</param>
	/// <param name="k">Index where the word is in the token list.</param>
	private void _AnalyzeAlter(int c, int p1, int p2, int k)
	{
		if(p1 == c)
		{
			_AddKeywords(_Dialect.AlterKinds);
			return;
		}
		if(!_Is(c + 1, "TABLE"))
		{
			if(_Dialect.AlterKinds.Count > 1) { _AnalyzeAlterObject(c, p1); }
			return;
		}
		if(p1 == c + 1)
		{
			_Context.Kinds = (SqlCompletionKinds.TABLES | SqlCompletionKinds.SCHEMAS);
			return;
		}

		int after = _ReadName(c + 2, out List<string> parts);
		if(parts.Count == 0) { return; }

		if(p1 == after - 1)
		{
			_AddKeywords(_Dialect.AlterTableActions);
			return;
		}

		SqlTableReference table = new(parts, null, SqlTableSource.TABLE, _Tokens[c + 2].Start);
		bool modify = _Dialect.AlterTableActions.Contains("MODIFY");
		if(modify && _Is(p1, "MODIFY") && (p1 == after))
		{
			_Context.Tables = [table];
			_Context.Kinds = SqlCompletionKinds.COLUMNS;
			_AddKeywords(["CONSTRAINT"]);
			return;
		}
		if(modify && _IsName(p1) && _Is(p2, "MODIFY") && (p2 == after))
		{
			_Context.Kinds = SqlCompletionKinds.DATA_TYPES;
			_AddKeywords(_Dialect.ModifyColumnKeywords);
			return;
		}
		if(_Is(p1, "ADD") && (p1 == after) && (_Dialect.AlterTableAddKeywords.Count > 0))
		{
			_AddKeywords(_Dialect.AlterTableAddKeywords);
			return;
		}
		if((_IsAny(p1, "RENAME", "DROP") && (p1 == after)) || (_Is(p1, "COLUMN") && _IsAny(p2, "RENAME", "DROP")))
		{
			_Context.Tables = [table];
			_Context.Kinds = SqlCompletionKinds.COLUMNS;
			if(!_Is(p1, "COLUMN")) { _AddKeywords(_Is(p1, "RENAME") ? ["TO", "COLUMN"] : ["COLUMN"]); }
			return;
		}
		if(_IsName(p1) && ((_Is(p2, "COLUMN") && _Is(p2 - 1, "ADD")) || _Is(p2, "ADD")))
		{
			_Context.Kinds = SqlCompletionKinds.DATA_TYPES;
			return;
		}
		if(_IsName(p1) && ((_Is(p2, "COLUMN") && _Is(p2 - 1, "RENAME")) || (_Is(p2, "RENAME") && (p2 == after))))
		{
			_AddKeywords(["TO"]);
		}
	}


	/// <summary>Determines what is expected after <c>FETCH</c> in a query: <c>FETCH FIRST n ROWS ONLY</c>.</summary>
	/// <param name="c">Index of the FETCH keyword.</param>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="p2">Index of the token before the previous one.</param>
	private void _AnalyzeFetch(int c, int p1, int p2)
	{
		if(_IsAny(p1, "FIRST", "NEXT") && (p2 == c)) { return; }

		bool count = ((p1 != _NONE) && ((_Tokens[p1].Kind == SqlTokenKind.NUMBER) || (_Tokens[p1].Kind == SqlTokenKind.PARAMETER) || _IsName(p1)));
		if(count && _IsAny(p2, "FIRST", "NEXT")) { _AddKeywords(["ROWS ONLY", "ROW ONLY", "PERCENT ROWS ONLY", "ROWS WITH TIES"]); }
		else if(_Is(p1, "PERCENT")) { _AddKeywords(["ROWS ONLY", "ROWS WITH TIES"]); }
		else if(_IsAny(p1, "ROWS", "ROW")) { _AddKeywords(["ONLY", "WITH TIES"]); }
	}


	/// <summary>Determines what is expected in <c>GRANT</c> and <c>REVOKE</c> statements, if the dialect names privileges
	///          (<see cref="SqlCompletionDialect.Privileges"/>).</summary>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="p2">Index of the token before the previous one.</param>
	private void _AnalyzeGrant(int p1, int p2)
	{
		string target = (_Is(0, "GRANT") ? "TO" : "FROM");
		int on = _NONE, to = _NONE;

		for(int i = 1; i <= p1; i = _Next(i))
		{
			if(_Is(i, "ON") && (on == _NONE)) { on = i; }
			if(_Is(i, target)) { to = i; }
		}

		if(to != _NONE)
		{
			if(p1 == to) { _AddKeywords(["PUBLIC"]); }
			else if(_IsName(p1) || _Is(p1, "PUBLIC")) { _AddKeywords(_Is(0, "GRANT") ? ["WITH GRANT OPTION", "WITH ADMIN OPTION"] : []); }
			return;
		}
		if(on == _NONE)
		{
			if((p1 == 0) || _IsOp(p1, ",")) { _AddKeywords(_Dialect.Privileges); }
			else if(!_IsOp(p1, "(")) { _AddKeywords(["ON", target]); }
			return;
		}
		if(p1 == on)
		{
			_Context.Kinds = (_OBJECTS | SqlCompletionKinds.PROCEDURES);
			_AddKeywords(["DIRECTORY"]);
			return;
		}
		if((_IsName(p1) || _IsGroup(p1)) && (p2 != _NONE) && (!_IsOp(p1, "."))) { _AddKeywords([target]); }
	}


	/// <summary>Determines what is expected in <c>COMMENT ON</c> statements, if the dialect names the kinds of objects
	///          (<see cref="SqlCompletionDialect.CommentKinds"/>).</summary>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="p2">Index of the token before the previous one.</param>
	private void _AnalyzeComment(int p1, int p2)
	{
		if(p1 == 1)
		{
			_AddKeywords(_Dialect.CommentKinds);
			return;
		}
		if(p1 == 2)
		{
			if(_Is(2, "TABLE")) { _Context.Kinds = (SqlCompletionKinds.TABLES | SqlCompletionKinds.VIEWS | SqlCompletionKinds.SCHEMAS); }
			else if(_Is(2, "COLUMN")) { _Context.Kinds = (SqlCompletionKinds.TABLES | SqlCompletionKinds.VIEWS | SqlCompletionKinds.SCHEMAS | SqlCompletionKinds.COLUMNS); }
			else if(_Is(2, "MATERIALIZED")) { _AddKeywords(["VIEW"]); }
			return;
		}
		if((p1 == 3) && _Is(3, "VIEW") && _Is(2, "MATERIALIZED"))
		{
			_Context.Kinds = (SqlCompletionKinds.VIEWS | SqlCompletionKinds.SCHEMAS);
			return;
		}
		if(_IsName(p1) && (p2 >= 2) && (!_Is(p2, "IS"))) { _AddKeywords(["IS"]); }
	}


	/// <summary>Determines what is expected after the kind of an object in <c>ALTER</c> statements other than
	///          <c>ALTER TABLE</c>, for kinds that the dialect names (<see cref="SqlCompletionDialect.AlterKinds"/>).</summary>
	/// <param name="c">Index of the ALTER keyword.</param>
	/// <param name="p1">Index of the previous token.</param>
	private void _AnalyzeAlterObject(int c, int p1)
	{
		int kind = (c + 1);
		if(_IsAny(kind, "MATERIALIZED", "PACKAGE", "TYPE") && _IsAny(kind + 1, "VIEW", "BODY")) { kind++; }
		if(!_Dialect.AlterKinds.Contains(_Upper[kind]) && !_Is(kind, "BODY") && !(_Is(kind, "VIEW") && _Is(kind - 1, "MATERIALIZED"))) { return; }

		bool routine = (_IsAny(kind, "PROCEDURE", "PACKAGE", "BODY") && (!_Is(kind - 1, "TYPE")));

		if(p1 == kind)
		{
			if(_IsAny(kind, "SESSION", "SYSTEM")) { _AddKeywords(["SET"]); }
			else if(_Is(kind, "VIEW")) { _Context.Kinds = (SqlCompletionKinds.VIEWS | SqlCompletionKinds.SCHEMAS); }
			else if(routine) { _Context.Kinds = (SqlCompletionKinds.PROCEDURES | SqlCompletionKinds.SCHEMAS); }
			if(_IsAny(kind, "PACKAGE", "TYPE")) { _AddKeywords(["BODY"]); }
			return;
		}

		int after = _ReadName(kind + 1, out List<string> parts);
		if(parts.Count == 0) { return; }

		if(p1 == after - 1)
		{
			string[] actions = _Upper[kind] switch
			{
				"VIEW" => (_Is(kind - 1, "MATERIALIZED") ? ["COMPILE", "REFRESH"] : ["COMPILE", "READ ONLY", "READ WRITE", "EDITIONABLE", "NONEDITIONABLE"]),
				"TRIGGER" => ["ENABLE", "DISABLE", "COMPILE", "RENAME TO"],
				"INDEX" => ["REBUILD", "RENAME TO", "UNUSABLE", "VISIBLE", "INVISIBLE", "COALESCE"],
				"SEQUENCE" => ["INCREMENT BY", "MINVALUE", "MAXVALUE", "CACHE", "NOCACHE", "CYCLE", "NOCYCLE", "RESTART"],
				"USER" => ["IDENTIFIED BY", "DEFAULT TABLESPACE", "QUOTA", "ACCOUNT LOCK", "ACCOUNT UNLOCK", "PASSWORD EXPIRE"],
				"SYNONYM" => ["COMPILE"],
				_ => ["COMPILE", "EDITIONABLE", "NONEDITIONABLE"]
			};
			_AddKeywords(actions);
			return;
		}
		if(_Is(p1, "COMPILE") && (p1 == after) && _Is(kind, "PACKAGE")) { _AddKeywords(["BODY", "SPECIFICATION", "DEBUG"]); }
	}


	/// <summary>Returns if the tokens between the CREATE keyword and a token only modify the kind of an object, for example
	///          <c>OR REPLACE</c>.</summary>
	/// <param name="c">Index of the CREATE keyword.</param>
	/// <param name="i">Index of the token.</param>
	/// <returns>Returns TRUE if the token starts the kind of the object, otherwise returns FALSE.</returns>
	private bool _IsKindStart(int c, int i)
	{
		for(int j = c + 1; j < i; j++)
		{
			if(!_IsAny(j, "OR", "REPLACE", "EDITIONABLE", "NONEDITIONABLE", "FORCE", "NOFORCE")) { return false; }
		}
		return true;
	}


	/// <summary>Returns if an INTO keyword names variables, not a table: <c>SELECT … INTO</c>, <c>FETCH … INTO</c>,
	///          <c>BULK COLLECT INTO</c> and <c>RETURNING … INTO</c> in dialects with procedural blocks.</summary>
	/// <param name="i">Index of the token.</param>
	/// <returns>Returns TRUE if the token is an INTO keyword before variables, otherwise returns FALSE.</returns>
	private bool _IsVariableInto(int i)
	{
		if((!_Dialect.HasBlocks) || (!_Is(i, "INTO"))) { return false; }
		if(_Is(i - 1, "COLLECT")) { return true; }

		return (_IsInto(i, "SELECT") || _IsInto(i, "FETCH") || _IsInto(i, "RETURNING") || _IsInto(i, "IMMEDIATE"));
	}


	/// <summary>Returns if an INTO keyword belongs to a statement or clause: the keyword is the nearest of
	///          <c>INSERT</c>, <c>MERGE</c>, <c>SELECT</c>, <c>FETCH</c>, <c>RETURNING</c> and <c>IMMEDIATE</c> before it in the
	///          statement.</summary>
	/// <param name="into">Index of the INTO keyword.</param>
	/// <param name="keyword">Keyword.</param>
	/// <returns>Returns TRUE if the INTO keyword belongs to the keyword, otherwise returns FALSE.</returns>
	private bool _IsInto(int into, string keyword)
	{
		int group = _Open[into];

		for(int i = _Previous(into, group); i != _NONE; i = _Previous(i, group))
		{
			if((_Tokens[i].Kind == SqlTokenKind.DELIMITER) || _IsAny(i, "BEGIN", "THEN", "LOOP", "ELSE", "DECLARE")) { return false; }
			if(_IsAny(i, "INSERT", "MERGE", "SELECT", "FETCH", "RETURNING", "IMMEDIATE")) { return _Is(i, keyword); }
		}
		return false;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods: procedural blocks                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if the statement is a procedural block, if the dialect has them: an anonymous block or the definition
	///          of a procedure, a function, a package, a type body or a trigger.</summary>
	/// <returns>Returns TRUE if the statement is a procedural block, otherwise returns FALSE.</returns>
	private bool _IsBlock()
	{
		if((!_Dialect.HasBlocks) || (_Tokens.Count == 0)) { return false; }
		if(_IsAny(0, "DECLARE", "BEGIN")) { return true; }
		if(!_Is(0, "CREATE")) { return false; }

		for(int i = 1; (i < _Tokens.Count) && (i < 6); i++)
		{
			if(_IsAny(i, _BlockUnits) || (_Is(i, "TYPE") && _Is(i + 1, "BODY"))) { return true; }
			if(!_IsAny(i, "OR", "REPLACE", "EDITIONABLE", "NONEDITIONABLE")) { return false; }
		}
		return false;
	}


	/// <summary>Gets the first token of the statement of a procedural block that contains a position.</summary>
	/// <param name="k">Index of the position in the token list.</param>
	/// <param name="declaration">Returns TRUE if the statement is in a declaration section, FALSE if it is in a body.</param>
	/// <returns>Returns the index of the first token, the index of the position if the statement starts there, and
	///          <see cref="_NONE"/> if the position is in the head of a procedure, a function, a package or a trigger.</returns>
	/// <remarks>Statements start after <c>DECLARE</c>, <c>BEGIN</c>, <c>;</c>, labels, <c>IS</c> and <c>AS</c> of the head
	///          of a unit, <c>THEN</c> of <c>IF</c>, <c>ELSIF</c>, <c>WHEN</c> and <c>CASE</c>, <c>LOOP</c> and at <c>ELSE</c>
	///          and <c>EXCEPTION</c>.</remarks>
	private int _GetBlockStatementStart(int k, out bool declaration)
	{
		int rval = 0;
		bool trigger = _InTrigger(0);
		bool header = _Is(0, "CREATE");

		declaration = false;
		for(int i = 0; i < k; i = _Next(i))
		{
			if(_Is(i, "DECLARE"))
			{
				declaration = true;
				header = false;
				rval = (i + 1);
			}
			else if(_Is(i, "BEGIN"))
			{
				declaration = false;
				header = false;
				rval = (i + 1);
			}
			else if(_IsAny(i, "IS", "AS") && ((header && (!trigger)) || _IsAny(rval, "PROCEDURE", "FUNCTION", "MEMBER", "STATIC", "CONSTRUCTOR")))
			{
				declaration = true;
				header = false;
				rval = (i + 1);
			}
			else if(header) { continue; }
			else if((_Tokens[i].Kind == SqlTokenKind.DELIMITER) || _IsOp(i, ">>")) { rval = (i + 1); }
			else if(_Is(i, "THEN") && _IsAny(rval, "IF", "ELSIF", "WHEN", "CASE")) { rval = (i + 1); }
			else if(_Is(i, "LOOP") && ((i == rval) || _IsAny(rval, "FOR", "WHILE"))) { rval = (i + 1); }
			else if(_IsAny(i, "ELSE", "EXCEPTION") && (i == rval) && (!declaration)) { rval = (i + 1); }
		}
		return (header ? _NONE : rval);
	}


	/// <summary>Gets the records of a procedural block whose columns are known: variables that are declared with
	///          <c>%ROWTYPE</c> and the records of loops over queries (<c>FOR r IN (SELECT …)</c>).</summary>
	/// <returns>Returns the records as table references.</returns>
	private List<SqlTableReference> _GetBlockTables()
	{
		List<SqlTableReference> rval = [];
		if(!_IsBlock()) { return rval; }

		for(int i = 0; i < _Tokens.Count; i++)
		{
			if(_Is(i, "FOR") && _IsName(i + 1) && _Is(i + 2, "IN") && _IsOp(i + 3, "(") && _IsQuery(i + 3))
			{
				List<SqlTableReference> stars = [];
				List<string> columns = _GetSelectColumns(i + 3, stars);
				string name = _Name(i + 1);

				rval.Add(new([name], name, SqlTableSource.SUBQUERY, _Tokens[i + 1].Start, columns, stars));
			}
			else if(_IsOp(i, "%") && _Is(i + 1, "ROWTYPE"))
			{
				int j = (i - 1);
				while(_IsName(j) && _IsOp(j - 1, ".") && _IsName(j - 2)) { j -= 2; }
				if(!(_IsName(j) && _IsName(j - 1))) { continue; }

				_ReadName(j, out List<string> parts);
				rval.Add(new(parts, _Name(j - 1), SqlTableSource.TABLE, _Tokens[j].Start));
			}
		}
		return rval;
	}


	/// <summary>Determines what is expected in a procedural block.</summary>
	/// <param name="k">Index where the word (or its qualifier) is in the token list.</param>
	/// <param name="group">Index of the opening parenthesis of the level, <see cref="_NONE"/> for the top level.</param>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="p2">Index of the token before the previous one.</param>
	/// <returns>Returns TRUE if the position has been analyzed, FALSE if the usual analysis applies, for example in the SQL
	///          statements of the block.</returns>
	private bool _AnalyzeBlock(int k, int group, int p1, int p2)
	{
		if(!_IsBlock()) { return false; }

		int s = _GetBlockStatementStart(k, out bool declaration);
		if(s == _NONE) { return _AnalyzeUnitHead(k, group, p1, p2); }

		if(_IsOp(p1, "%"))
		{
			_AddKeywords(declaration ? ["TYPE", "ROWTYPE"] : ["FOUND", "NOTFOUND", "ROWCOUNT", "ISOPEN", "BULK_ROWCOUNT", "TYPE", "ROWTYPE"]);
			return true;
		}

		// SQL statements and dynamic SQL

		int c = _FindClause(k, group, out int _);
		if((c != _NONE) && (c >= s) && _Is(s, "EXECUTE") && _IsAny(c, "INTO", "USING"))
		{
			if(_Is(c, "INTO")) { _Context.Kinds = SqlCompletionKinds.ALIASES; }
			else { _AnalyzeBodyExpression(_IsOperandEnd(p1, p2), group); }
			return true;
		}
		if((c != _NONE) && (c >= s) && (!_IsAny(c, "BEGIN", "END"))) { return false; }

		bool operand = _IsOperandEnd(p1, p2);

		// parentheses

		if(group != _NONE)
		{
			if(_IsQuery(group)) { return false; }
			if(declaration && _IsAny(s, "PROCEDURE", "FUNCTION") && (_Open[group] == _NONE)) { return _AnalyzeSignature(s, k, group, p1, p2); }
			if((p1 == _NONE) && _AnalyzeGroupStart(k, group)) { return true; }

			_AnalyzeBodyExpression(operand, group);
			return true;
		}

		// start of a statement

		if(s >= k)
		{
			if(declaration) { _AddKeywords(_DeclarationStart); }
			else
			{
				_AddKeywords(_BlockStatements, _Language.CompoundStatementKeywords);
				_Context.Kinds |= (SqlCompletionKinds.PROCEDURES | SqlCompletionKinds.ALIASES);
				if(_Context.Qualifier.Count > 0) { _Context.Kinds |= SqlCompletionKinds.FUNCTIONS; }
			}
			return true;
		}

		bool assigned = false;
		for(int i = s; i < k; i = _Next(i))
		{
			if(_IsOp(i, ":=") || (declaration && _Is(i, "DEFAULT"))) { assigned = true; }
		}

		if(declaration)
		{
			if(assigned)
			{
				_AnalyzeBodyExpression(operand, group);
				return true;
			}
			_AnalyzeDeclaration(s, k, group, p1, p2, operand);
			return true;
		}

		// statements of the body

		switch(_Upper[s])
		{
			case "IF":
			case "ELSIF":
			case "WHEN":
				_AnalyzeBodyExpression(operand, group, ["THEN"]);
				if((p1 == s) && _Is(s, "WHEN")) { _AddKeywords(["OTHERS"]); }
				return true;
			case "WHILE":
				_AnalyzeBodyExpression(operand, group, ["LOOP"]);
				return true;
			case "CASE":
				_AnalyzeBodyExpression(operand, group, ["WHEN"]);
				return true;
			case "RETURN":
				_AnalyzeBodyExpression(operand, group);
				return true;
			case "EXIT":
			case "CONTINUE":
				if(p1 == s) { _AddKeywords(["WHEN"]); }
				else if(_Is(s + 1, "WHEN") || _Is(s + 2, "WHEN")) { _AnalyzeBodyExpression(operand, group); }
				return true;
			case "FOR":
			case "FORALL":
				_AnalyzeLoop(s, k, group, p1, operand);
				return true;
			case "OPEN":
				if(p1 == s + 1) { _AddKeywords(["FOR"]); }
				return true;
			case "FETCH":
				if(p1 == s + 1) { _AddKeywords(["INTO", "BULK COLLECT INTO"]); }
				return true;
			case "EXECUTE":
				if(p1 == s) { _AddKeywords(["IMMEDIATE"]); }
				else if(_Is(p1, "IMMEDIATE")) { _AnalyzeBodyExpression(false, group); }
				else if(operand) { _AddKeywords(["INTO", "BULK COLLECT INTO", "USING"]); }
				return true;
			case "END":
				if(p1 == s) { _AddKeywords(["IF", "LOOP", "CASE"]); }
				return true;
		}

		if(assigned) { _AnalyzeBodyExpression(operand, group); }
		return true;
	}


	/// <summary>Determines what is expected in a declaration of a procedural block.</summary>
	/// <param name="s">Index of the first token of the declaration.</param>
	/// <param name="k">Index where the word (or its qualifier) is in the token list.</param>
	/// <param name="group">Index of the opening parenthesis of the level, <see cref="_NONE"/> for the top level.</param>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="p2">Index of the token before the previous one.</param>
	/// <param name="operand">Determines if the previous token ends an operand.</param>
	private void _AnalyzeDeclaration(int s, int k, int group, int p1, int p2, bool operand)
	{
		switch(_Upper[s])
		{
			case "CURSOR":
				if((p1 == s + 1) || (_IsGroup(p1) && (p2 == s + 1))) { _AddKeywords(["IS"]); }
				else if(_Is(p1, "IS")) { _AddKeywords(["SELECT", "WITH"]); }
				return;
			case "TYPE":
			case "SUBTYPE":
				if(p1 == s + 1) { _AddKeywords(["IS"]); }
				else if(_Is(p1, "IS") && _Is(s, "TYPE")) { _AddKeywords(["TABLE OF", "RECORD", "REF CURSOR", "VARRAY"]); }
				else if(_Is(p1, "IS") || _Is(p1, "OF")) { _SetTypeExpected(); }
				else if(operand && _Is(s, "TYPE") && _InStatement(s, k, "OF")) { _AddKeywords(["INDEX BY", "NOT NULL"]); }
				return;
			case "PRAGMA":
				if(p1 == s) { _AddKeywords(["AUTONOMOUS_TRANSACTION", "EXCEPTION_INIT", "SERIALLY_REUSABLE", "UDF"]); }
				return;
			case "PROCEDURE":
			case "FUNCTION":
				_AnalyzeSignature(s, k, group, p1, p2);
				return;
			case "BEGIN":
			case "END":
				return;
		}

		if(!_IsName(s)) { return; }
		if((p1 == s) || (_Is(p1, "CONSTANT") && (p2 == s)))
		{
			_SetTypeExpected();
			if(p1 == s) { _AddKeywords(["CONSTANT", "EXCEPTION"]); }
			return;
		}
		if(operand && (!_Is(p1, "EXCEPTION"))) { _AddKeywords(["NOT NULL", "DEFAULT"]); }
	}


	/// <summary>Determines what is expected in a FOR or FORALL loop of a procedural block.</summary>
	/// <param name="s">Index of the FOR keyword.</param>
	/// <param name="k">Index where the word (or its qualifier) is in the token list.</param>
	/// <param name="group">Index of the opening parenthesis of the level, <see cref="_NONE"/> for the top level.</param>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="operand">Determines if the previous token ends an operand.</param>
	private void _AnalyzeLoop(int s, int k, int group, int p1, bool operand)
	{
		if(!_InStatement(s, k, "IN"))
		{
			if(p1 == s + 1) { _AddKeywords(["IN", "IN REVERSE"]); }
			return;
		}
		if(_Is(p1, "IN"))
		{
			_AnalyzeBodyExpression(false, group);
			_AddKeywords(["REVERSE"]);
			return;
		}
		if(operand && _Is(s, "FOR")) { _AddKeywords(["LOOP"]); }
		else if(operand) { _AddKeywords(["INSERT INTO", "UPDATE", "DELETE FROM", "MERGE INTO", "EXECUTE IMMEDIATE"]); }
		else { _AnalyzeBodyExpression(false, group); }
	}


	/// <summary>Determines what is expected in the head of a procedure or a function that is created.</summary>
	/// <param name="k">Index where the word (or its qualifier) is in the token list.</param>
	/// <param name="group">Index of the opening parenthesis of the level, <see cref="_NONE"/> for the top level.</param>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="p2">Index of the token before the previous one.</param>
	/// <returns>Returns TRUE if the position has been analyzed, FALSE if the usual analysis of CREATE applies.</returns>
	private bool _AnalyzeUnitHead(int k, int group, int p1, int p2)
	{
		if(_InTrigger(0)) { return false; }

		for(int i = 1; (i < _Tokens.Count) && (i < 6); i++)
		{
			if(_IsAny(i, "PROCEDURE", "FUNCTION")) { return _AnalyzeSignature(i, k, group, p1, p2); }
			if(!_IsAny(i, "OR", "REPLACE", "EDITIONABLE", "NONEDITIONABLE")) { return false; }
		}
		return false;
	}


	/// <summary>Determines what is expected in the signature of a procedure or a function: its parameters and its return
	///          type.</summary>
	/// <param name="unit">Index of the PROCEDURE or FUNCTION keyword.</param>
	/// <param name="k">Index where the word (or its qualifier) is in the token list.</param>
	/// <param name="group">Index of the opening parenthesis of the level, <see cref="_NONE"/> for the top level.</param>
	/// <param name="p1">Index of the previous token.</param>
	/// <param name="p2">Index of the token before the previous one.</param>
	/// <returns>Returns TRUE if the position has been analyzed, FALSE if the name of the unit is expected.</returns>
	private bool _AnalyzeSignature(int unit, int k, int group, int p1, int p2)
	{
		int after = _ReadName(unit + 1, out List<string> parts);
		if((parts.Count == 0) || (k <= unit + 1)) { return false; }

		bool function = _Is(unit, "FUNCTION");
		bool operand = _IsOperandEnd(p1, p2);

		if(group != _NONE)
		{
			if((group != after) || (_Open[group] != _NONE))
			{
				_AnalyzeBodyExpression(operand, group);
				return true;
			}
			if((p1 == _NONE) || _IsOp(p1, ",")) { return true; }

			int start = p1;
			while((_Previous(start, group) != _NONE) && (!_IsOp(_Previous(start, group), ","))) { start = _Previous(start, group); }
			for(int i = start; i < k; i = _Next(i))
			{
				if(_IsOp(i, ":=") || _Is(i, "DEFAULT"))
				{
					_AnalyzeBodyExpression(operand, group);
					return true;
				}
			}

			if(_IsName(p1) && (p1 == start))
			{
				_SetTypeExpected();
				_AddKeywords(["IN", "OUT", "IN OUT"]);
			}
			else if(_IsAny(p1, "IN", "OUT", "NOCOPY"))
			{
				_SetTypeExpected();
				if(_Is(p1, "IN")) { _AddKeywords(["OUT"]); }
				else if(_Is(p1, "OUT")) { _AddKeywords(["NOCOPY"]); }
			}
			else if(operand) { _AddKeywords(["DEFAULT"]); }
			return true;
		}

		if(_Is(p1, "RETURN"))
		{
			_SetTypeExpected();
			return true;
		}
		if((p1 == after - 1) || (_IsGroup(p1) && (p1 == after)))
		{
			_AddKeywords(function ? ["RETURN"] : ["IS", "AS", "AUTHID CURRENT_USER", "AUTHID DEFINER"]);
			return true;
		}
		if(function && operand && _InStatement(unit, k, "RETURN"))
		{
			_AddKeywords(["IS", "AS", "DETERMINISTIC", "PIPELINED", "RESULT_CACHE", "PARALLEL_ENABLE", "AUTHID CURRENT_USER", "AUTHID DEFINER"]);
		}
		return true;
	}


	/// <summary>Sets a context where a data type is expected in a procedural block: data types and the tables and views whose
	///          columns or rows are types with <c>%TYPE</c> and <c>%ROWTYPE</c>.</summary>
	private void _SetTypeExpected()
	{
		_Context.Kinds |= (SqlCompletionKinds.DATA_TYPES | SqlCompletionKinds.TABLES | SqlCompletionKinds.VIEWS | SqlCompletionKinds.SCHEMAS);
		if(_Context.Qualifier.Count > 0) { _Context.Kinds |= SqlCompletionKinds.COLUMNS; }
	}


	/// <summary>Returns if a statement contains a keyword at the top level before a position.</summary>
	/// <param name="s">Index of the first token of the statement.</param>
	/// <param name="k">Index of the position.</param>
	/// <param name="keyword">Keyword.</param>
	/// <returns>Returns TRUE if the keyword is in the statement, otherwise returns FALSE.</returns>
	private bool _InStatement(int s, int k, string keyword)
	{
		for(int i = s; i < k; i = _Next(i))
		{
			if(_Is(i, keyword)) { return true; }
		}
		return false;
	}
}
