namespace Robbiblubber.Data.Databases.SqlServer;

using System.Globalization;

using Robbiblubber.Localization;



/// <summary>This class provides the methods that the object editors share, such as <see cref="SqlServerSequenceDefinition"/>.</summary>
/// <remarks><para>The definitions of objects in another database than the database of the connection start their statements with
///          <c>USE</c> (<see cref="GetUseStatement"/>), so the script of the changes also works when it is copied to the editor.
///          <see cref="ExecuteAsync"/> runs each statement in the database of the object.</para></remarks>
public static class SqlServerDefinitions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Most characters of a name.</summary>
	public const int MAX_NAME_LENGTH = 128;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog of SQL Server.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <returns>Returns the catalog.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no SQL Server catalog.</exception>
	internal static SqlServerCatalog _Catalog(ICatalog catalog)
	{
		return ((catalog as SqlServerCatalog) ?? throw new ArgumentException("The catalog is no SQL Server catalog.", nameof(catalog)));
	}


	/// <summary>Gets a localized error text.</summary>
	/// <param name="prefix">Prefix of the key, for example <c>sequence</c>; the text is looked up with
	///                      <c>sqlserver:&lt;prefix&gt;.error.&lt;key&gt;</c>.</param>
	/// <param name="key">Key.</param>
	/// <param name="text">Default text.</param>
	/// <param name="variables">Variables of the text.</param>
	/// <returns>Returns the text.</returns>
	internal static string _Error(string prefix, string key, string text, params (string Name, object? Value)[] variables)
	{
		return ("sqlserver:" + prefix + ".error." + key).LookUp(text, variables);
	}


	/// <summary>Gets if a name is a valid name of a new object: not empty, without surrounding blanks and at most
	///          <see cref="MAX_NAME_LENGTH"/> characters.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns TRUE if the name can be used, otherwise returns FALSE.</returns>
	internal static bool _IsValidName(string? name)
	{
		return ((!string.IsNullOrWhiteSpace(name)) && (name.Trim() == name) && (name.Length <= MAX_NAME_LENGTH));
	}


	/// <summary>Formats a number for SQL.</summary>
	/// <param name="value">Number.</param>
	/// <returns>Returns the number.</returns>
	internal static string _Number(decimal value)
	{
		return value.ToString(CultureInfo.InvariantCulture);
	}


	/// <summary>Reads a number.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the number, NULL for NULL.</returns>
	internal static decimal? _Decimal(object? value)
	{
		return ((value is null or DBNull) ? null : Convert.ToDecimal(value, CultureInfo.InvariantCulture));
	}


	/// <summary>Removes the parentheses that SQL Server puts around stored expressions, such as defaults and the conditions of
	///          CHECK constraints.</summary>
	/// <param name="expression">Expression, for example <c>((0))</c> or <c>([a]&gt;(0))</c>.</param>
	/// <returns>Returns the expression without the parentheses around all of it, for example <c>0</c> or <c>[a]&gt;(0)</c>; NULL for
	///          NULL or an empty text.</returns>
	internal static string? _Unwrap(string? expression)
	{
		string? rval = expression?.Trim();
		while(!string.IsNullOrEmpty(rval) && rval.StartsWith('(') && rval.EndsWith(')'))
		{
			int depth = 0;
			bool quoted = false, whole = true;
			for(int i = 0; i < rval.Length; i++)
			{
				char c = rval[i];
				if(c == '\'') { quoted = (!quoted); }
				else if(quoted) { continue; }
				else if(c == '(') { depth++; }
				else if((c == ')') && (--depth == 0) && (i < (rval.Length - 1))) { whole = false; break; }
			}
			if(!whole) { break; }
			rval = rval[1..^1].Trim();
		}
		return (string.IsNullOrEmpty(rval) ? null : rval);
	}


	/// <summary>Adds the <c>USE</c> statement of a database in front of statements.</summary>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="statements">Statements.</param>
	/// <returns>Returns the statements; empty if there are none.</returns>
	internal static IReadOnlyList<string> _InDatabase(string? database, List<string> statements)
	{
		if((database is not null) && (statements.Count > 0)) { statements.Insert(0, GetUseStatement(database)); }
		return statements;
	}


	/// <summary>Gets the first word of a statement in upper case, after comments.</summary>
	/// <param name="tokens">Tokens of the statement, without white space and comments.</param>
	/// <param name="text">Text.</param>
	/// <param name="index">Index of the token.</param>
	/// <returns>Returns the word in upper case, empty if there is no such token.</returns>
	internal static string _Word(IReadOnlyList<SqlToken> tokens, string text, int index)
	{
		return ((index < tokens.Count) ? tokens[index].GetText(text).ToUpperInvariant() : string.Empty);
	}


	/// <summary>Gets the tokens of a text without white space and comments.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the tokens.</returns>
	internal static List<SqlToken> _Tokens(string text)
	{
		return SqlServerLanguage.Instance.Tokenize(text).Where(m => m.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)).ToList();
	}


	/// <summary>Reads a name of one or two parts from the tokens, for example <c>[dbo].Kunden</c>.</summary>
	/// <param name="tokens">Tokens without white space and comments.</param>
	/// <param name="text">Text.</param>
	/// <param name="index">Index of the first token; afterwards the index of the token after the name.</param>
	/// <returns>Returns the schema (NULL if the name has none) and the name, NULL if there is no name.</returns>
	internal static (string? Schema, string Name)? _ReadName(IReadOnlyList<SqlToken> tokens, string text, ref int index)
	{
		List<string> parts = [];
		while(index < tokens.Count)
		{
			SqlToken t = tokens[index];
			if(t.Kind is not (SqlTokenKind.IDENTIFIER or SqlTokenKind.QUOTED_IDENTIFIER or SqlTokenKind.KEYWORD)) { break; }
			parts.Add(SqlServerCatalog._Split(t.GetText(text))[0]);
			index++;
			if((index < tokens.Count) && (tokens[index].GetText(text) == ".")) { index++; }
			else { break; }
		}
		return parts.Count switch
		{
			1 => (null, parts[0]),
			2 => (parts[0], parts[1]),
			_ => null
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement that switches to a database.</summary>
	/// <param name="database">Database.</param>
	/// <returns>Returns the statement, for example <c>USE Lager</c>.</returns>
	public static string GetUseStatement(string database)
	{
		ArgumentException.ThrowIfNullOrWhiteSpace(database);
		return ("USE " + SqlServerCatalog._Quote(database));
	}


	/// <summary>Executes the statements of a definition in a database, one by one in one transaction.</summary>
	/// <param name="catalog">Catalog of a SQL Server connection.</param>
	/// <param name="database">Database, NULL for the database of the connection.</param>
	/// <param name="statements">Statements; a leading <c>USE</c> of the database does nothing.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statements have been executed.</returns>
	/// <remarks>Each statement runs on its own, so <c>CREATE VIEW</c>, <c>CREATE PROCEDURE</c> and <c>CREATE TRIGGER</c> start
	///          their batch. If a statement fails, the transaction is rolled back, so the statements before it are undone too.</remarks>
	public static Task ExecuteAsync(ICatalog catalog, string? database, IReadOnlyList<string> statements, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(statements);
		SqlServerCatalog c = _Catalog(catalog);
		List<string> list = statements.ToList();
		if((database is not null) && (list.Count > 0) && string.Equals(list[0], GetUseStatement(database), StringComparison.OrdinalIgnoreCase)) { list.RemoveAt(0); }
		return c._ExecuteInTransactionAsync(database, list, cancellationToken);
	}
}
