namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface describe the SQL language of a DBMS: tokens, statements, quoting and literals.</summary>
/// <remarks><para>A language is stateless and thread-safe; usually one instance is shared by all providers of a type (see
///          <see cref="DbProviderDescriptor.Language"/>). A connection uses <see cref="IDbProvider.Language"/>, which can differ
///          for providers that do not know the DBMS beforehand. It works without a connection, so the editor can use it before
///          connecting.</para>
///          <para>Methods that analyze text never throw on incomplete or invalid SQL; unknown parts become
///          <see cref="SqlTokenKind.UNKNOWN"/> tokens.</para>
///          <para>Implementations derive from <see cref="SqlLanguageBase"/>.</para></remarks>
public interface ISqlLanguage
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key of the language, usually the provider key, for example <c>sqlite</c>.</summary>
	public string Key { get; }


	/// <summary>Gets the keywords of the language.</summary>
	/// <remarks>The set compares case-insensitively.</remarks>
	public IReadOnlySet<string> Keywords { get; }


	/// <summary>Gets the names of the data types of the language, for example <c>INTEGER</c> or <c>VARCHAR</c>.</summary>
	/// <remarks>The set compares case-insensitively. Names can also be keywords.</remarks>
	public IReadOnlySet<string> DataTypes { get; }


	/// <summary>Gets the names of the built-in functions of the language, for example <c>substr</c> or <c>count</c>.</summary>
	/// <remarks>The set compares case-insensitively. Functions of the database (user-defined functions, procedures, packages) are
	///          not included; they are part of the catalog.</remarks>
	public IReadOnlySet<string> Functions { get; }


	/// <summary>Gets the prefix of client commands, for example <c>/</c> in <c>/transactions on</c>.</summary>
	public string ClientCommandPrefix { get; }


	/// <summary>Gets the prefixes that may refer to bind variables, for example <c>":@$"</c>.</summary>
	/// <remarks>Prefixes that denote variables of the server (for example <c>@</c> in T-SQL) are not allowed.</remarks>
	public string BindPrefixes { get; }


	/// <summary>Gets the prefixes that refer to bind variables unless the user chooses others; a subset of
	///          <see cref="BindPrefixes"/>.</summary>
	public string DefaultBindPrefixes { get; }


	/// <summary>Gets if a DDL statement commits the open transaction implicitly, as in Oracle or MySQL; FALSE if DDL statements
	///          are part of the transaction, as in SQLite or PostgreSQL.</summary>
	public bool DdlCommitsTransaction { get; }


	/// <summary>Gets if <c>INSERT</c>, <c>UPDATE</c> and <c>DELETE</c> statements support a <c>RETURNING</c> clause that returns the
	///          written rows.</summary>
	public bool SupportsReturning { get; }


	/// <summary>Gets if the DBMS supports transactions.</summary>
	/// <remarks><para>If it does not, every statement takes effect immediately. The interpreter stays in
	///          <see cref="SqlTransactionMode.AUTO_COMMIT"/> and refuses <see cref="SqlTransactionMode.MANUAL"/> and transaction
	///          control statements with a <see cref="NotSupportedException"/>; changes of edited results and bulk inserts are
	///          executed without a transaction, and <see cref="CatalogBase.ExecuteScriptAsync"/> executes statement by
	///          statement.</para>
	///          <para>The default implementation returns TRUE.</para></remarks>
	public bool SupportsTransactions
	{
		get { return true; }
	}


	/// <summary>Gets the keywords that start a statement, which auto completion offers at the start of a statement.</summary>
	/// <remarks><para>An entry can have several words, for example <c>INSERT INTO</c> or <c>START TRANSACTION</c>; entries with words
	///          that are not in <see cref="Keywords"/> or <see cref="DataTypes"/> are not offered.</para>
	///          <para>The default implementation returns the statements of SQLite and the common ones of ANSI SQL.</para></remarks>
	public IReadOnlyList<string> StatementKeywords
	{
		get { return SqlLanguageBase._DefaultStatementKeywords; }
	}


	/// <summary>Gets the keywords that start a statement in the compound statement of a trigger body, besides <c>SELECT</c>,
	///          <c>INSERT</c>, <c>UPDATE</c> and <c>DELETE</c>, for example <c>SET</c>, <c>IF</c> and <c>DECLARE</c>.</summary>
	/// <remarks><para>If the list is not empty, auto completion understands the compound statements of trigger bodies: it treats
	///          the conditions after <c>IF</c>, <c>ELSEIF</c>, <c>WHILE</c> and <c>UNTIL</c> and the values of <c>SET</c> as
	///          expressions, and statements may follow <c>FOR EACH ROW</c>, <c>THEN</c>, <c>ELSE</c>, <c>DO</c>,
	///          <c>LOOP</c> and <c>REPEAT</c>.</para>
	///          <para>The default implementation returns an empty list.</para></remarks>
	public IReadOnlyList<string> CompoundStatementKeywords
	{
		get { return []; }
	}


	/// <summary>Gets the dialect for the auto completion: the clauses, the kinds of objects of DDL statements and features such as
	///          hierarchical queries and procedural blocks.</summary>
	/// <remarks>The default implementation returns <see cref="SqlCompletionDialect.Default"/>.</remarks>
	public SqlCompletionDialect CompletionDialect
	{
		get { return SqlCompletionDialect.Default; }
	}


	/// <summary>Gets if functions are also called as methods of objects, after a dot, as in JavaScript
	///          (<c>db.people.find()</c>).</summary>
	/// <remarks><para>If TRUE, the SQL editor colors a call after a dot as a function if its name is one of the
	///          <see cref="Functions"/>, and shows the signatures of such calls (<see cref="GetSignatures"/>). Otherwise names
	///          after a dot are parts of qualified names and are not colored.</para>
	///          <para>The default implementation returns FALSE.</para></remarks>
	public bool HasMethodCalls
	{
		get { return false; }
	}


	/// <summary>Gets the label of the filter of the table editor, with an access key (<c>&amp;</c>); NULL for the label of rqoon
	///          (<c>Filter:</c>).</summary>
	/// <remarks>The default implementation returns NULL.</remarks>
	public string? TableFilterLabel
	{
		get { return null; }
	}


	/// <summary>Gets the label of the order of the table editor, with an access key (<c>&amp;</c>); NULL for the label of rqoon
	///          (<c>Order by:</c>).</summary>
	/// <remarks>Languages without <c>ORDER BY</c> return a label of their own, for example <c>Sort:</c> in MongoDB. The default
	///          implementation returns NULL.</remarks>
	public string? TableOrderLabel
	{
		get { return null; }
	}


	/// <summary>Gets the hint for the filter of the table editor, which the language takes in
	///          <see cref="ISqlInterpreter.GetTableQueryAsync"/>; NULL for the hint of SQL (a condition of the <c>WHERE</c>
	///          clause).</summary>
	/// <remarks>Languages whose filters are no SQL conditions return a hint of their own, for example a query document in
	///          MongoDB. The default implementation returns NULL.</remarks>
	public string? TableFilterHint
	{
		get { return null; }
	}


	/// <summary>Gets the hint for the order of the table editor, which the language takes in
	///          <see cref="ISqlInterpreter.GetTableQueryAsync"/>; NULL for the hint of SQL (the expressions of the
	///          <c>ORDER BY</c> clause).</summary>
	/// <remarks>A click on a column header always gives the quoted name of the column, followed by <c>DESC</c> for a descending
	///          order; the language has to accept that. The default implementation returns NULL.</remarks>
	public string? TableOrderHint
	{
		get { return null; }
	}


	/// <summary>Gets the name of the statements of the language for titles, for example the page with the statements of an object
	///          editor; NULL for <c>SQL</c>.</summary>
	/// <remarks>Languages that are no SQL return a name of their own, for example <c>Shell</c> for MongoDB. The default
	///          implementation returns NULL.</remarks>
	public string? StatementsTitle
	{
		get { return null; }
	}


	/// <summary>Gets the prefix of a line comment, for example in front of a note instead of statements.</summary>
	/// <remarks>The default implementation returns <c>--</c>, the line comment of SQL.</remarks>
	public string LineCommentPrefix
	{
		get { return "--"; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the signatures of a built-in function.</summary>
	/// <param name="name">Function name; the comparison ignores the case.</param>
	/// <returns>Returns the signatures, overloads with fewer parameters first; an empty list if the function is unknown.</returns>
	public IReadOnlyList<SqlFunctionSignature> GetSignatures(string name);


	/// <summary>Splits a text into tokens.</summary>
	/// <remarks>The tokens cover the whole text without gaps. They are produced lazily, so highlighting can stop early.</remarks>
	/// <param name="text">Text.</param>
	/// <returns>Returns the tokens in their order.</returns>
	public IEnumerable<SqlToken> Tokenize(string text);


	/// <summary>Splits a text into tokens, starting at a position.</summary>
	/// <remarks><para>The tokens cover the text from the position to the end without gaps. The position has to be the start of a
	///          token of the whole text, for example the start of a token returned by <see cref="Tokenize(string)"/> earlier; then
	///          the tokens are the same as those of the whole text from this position on.</para>
	///          <para>A token depends only on the text from its start to at most <see cref="SqlLanguageBase.TOKEN_LOOKAHEAD"/>
	///          characters after its end. <see cref="SqlDocument"/> relies on this to tokenize changed text incrementally.</para></remarks>
	/// <param name="text">Text.</param>
	/// <param name="start">Position of the first token.</param>
	/// <returns>Returns the tokens in their order.</returns>
	/// <exception cref="ArgumentOutOfRangeException">Thrown when the position is outside the text.</exception>
	public IEnumerable<SqlToken> Tokenize(string text, int start);


	/// <summary>Splits a script into statements.</summary>
	/// <remarks>Delimiters inside strings, comments and blocks (for example <c>BEGIN … END</c> in an SQLite trigger) do not split.
	///          Empty statements are skipped.</remarks>
	/// <param name="script">Script.</param>
	/// <returns>Returns the statements in their order.</returns>
	public IReadOnlyList<SqlStatement> Split(string script);


	/// <summary>Gets the statement at a position of a script, for example at the cursor.</summary>
	/// <remarks>A position between two statements belongs to the preceding statement.</remarks>
	/// <param name="script">Script.</param>
	/// <param name="position">Position.</param>
	/// <returns>Returns the statement, NULL if there is no statement at the position.</returns>
	public SqlStatement? GetStatementAt(string script, int position);


	/// <summary>Quotes an identifier if necessary.</summary>
	/// <remarks>Identifiers that are valid without quotes and are not keywords are returned unchanged.</remarks>
	/// <param name="name">Name.</param>
	/// <returns>Returns the identifier as it is written in SQL, for example <c>customers</c> or <c>"Order Items"</c>.</returns>
	public string QuoteIdentifier(string name);


	/// <summary>Quotes a name that a script defines, for example an alias or a common table expression, if necessary.</summary>
	/// <remarks><para>Unlike <see cref="QuoteIdentifier"/>, a name whose letters all have the same case is not quoted only
	///          because of its case: in Oracle, which folds unquoted names to upper case, the alias <c>e</c> of
	///          <c>FROM emp e</c> stays <c>e</c>, while <see cref="QuoteIdentifier"/> returns <c>"e"</c>, which names another
	///          alias. Names with mixed case are quoted as by <see cref="QuoteIdentifier"/>, since they are usually written with
	///          quotes.</para>
	///          <para>The auto completion uses this method for the aliases, common table expressions and columns of subqueries of
	///          the script.</para></remarks>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name as it is written in SQL.</returns>
	public string QuoteScriptName(string name)
	{
		ArgumentNullException.ThrowIfNull(name);
		if(name.Any(char.IsUpper) && name.Any(char.IsLower)) { return QuoteIdentifier(name); }

		string upper = name.ToUpperInvariant(), lower = name.ToLowerInvariant();
		return (((QuoteIdentifier(upper) == upper) || (QuoteIdentifier(lower) == lower)) ? name : QuoteIdentifier(name));
	}


	/// <summary>Quotes a qualified name.</summary>
	/// <param name="parts">Name parts, for example schema and table.</param>
	/// <returns>Returns the qualified name as it is written in SQL, for example <c>main."Order Items"</c>.</returns>
	public string QuoteQualifiedName(params string[] parts);


	/// <summary>Formats a value as an SQL literal.</summary>
	/// <remarks>Used for SQL previews and exports; statements that are executed use parameters.</remarks>
	/// <param name="value">Value, NULL or <see cref="DBNull"/> for <c>NULL</c>.</param>
	/// <returns>Returns the literal, for example <c>'O''Brien'</c>, <c>X'0A1B'</c>, <c>1.5</c> or <c>NULL</c>.</returns>
	/// <exception cref="NotSupportedException">Thrown when the value type cannot be written as a literal.</exception>
	public string FormatLiteral(object? value);


	/// <summary>Finds the references to bind variables in a text.</summary>
	/// <remarks>References are parameter tokens with one of the prefixes, followed by a name, for example <c>:id</c>; parameters
	///          in strings and comments are not references.</remarks>
	/// <param name="text">Text, for example a statement.</param>
	/// <param name="prefixes">Prefixes that refer to bind variables.</param>
	/// <returns>Returns the references in their order.</returns>
	public IReadOnlyList<SqlBindReference> GetBindReferences(string text, string prefixes);


	/// <summary>Gets a query that returns the value of an expression in one row, for example <c>SELECT 1 + 1</c>.</summary>
	/// <remarks>Several expressions separated by commas return several columns.</remarks>
	/// <param name="expression">Expression.</param>
	/// <returns>Returns the query.</returns>
	public string GetExpressionQuery(string expression);


	/// <summary>Gets the statement that creates a savepoint.</summary>
	/// <param name="name">Name of the savepoint, a valid unquoted identifier.</param>
	/// <returns>Returns the statement, for example <c>SAVEPOINT name</c>, NULL if the DBMS has no savepoints.</returns>
	public string? GetSavepointStatement(string name);


	/// <summary>Gets the statement that rolls back to a savepoint.</summary>
	/// <param name="name">Name of the savepoint.</param>
	/// <returns>Returns the statement, for example <c>ROLLBACK TO SAVEPOINT name</c>, NULL if the DBMS has no savepoints.</returns>
	public string? GetRollbackToSavepointStatement(string name);


	/// <summary>Gets the statement that releases a savepoint.</summary>
	/// <param name="name">Name of the savepoint.</param>
	/// <returns>Returns the statement, for example <c>RELEASE SAVEPOINT name</c>, NULL if savepoints need not be released.</returns>
	public string? GetReleaseSavepointStatement(string name);


	/// <summary>Determines if the values of a column can be compared with <c>=</c> in the <c>WHERE</c> clause of an edit statement,
	///          to check that the row has not been changed since it has been read.</summary>
	/// <remarks>Columns of binary and floating point types are not compared; DBMS also exclude types without an equality operator,
	///          for example <c>json</c> in PostgreSQL.</remarks>
	/// <param name="column">Column.</param>
	/// <returns>Returns TRUE if the values can be compared, otherwise returns FALSE.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the column is NULL.</exception>
	public bool IsComparable(SqlColumn column);


	/// <summary>Converts an input text to a value for a column, for example when a cell is edited.</summary>
	/// <remarks>Numbers are read in the culture of the format provider and, failing that, in the invariant culture; dates in ISO
	///          format; binary values as hexadecimal digits with or without <c>0x</c>. An empty text is an empty string for text
	///          columns; NULL is not entered as text.</remarks>
	/// <param name="text">Text.</param>
	/// <param name="column">Column.</param>
	/// <param name="provider">Format provider, NULL for the current culture.</param>
	/// <returns>Returns the value.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the text or the column is NULL.</exception>
	/// <exception cref="FormatException">Thrown when the text is no value of the column type.</exception>
	public object? ParseValue(string text, SqlColumn column, IFormatProvider? provider = null);
}
