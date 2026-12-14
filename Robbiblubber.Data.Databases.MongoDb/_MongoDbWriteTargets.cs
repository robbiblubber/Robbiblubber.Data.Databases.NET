namespace Robbiblubber.Data.Databases.MongoDb;



/// <summary>This class finds the collections into which a statement writes in a way that creates them if they do not exist:
///          <c>insertOne</c>, <c>insertMany</c>, <c>insert</c>, <c>import</c>, <c>bulkWrite</c> with inserts or upserts, and
///          <c>updateOne</c>, <c>updateMany</c>, <c>update</c>, <c>replaceOne</c>, <c>findOneAndUpdate</c> and
///          <c>findOneAndReplace</c> with <c>upsert</c>.</summary>
/// <remarks><para>MongoDB creates a database and a collection with the first document that is written into them, so these
///          statements can change the catalog without being DDL. The interpreter checks the collections before the statement runs
///          (<see cref="MongoDbInterpreter"/>).</para>
///          <para>The collections are read from the text: <c>db.people</c>, <c>db["a.b"]</c>, <c>db.getCollection("people")</c>
///          and <c>db.getSiblingDB("shop").orders</c>, also inside functions and loops of JavaScript. A write on any other expression,
///          for example on a variable (<c>c.insertOne(…)</c>), cannot be resolved; the statement is then said to write into
///          unknown collections.</para></remarks>
internal static class _MongoDbWriteTargets
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the method for bulk writes.</summary>
	private const string _BULK_WRITE = "bulkWrite";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Methods that create the collection they write into.</summary>
	private static readonly HashSet<string> _InsertMethods = new(["insertOne", "insertMany", "insert", "import"], StringComparer.Ordinal);

	/// <summary>Methods that create the collection they write into if they are called with <c>upsert</c>.</summary>
	private static readonly HashSet<string> _UpsertMethods = new(["updateOne", "updateMany", "update", "replaceOne", "findOneAndUpdate",
																  "findOneAndReplace"], StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the collections into which a statement writes in a way that creates them.</summary>
	/// <param name="text">Text of the statement in the shell syntax or JavaScript.</param>
	/// <param name="database">Current database of the connection.</param>
	/// <returns>Returns the databases and collections without duplicates, and if the statement also writes in such a way into
	///          collections that cannot be determined.</returns>
	internal static (IReadOnlyList<(string Database, string Collection)> Targets, bool Unknown) Get(string text, string database)
	{
		ArgumentNullException.ThrowIfNull(text);

		List<SqlToken> tokens = MongoDbLanguage.Instance._GetSignificantTokens(text);
		List<(string Database, string Collection)> rval = [];
		bool unknown = false;

		for(int i = 1; (i + 1) < tokens.Count; i++)
		{
			if((tokens[i].Kind != SqlTokenKind.IDENTIFIER) || (!_Is(text, tokens[i - 1], ".")) || (!_Is(text, tokens[i + 1], "("))) { continue; }

			string name = tokens[i].GetText(text);
			if(!_Creates(text, tokens, name, i + 1)) { continue; }

			if(_GetReceiver(text, tokens, i - 2, database) is (string Database, string Collection) target)
			{
				if(!rval.Contains(target)) { rval.Add(target); }
			}
			else { unknown = true; }
		}
		return (rval, unknown);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a token is an operator with a given text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="token">Token.</param>
	/// <param name="op">Operator.</param>
	/// <returns>Returns TRUE if the token is the operator.</returns>
	private static bool _Is(string text, SqlToken token, string op)
	{
		return ((token.Kind == SqlTokenKind.OPERATOR) && (token.Length == op.Length) && (string.CompareOrdinal(text, token.Start, op, 0, op.Length) == 0));
	}


	/// <summary>Gets the value of a string token.</summary>
	/// <param name="text">Text.</param>
	/// <param name="token">Token.</param>
	/// <returns>Returns the value, NULL if the token is no string in quotes.</returns>
	private static string? _String(string text, SqlToken token)
	{
		if((token.Kind != SqlTokenKind.STRING) || (token.Length < 2) || (text[token.Start] is not ('"' or '\'' or '`'))) { return null; }
		string inner = text.Substring(token.Start + 1, token.Length - 2);
		if(!inner.Contains('\\')) { return inner; }
		try { return System.Text.RegularExpressions.Regex.Unescape(inner); } catch(ArgumentException) { return inner; }
	}


	/// <summary>Finds the token that closes a bracket.</summary>
	/// <param name="text">Text.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="open">Index of the opening bracket.</param>
	/// <returns>Returns the index of the closing bracket, the number of tokens if there is none.</returns>
	private static int _FindClosing(string text, List<SqlToken> tokens, int open)
	{
		int depth = 0;
		for(int i = open; i < tokens.Count; i++)
		{
			if(_Is(text, tokens[i], "(") || _Is(text, tokens[i], "[") || _Is(text, tokens[i], "{")) { depth++; }
			else if((_Is(text, tokens[i], ")") || _Is(text, tokens[i], "]") || _Is(text, tokens[i], "}")) && (--depth == 0)) { return i; }
		}
		return tokens.Count;
	}


	/// <summary>Gets if the arguments of a call contain a name, as a key, a name or a string.</summary>
	/// <param name="text">Text.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="open">Index of the opening parenthesis of the call.</param>
	/// <param name="names">Names.</param>
	/// <returns>Returns TRUE if one of the names occurs.</returns>
	private static bool _ArgumentsContain(string text, List<SqlToken> tokens, int open, params string[] names)
	{
		int close = _FindClosing(text, tokens, open);

		for(int i = open + 1; i < close; i++)
		{
			string? s = ((tokens[i].Kind is SqlTokenKind.IDENTIFIER or SqlTokenKind.KEYWORD) ? tokens[i].GetText(text) : _String(text, tokens[i]));
			if((s is not null) && names.Contains(s, StringComparer.Ordinal)) { return true; }
		}
		return false;
	}


	/// <summary>Gets if a call of a method creates the collection it writes into.</summary>
	/// <param name="text">Text.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="name">Name of the method.</param>
	/// <param name="open">Index of the opening parenthesis of the call.</param>
	/// <returns>Returns TRUE if the call creates the collection if it does not exist.</returns>
	private static bool _Creates(string text, List<SqlToken> tokens, string name, int open)
	{
		if(_InsertMethods.Contains(name)) { return true; }
		if(_UpsertMethods.Contains(name)) { return _ArgumentsContain(text, tokens, open, "upsert"); }
		if(name == _BULK_WRITE) { return _ArgumentsContain(text, tokens, open, "insertOne", "upsert"); }
		return false;
	}


	/// <summary>Gets the database and the collection of the expression before a method.</summary>
	/// <param name="text">Text.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="last">Index of the last token of the expression.</param>
	/// <param name="database">Current database of the connection.</param>
	/// <returns>Returns the database and the collection, NULL if the expression is no collection of <c>db</c>.</returns>
	private static (string Database, string Collection)? _GetReceiver(string text, List<SqlToken> tokens, int last, string database)
	{
		List<string> parts = [];
		string? db = null;
		int i = last;

		while(i >= 0)
		{
			if(tokens[i].Kind is SqlTokenKind.IDENTIFIER or SqlTokenKind.KEYWORD)
			{
				string name = tokens[i].GetText(text);
				bool member = ((i > 0) && _Is(text, tokens[i - 1], "."));

				if((name == "db") && (!member))
				{
					if(parts.Count == 0) { return null; }
					parts.Reverse();
					return ((db ?? database), string.Join('.', parts));
				}
				if(!member) { return null; }

				parts.Add(name);
				i -= 2;
				continue;
			}

			if(_Is(text, tokens[i], "]") && (i >= 2) && _Is(text, tokens[i - 2], "[") && (_String(text, tokens[i - 1]) is string key))
			{
				parts.Add(key);
				i -= 3;
				continue;
			}

			if(_Is(text, tokens[i], ")") && (i >= 4) && _Is(text, tokens[i - 2], "(") && _Is(text, tokens[i - 4], ".") &&
			   (_String(text, tokens[i - 1]) is string arg))
			{
				string method = tokens[i - 3].GetText(text);
				if(method == "getCollection") { parts.Add(arg); }
				else if(method == "getSiblingDB") { db ??= arg; }
				else { return null; }

				i -= 5;
				continue;
			}
			return null;
		}
		return null;
	}
}
