namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class provides helpers that read and change CREATE statements of SQLite objects.</summary>
/// <remarks>The statements come from <c>sqlite_master</c>, so they are valid SQL. The helpers work on tokens; whitespace and
///          comments are skipped.</remarks>
internal static class _SqliteDdl
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the significant tokens of a statement.</summary>
	/// <param name="sql">Statement.</param>
	/// <returns>Returns the tokens without whitespace and comments.</returns>
	internal static SqlToken[] _Tokens(string sql)
	{
		return SqliteLanguage.Instance.Tokenize(sql).Where(m => m.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)).ToArray();
	}


	/// <summary>Gets if a token is a keyword or word.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="token">Token.</param>
	/// <param name="word">Word.</param>
	/// <returns>Returns TRUE if the token text equals the word, ignoring case, otherwise returns FALSE.</returns>
	internal static bool _Is(string sql, SqlToken token, string word)
	{
		return ((token.Kind is not (SqlTokenKind.STRING or SqlTokenKind.QUOTED_IDENTIFIER)) && token.GetText(sql).Equals(word, StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Removes the quotes of an identifier.</summary>
	/// <param name="text">Identifier, quoted or unquoted.</param>
	/// <returns>Returns the identifier without quotes.</returns>
	internal static string _Unquote(string text)
	{
		if((text.Length > 0) && (text[0] == '\'')) { return ((text.Length > 1) ? text[1..^1].Replace("''", "'") : string.Empty); }
		return SqlCompletionAnalyzer.Unquote(text);
	}


	/// <summary>Finds the name of the object in a CREATE statement.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="tokens">Significant tokens of the statement.</param>
	/// <param name="keyword">Keyword before the name, for example INDEX or TRIGGER.</param>
	/// <returns>Returns the index of the name token, or -1 if the statement has no such name. A schema before the name is
	///          skipped.</returns>
	internal static int _FindName(string sql, SqlToken[] tokens, string keyword)
	{
		int rval = Array.FindIndex(tokens, m => _Is(sql, m, keyword));
		if(rval < 0) { return -1; }

		rval++;
		if(((rval + 2) < tokens.Length) && _Is(sql, tokens[rval], "IF") && _Is(sql, tokens[rval + 1], "NOT") && _Is(sql, tokens[rval + 2], "EXISTS")) { rval += 3; }
		if(((rval + 1) < tokens.Length) && (tokens[rval + 1].GetText(sql) == ".")) { rval += 2; }

		return ((rval < tokens.Length) ? rval : -1);
	}


	/// <summary>Replaces the name of the object in a CREATE statement.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="keyword">Keyword before the name, for example INDEX or TRIGGER.</param>
	/// <param name="name">New name, unquoted.</param>
	/// <returns>Returns the statement with the new name; a schema before the name is kept.</returns>
	/// <exception cref="FormatException">Thrown when the statement has no such name.</exception>
	internal static string _ReplaceName(string sql, string keyword, string name)
	{
		SqlToken[] tokens = _Tokens(sql);
		int n = _FindName(sql, tokens, keyword);
		if(n < 0) { throw new FormatException("The statement does not create an object of this kind."); }

		return (sql[..tokens[n].Start] + SqliteLanguage.Instance.QuoteIdentifier(name) + sql[tokens[n].End..]);
	}


	/// <summary>Finds the token that closes a parenthesis.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="tokens">Significant tokens.</param>
	/// <param name="open">Index of the opening parenthesis.</param>
	/// <returns>Returns the index of the closing parenthesis, or -1 if it is missing.</returns>
	internal static int _FindClose(string sql, SqlToken[] tokens, int open)
	{
		int depth = 0;
		for(int i = open; i < tokens.Length; i++)
		{
			string text = tokens[i].GetText(sql);
			if(text == "(") { depth++; }
			else if((text == ")") && (--depth == 0)) { return i; }
		}
		return -1;
	}


	/// <summary>Splits the items of a parenthesized list at the commas of its top level.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="tokens">Significant tokens.</param>
	/// <param name="open">Index of the opening parenthesis.</param>
	/// <param name="close">Index of the closing parenthesis.</param>
	/// <returns>Returns the token ranges of the items, as start and end index (exclusive).</returns>
	internal static List<(int Start, int End)> _SplitList(string sql, SqlToken[] tokens, int open, int close)
	{
		List<(int Start, int End)> rval = [];
		int depth = 0, start = (open + 1);
		for(int i = (open + 1); i < close; i++)
		{
			string text = tokens[i].GetText(sql);
			if(text == "(") { depth++; }
			else if(text == ")") { depth--; }
			else if((text == ",") && (depth == 0))
			{
				rval.Add((start, i));
				start = (i + 1);
			}
		}
		if(start < close) { rval.Add((start, close)); }

		return rval;
	}


	/// <summary>Gets the text of a token range.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="tokens">Significant tokens.</param>
	/// <param name="start">Index of the first token.</param>
	/// <param name="end">Index after the last token.</param>
	/// <returns>Returns the text from the first to the last token, empty for an empty range.</returns>
	internal static string _Text(string sql, SqlToken[] tokens, int start, int end)
	{
		if(end <= start) { return string.Empty; }
		return sql[tokens[start].Start..tokens[end - 1].End];
	}


	/// <summary>Removes the common indentation of the lines of a text.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text with LF line breaks, without leading and trailing empty lines and without the indentation that
	///          all non-empty lines have in common.</returns>
	internal static string _Dedent(string text)
	{
		List<string> lines = text.ReplaceLineEndings("\n").Split('\n').Select(m => m.TrimEnd()).ToList();
		while((lines.Count > 0) && (lines[0].Length == 0)) { lines.RemoveAt(0); }
		while((lines.Count > 0) && (lines[^1].Length == 0)) { lines.RemoveAt(lines.Count - 1); }

		int indent = lines.Where(m => m.Length > 0).Select(m => m.Length - m.TrimStart().Length).DefaultIfEmpty(0).Min();
		return string.Join("\n", lines.Select(m => ((m.Length >= indent) ? m[indent..] : m)));
	}


	/// <summary>Indents the lines of a text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="indent">Indentation.</param>
	/// <returns>Returns the text with every non-empty line indented.</returns>
	internal static string _Indent(string text, string indent)
	{
		return string.Join("\n", text.ReplaceLineEndings("\n").Split('\n').Select(m => ((m.Length == 0) ? m : (indent + m))));
	}


	/// <summary>Gets if a statement or expression uses a name as an identifier.</summary>
	/// <param name="sql">Statement or expression, NULL for none.</param>
	/// <param name="name">Name, unquoted.</param>
	/// <returns>Returns TRUE if a token that is no string is the name, ignoring case and quotes.</returns>
	internal static bool _Uses(string? sql, string name)
	{
		if(string.IsNullOrWhiteSpace(sql)) { return false; }
		return _Tokens(sql).Any(m => (m.Kind != SqlTokenKind.STRING) && string.Equals(_Unquote(m.GetText(sql)), name, StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Replaces identifiers in a statement.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="map">Function that returns the new name of an unquoted name, NULL to keep it.</param>
	/// <returns>Returns the statement with the new names, quoted where needed.</returns>
	/// <remarks>Strings are not changed; any other token whose text is a mapped name is replaced.</remarks>
	internal static string _RenameIdentifiers(string sql, Func<string, string?> map)
	{
		string rval = sql;
		foreach(SqlToken i in _Tokens(sql).Reverse())
		{
			if(i.Kind is not (SqlTokenKind.IDENTIFIER or SqlTokenKind.QUOTED_IDENTIFIER or SqlTokenKind.KEYWORD)) { continue; }

			string? name = map(_Unquote(i.GetText(sql)));
			if(name is not null) { rval = (rval[..i.Start] + SqliteLanguage.Instance.QuoteIdentifier(name) + rval[i.End..]); }
		}
		return rval;
	}


	/// <summary>Qualifies the name of the object in a CREATE statement with a schema.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="keyword">Keyword before the name, for example INDEX or TRIGGER.</param>
	/// <param name="prefix">Quoted schema with a dot, empty to keep the statement.</param>
	/// <returns>Returns the statement with the qualified name; a schema that is already there is replaced.</returns>
	internal static string _QualifyName(string sql, string keyword, string prefix)
	{
		if(prefix.Length == 0) { return sql; }

		SqlToken[] tokens = _Tokens(sql);
		int n = _FindName(sql, tokens, keyword);
		if(n < 0) { return sql; }

		int start = (((n >= 2) && (tokens[n - 1].GetText(sql) == ".")) ? tokens[n - 2].Start : tokens[n].Start);
		return (sql[..start] + prefix + SqliteLanguage.Instance.QuoteIdentifier(_Unquote(tokens[n].GetText(sql))) + sql[tokens[n].End..]);
	}


	/// <summary>Adds IF NOT EXISTS to a CREATE statement.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="keyword">Keyword before the name, for example TABLE or INDEX.</param>
	/// <returns>Returns the statement with IF NOT EXISTS after the keyword; a statement that has it already is kept.</returns>
	internal static string _IfNotExists(string sql, string keyword)
	{
		SqlToken[] tokens = _Tokens(sql);
		int n = Array.FindIndex(tokens, m => _Is(sql, m, keyword));
		if((n < 0) || ((n + 1) >= tokens.Length) || _Is(sql, tokens[n + 1], "IF")) { return sql; }

		return (sql[..tokens[n + 1].Start] + "IF NOT EXISTS " + sql[tokens[n + 1].Start..]);
	}
}
