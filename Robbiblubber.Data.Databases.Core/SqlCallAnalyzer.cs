namespace Robbiblubber.Data.Databases;



/// <summary>This class finds the call at a position of an SQL script, for the parameter help.</summary>
/// <remarks><para>The analyzer walks back from the position over the tokens of the statement to the innermost opening
///          parenthesis that belongs to a call, counting the arguments on the way. A parenthesis that belongs to no call (an
///          expression in parentheses, a subquery, a column list) is passed over, so <c>round((a + b|</c> is a call of
///          <c>round</c>.</para>
///          <para>Calls are functions (<c>name(</c>), <c>CAST(… AS …)</c> and the rows of <c>INSERT INTO table (columns)
///          VALUES (…), (…)</c>. The analyzer works on the tokens only and is fast enough to run on every keystroke.</para></remarks>
public static class SqlCallAnalyzer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of tokens the analyzer looks back.</summary>
	private const int _MAX_TOKENS = 5000;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords after which a name followed by a parenthesis is an object with a column list, not a function.</summary>
	private static readonly HashSet<string> _ObjectKeywords = new(["INTO", "TABLE", "REFERENCES", "VIEW", "EXISTS", "INDEX", "TRIGGER"],
																  StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds the call at a position of a script.</summary>
	/// <param name="document">Document with the script.</param>
	/// <param name="position">Position, usually the cursor position.</param>
	/// <returns>Returns the call, NULL if the position is not within a call.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the document is NULL.</exception>
	public static SqlCallContext? Analyze(SqlDocument document, int position)
	{
		ArgumentNullException.ThrowIfNull(document);

		string text = document.Text;
		IReadOnlyList<SqlToken> tokens = document.Tokens;
		position = Math.Clamp(position, 0, text.Length);

		int start = document.GetTokenIndexAt(position);
		if((start >= 0) && (tokens[start].Start >= position)) { start--; }

		int depth = 0, arguments = 0, argumentStart = -1;
		bool alias = false;

		for(int i = start, n = 0; (i >= 0) && (n < _MAX_TOKENS); i--, n++)
		{
			SqlToken t = tokens[i];

			switch(t.Kind)
			{
				case SqlTokenKind.DELIMITER:
					return null;

				case SqlTokenKind.KEYWORD:
					if((depth == 0) && _Is(text, t, "AS")) { alias = true; }
					break;

				case SqlTokenKind.OPERATOR:
					if(_Is(text, t, ")")) { depth++; }
					else if(_Is(text, t, ","))
					{
						if(depth > 0) { break; }
						if(argumentStart < 0) { argumentStart = t.End; }
						arguments++;
					}
					else if(_Is(text, t, "("))
					{
						if(depth > 0)
						{
							depth--;
							break;
						}

						SqlCallContext? rval = _GetCall(document, i, arguments, (argumentStart < 0) ? t.End : argumentStart, alias);
						if(rval is not null) { return rval; }

						arguments = 0;
						argumentStart = -1;
						alias = false;
					}
					break;
			}
		}
		return null;
	}


	/// <summary>Finds the call at a position of a script.</summary>
	/// <param name="language">Language.</param>
	/// <param name="script">Script.</param>
	/// <param name="position">Position, usually the cursor position.</param>
	/// <returns>Returns the call, NULL if the position is not within a call.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the language or the script is NULL.</exception>
	public static SqlCallContext? Analyze(ISqlLanguage language, string script, int position)
	{
		return Analyze(new SqlDocument(language, script), position);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if a token has a text.</summary>
	/// <param name="text">Script.</param>
	/// <param name="t">Token.</param>
	/// <param name="word">Text; words compare case-insensitively.</param>
	/// <returns>Returns TRUE if the token has the text, otherwise returns FALSE.</returns>
	private static bool _Is(string text, SqlToken t, string word)
	{
		return ((t.Length == word.Length) && (string.Compare(text, t.Start, word, 0, word.Length, StringComparison.OrdinalIgnoreCase) == 0));
	}


	/// <summary>Gets the previous token that is no whitespace or comment.</summary>
	/// <param name="tokens">Tokens.</param>
	/// <param name="i">Token index.</param>
	/// <returns>Returns the index of the token, -1 if there is none.</returns>
	private static int _Previous(IReadOnlyList<SqlToken> tokens, int i)
	{
		for(i--; i >= 0; i--)
		{
			if((tokens[i].Kind != SqlTokenKind.WHITESPACE) && (tokens[i].Kind != SqlTokenKind.COMMENT)) { return i; }
		}
		return -1;
	}


	/// <summary>Gets the opening parenthesis of a closing one.</summary>
	/// <param name="text">Script.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="close">Index of the closing parenthesis.</param>
	/// <returns>Returns the index of the opening parenthesis, -1 if there is none in the statement.</returns>
	private static int _GetOpen(string text, IReadOnlyList<SqlToken> tokens, int close)
	{
		int depth = 0;

		for(int i = close; i >= 0; i--)
		{
			SqlToken t = tokens[i];

			if(t.Kind == SqlTokenKind.DELIMITER) { return -1; }
			if(t.Kind != SqlTokenKind.OPERATOR) { continue; }

			if(_Is(text, t, ")")) { depth++; }
			else if(_Is(text, t, "(") && (--depth == 0)) { return i; }
		}
		return -1;
	}


	/// <summary>Returns if a token can be a name.</summary>
	/// <param name="t">Token.</param>
	/// <returns>Returns TRUE if the token is an identifier, otherwise returns FALSE.</returns>
	private static bool _IsName(SqlToken t)
	{
		return ((t.Kind == SqlTokenKind.IDENTIFIER) || (t.Kind == SqlTokenKind.QUOTED_IDENTIFIER));
	}


	/// <summary>Reads a qualified name that ends with a token.</summary>
	/// <param name="text">Script.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="last">Index of the last part.</param>
	/// <param name="first">Index of the first part.</param>
	/// <returns>Returns the parts without quotes.</returns>
	private static List<string> _ReadName(string text, IReadOnlyList<SqlToken> tokens, int last, out int first)
	{
		List<string> rval = [SqlCompletionAnalyzer.Unquote(tokens[last].GetText(text))];
		first = last;

		for(;;)
		{
			int dot = _Previous(tokens, first);
			if((dot < 0) || (!_Is(text, tokens[dot], "."))) { break; }

			int part = _Previous(tokens, dot);
			if((part < 0) || (!_IsName(tokens[part]))) { break; }

			rval.Insert(0, SqlCompletionAnalyzer.Unquote(tokens[part].GetText(text)));
			first = part;
		}
		return rval;
	}


	/// <summary>Gets the call of an opening parenthesis.</summary>
	/// <param name="document">Document.</param>
	/// <param name="open">Index of the parenthesis.</param>
	/// <param name="arguments">Number of separators between the parenthesis and the position.</param>
	/// <param name="argumentStart">Position where the argument at the position starts.</param>
	/// <param name="alias">Determines if <c>AS</c> is between the parenthesis and the position.</param>
	/// <returns>Returns the call, NULL if the parenthesis belongs to no call.</returns>
	private static SqlCallContext? _GetCall(SqlDocument document, int open, int arguments, int argumentStart, bool alias)
	{
		string text = document.Text;
		IReadOnlyList<SqlToken> tokens = document.Tokens;
		int openIndex = tokens[open].Start;

		int p = _Previous(tokens, open);
		if(p < 0) { return null; }
		SqlToken t = tokens[p];

		if(t.Kind == SqlTokenKind.KEYWORD)
		{
			if(_Is(text, t, "CAST")) { return new(SqlCallKind.CAST, t.GetText(text), [], t.Start, openIndex, (alias ? 1 : 0), argumentStart); }
			if(_Is(text, t, "VALUES")) { return _GetRow(document, p, openIndex, arguments, argumentStart); }
		}

		if(t.Kind == SqlTokenKind.OPERATOR)
		{
			// a further row: VALUES (…), (…), (
			for(int comma = p; _Is(text, tokens[comma], ",");)
			{
				int close = _Previous(tokens, comma);
				if((close < 0) || (!_Is(text, tokens[close], ")"))) { return null; }

				int row = _GetOpen(text, tokens, close);
				int before = ((row < 0) ? -1 : _Previous(tokens, row));
				if(before < 0) { return null; }

				if((tokens[before].Kind == SqlTokenKind.KEYWORD) && _Is(text, tokens[before], "VALUES")) { return _GetRow(document, before, openIndex, arguments, argumentStart); }
				comma = before;
			}
			return null;
		}

		if(!(_IsName(t) || ((t.Kind == SqlTokenKind.KEYWORD) && document.Language.Functions.Contains(t.GetText(text))))) { return null; }

		List<string> name = _ReadName(text, tokens, p, out int first);
		int previous = _Previous(tokens, first);
		if((previous >= 0) && (tokens[previous].Kind == SqlTokenKind.KEYWORD) && _ObjectKeywords.Contains(tokens[previous].GetText(text))) { return null; }

		return new(SqlCallKind.FUNCTION, name[^1], name.Take(name.Count - 1).ToArray(), tokens[first].Start, openIndex, arguments, argumentStart);
	}


	/// <summary>Gets the call of a row of <c>INSERT … VALUES</c>.</summary>
	/// <param name="document">Document.</param>
	/// <param name="values">Index of the keyword <c>VALUES</c>.</param>
	/// <param name="openIndex">Position of the opening parenthesis of the row.</param>
	/// <param name="arguments">Number of separators between the parenthesis and the position.</param>
	/// <param name="argumentStart">Position where the argument at the position starts.</param>
	/// <returns>Returns the call, NULL if the row does not belong to an INSERT statement.</returns>
	private static SqlCallContext? _GetRow(SqlDocument document, int values, int openIndex, int arguments, int argumentStart)
	{
		string text = document.Text;
		IReadOnlyList<SqlToken> tokens = document.Tokens;
		List<string>? columns = null;

		int last = _Previous(tokens, values);
		if((last >= 0) && _Is(text, tokens[last], ")"))
		{
			int open = _GetOpen(text, tokens, last);
			if(open < 0) { return null; }

			columns = _ReadColumns(text, tokens, open, last);
			last = _Previous(tokens, open);
		}
		if((last < 0) || (!_IsName(tokens[last]))) { return null; }

		List<string> name = _ReadName(text, tokens, last, out int first);
		int into = _Previous(tokens, first);
		if((into < 0) || (tokens[into].Kind != SqlTokenKind.KEYWORD) || (!_Is(text, tokens[into], "INTO"))) { return null; }

		return new(SqlCallKind.VALUES, name[^1], name.Take(name.Count - 1).ToArray(), openIndex, openIndex, arguments, argumentStart) { Columns = columns };
	}


	/// <summary>Reads the names of a column list.</summary>
	/// <param name="text">Script.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="open">Index of the opening parenthesis.</param>
	/// <param name="close">Index of the closing parenthesis.</param>
	/// <returns>Returns the column names without quotes; an entry without a name is empty.</returns>
	private static List<string> _ReadColumns(string text, IReadOnlyList<SqlToken> tokens, int open, int close)
	{
		List<string> rval = [];
		string? current = null;

		for(int i = open + 1; i < close; i++)
		{
			SqlToken t = tokens[i];

			if((t.Kind == SqlTokenKind.OPERATOR) && _Is(text, t, ","))
			{
				rval.Add(current ?? string.Empty);
				current = null;
			}
			else if((current is null) && (_IsName(t) || (t.Kind == SqlTokenKind.KEYWORD))) { current = SqlCompletionAnalyzer.Unquote(t.GetText(text)); }
		}
		rval.Add(current ?? string.Empty);

		return rval;
	}
}
