namespace Robbiblubber.Data.Databases;

using System.Runtime.CompilerServices;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class implements the client command <c>/set</c>.</summary>
/// <remarks><para>Without argument, the command lists the bind variables. <c>/set name = expression</c> sets a variable to the value
///          of an SQL expression, <c>/set (a, b) = SELECT …</c> sets several variables to the columns of a query. The database
///          evaluates the expression (see <see cref="ISqlLanguage.GetExpressionQuery"/>), so the value has the type the
///          database returns; the expression can refer to other bind variables.</para>
///          <para>With <c>=</c>, the query has to return exactly one row. With <c>?=</c>, no row sets the variables to NULL and
///          further rows are ignored. Names may be written with a bind prefix, for example <c>:id</c>.</para></remarks>
internal sealed class _SetCommand: ISqlClientCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="prefix">Client command prefix.</param>
	public _SetCommand(string prefix)
	{
		Syntax = prefix + "set [name|(name, …) [?]= expression|query]";
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a <c>/set</c> statement.</summary>
	/// <param name="language">Language.</param>
	/// <param name="text">Statement text, with the client command prefix.</param>
	/// <param name="names">Receives the names of the variables, without prefix; empty if the statement has no arguments.</param>
	/// <param name="optional">Receives TRUE for <c>?=</c>, FALSE for <c>=</c>.</param>
	/// <param name="expression">Receives the expression or query.</param>
	/// <returns>Returns TRUE if the statement is valid, otherwise FALSE.</returns>
	internal static bool _TryParse(ISqlLanguage language, string text, out IReadOnlyList<string> names, out bool optional, out string expression)
	{
		names = [];
		optional = false;
		expression = string.Empty;

		string rest = _GetArguments(language, text, "set");
		if(rest.Length == 0) { return true; }

		string left;
		int n;
		if(rest[0] == '(')
		{
			int close = rest.IndexOf(')');
			if(close < 0) { return false; }

			left = rest[1..close];
			n = close + 1;
		}
		else
		{
			n = 0;
			while((n < rest.Length) && (!char.IsWhiteSpace(rest[n])) && (rest[n] != '=') && (rest[n] != '?')) { n++; }
			left = rest[..n];
		}

		while((n < rest.Length) && char.IsWhiteSpace(rest[n])) { n++; }
		if(rest.AsSpan(n).StartsWith("?="))
		{
			optional = true;
			n += 2;
		}
		else if(rest.AsSpan(n).StartsWith("=")) { n++; }
		else { return false; }

		expression = rest[n..].Trim();
		if(expression.Length == 0) { return false; }

		List<string> list = [];
		foreach(string i in left.Split(','))
		{
			string name = _StripPrefix(language, i.Trim());
			if((!SqlBindVariable.IsValidName(name)) || list.Contains(name, StringComparer.OrdinalIgnoreCase)) { return false; }
			list.Add(name);
		}
		names = list;
		return true;
	}


	/// <summary>Gets the position of the expression or query in a <c>/set</c> statement: the position after <c>=</c> or
	///          <c>?=</c>.</summary>
	/// <param name="language">Language.</param>
	/// <param name="text">Statement text, with the client command prefix.</param>
	/// <returns>Returns the position in the text, -1 if the statement has no <c>=</c> after the names.</returns>
	internal static int _GetSqlOffset(ISqlLanguage language, string text)
	{
		int n = 0;
		while((n < text.Length) && char.IsWhiteSpace(text[n])) { n++; }
		if(!text.AsSpan(n).StartsWith(language.ClientCommandPrefix, StringComparison.Ordinal)) { return -1; }
		n += language.ClientCommandPrefix.Length;
		while((n < text.Length) && char.IsWhiteSpace(text[n])) { n++; }
		if(!text.AsSpan(n).StartsWith("set", StringComparison.OrdinalIgnoreCase)) { return -1; }
		n += 3;
		while((n < text.Length) && char.IsWhiteSpace(text[n])) { n++; }

		if((n < text.Length) && (text[n] == '('))
		{
			n = text.IndexOf(')', n);
			if(n < 0) { return -1; }
			n++;
		}
		else
		{
			while((n < text.Length) && (!char.IsWhiteSpace(text[n])) && (text[n] != '=') && (text[n] != '?')) { n++; }
		}

		while((n < text.Length) && char.IsWhiteSpace(text[n])) { n++; }
		if(text.AsSpan(n).StartsWith("?=")) { return (n + 2); }
		return (text.AsSpan(n).StartsWith("=") ? (n + 1) : -1);
	}


	/// <summary>Gets the arguments of a client command.</summary>
	/// <param name="language">Language.</param>
	/// <param name="text">Statement text, with the client command prefix.</param>
	/// <param name="command">Command name.</param>
	/// <returns>Returns the text after the command name, trimmed.</returns>
	internal static string _GetArguments(ISqlLanguage language, string text, string command)
	{
		string rval = text.Trim();
		if(rval.StartsWith(language.ClientCommandPrefix, StringComparison.Ordinal)) { rval = rval[language.ClientCommandPrefix.Length..].TrimStart(); }
		if(rval.StartsWith(command, StringComparison.OrdinalIgnoreCase)) { rval = rval[command.Length..]; }
		if(rval.EndsWith(';')) { rval = rval[..^1]; }

		return rval.Trim();
	}


	/// <summary>Removes a bind prefix from a name.</summary>
	/// <param name="language">Language.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name without prefix.</returns>
	internal static string _StripPrefix(ISqlLanguage language, string name)
	{
		return (((name.Length > 1) && language.BindPrefixes.Contains(name[0])) ? name[1..] : name);
	}


	/// <summary>Writes variables.</summary>
	/// <param name="language">Language.</param>
	/// <param name="variables">Variables.</param>
	/// <returns>Returns one line per variable.</returns>
	internal static string _Format(ISqlLanguage language, IEnumerable<SqlBindVariable> variables)
	{
		StringBuilder rval = new();
		foreach(SqlBindVariable i in variables)
		{
			if(rval.Length > 0) { rval.AppendLine(); }
			rval.Append(i.Name).Append(" = ").Append(language.FormatLiteral(i.Value));
		}
		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if an expression is a query.</summary>
	/// <param name="language">Language.</param>
	/// <param name="expression">Expression.</param>
	/// <returns>Returns TRUE if the expression begins with <c>SELECT</c>, <c>WITH</c> or <c>VALUES</c>, otherwise FALSE.</returns>
	private static bool _IsQuery(ISqlLanguage language, string expression)
	{
		foreach(SqlToken i in language.Tokenize(expression))
		{
			if(i.Kind is SqlTokenKind.COMMENT or SqlTokenKind.WHITESPACE) { continue; }
			if(i.Kind != SqlTokenKind.KEYWORD) { return false; }

			return i.GetText(expression).ToUpperInvariant() is "SELECT" or "WITH" or "VALUES";
		}
		return false;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlClientCommand                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Name
	{
		get { return "set"; }
	}


	/// <inheritdoc/>
	public string Syntax
	{
		get;
	}


	/// <inheritdoc/>
	public string Description
	{
		get { return "databases:cmd.set.description".LookUp("Lists the bind variables or sets them to the value of an expression or the row of a query (?= allows no or several rows)."); }
	}


	/// <inheritdoc/>
	/// <exception cref="ArgumentException">Thrown when the syntax is invalid.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the query does not return one row or the number of columns does not
	///                                             match.</exception>
	/// <exception cref="NotSupportedException">Thrown when the interpreter does not derive from <see cref="SqlInterpreter"/>.</exception>
	public async IAsyncEnumerable<SqlResult> ExecuteAsync(ISqlInterpreter interpreter, SqlStatement statement, IReadOnlyList<string> arguments,
														  [EnumeratorCancellation] CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(interpreter);
		ArgumentNullException.ThrowIfNull(statement);

		ISqlLanguage language = interpreter.Language;
		if(!_TryParse(language, statement.Text, out IReadOnlyList<string> names, out bool optional, out string expression))
		{
			throw new ArgumentException("databases:error.bind.syntax".LookUp("Invalid syntax. Use: $syntax", ("syntax", Syntax)));
		}

		if(names.Count == 0)
		{
			IReadOnlyList<SqlBindVariable> all = interpreter.BindVariables.ToList();
			yield return new SqlMessage(statement, SqlMessageSeverity.INFO, ((all.Count == 0) ? "databases:cmd.set.none".LookUp("No bind variables are set.")
																								: _Format(language, all)));
			yield break;
		}

		if(interpreter is not SqlInterpreter ip) { throw new NotSupportedException("The interpreter does not support this command."); }

		string query = (_IsQuery(language, expression) ? expression : language.GetExpressionQuery(expression));
		(int columns, IReadOnlyList<object?[]> rows) = await ip._QueryAsync(query, 2, cancellationToken).ConfigureAwait(false);

		if(columns != names.Count)
		{
			throw new InvalidOperationException("databases:error.bind.columns".LookUp("The query returns $count columns for $expected variables.", ("count", columns), ("expected", names.Count)));
		}
		if((rows.Count == 0) && (!optional))
		{
			throw new InvalidOperationException("databases:error.bind.norows".LookUp("The query returns no rows. Use ?= to set NULL."));
		}
		if((rows.Count > 1) && (!optional))
		{
			throw new InvalidOperationException("databases:error.bind.rows".LookUp("The query returns more than one row. Use ?= to take the first."));
		}

		object?[] row = ((rows.Count > 0) ? rows[0] : new object?[columns]);
		SqlBindVariable[] variables = names.Select((m, i) => SqlBindVariable.FromValue(m, row[i])).ToArray();
		interpreter.BindVariables.Set(variables);

		yield return new SqlMessage(statement, SqlMessageSeverity.INFO, _Format(language, variables));
	}
}
