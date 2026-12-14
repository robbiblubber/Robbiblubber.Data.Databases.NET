namespace Robbiblubber.Data.Databases.MongoDb;

using System.Text.RegularExpressions;

using Robbiblubber.Data.MongoDb.Shell;



/// <summary>This class implements the auto completion of the shell syntax of MongoDB.</summary>
/// <remarks><para>After a dot, the object before it is determined from the chain of names and calls: <c>db</c> is the current
///          database (the one of the last <c>use</c> in the script before the position, otherwise the one the editor's connection
///          uses, for example after <c>use</c> in an earlier run, otherwise the default database of the connection),
///          <c>db.x</c> and <c>getCollection("x")</c> a collection, <c>getSiblingDB("x")</c> another database,
///          <c>find()</c> a cursor and so on. Databases offer their collections and methods, the other objects their methods.
///          Variables are not followed; after an unknown object, nothing is offered.</para>
///          <para>In documents, the arguments decide what is offered: in filters fields and query operators, after
///          <c>field: {</c> the operators of a field, in updates the update operators and in <c>$set</c> fields, in pipelines
///          the stages, in <c>$match</c> a filter, in <c>$group</c> accumulators and in other stages expressions. Fields come
///          from the sample of the collection in the catalog; nested fields are offered as paths (<c>"address.city"</c>). In
///          strings that start with <c>$</c>, field paths are offered, in <c>getCollection("</c> collections and in
///          <c>getSiblingDB("</c> databases.</para>
///          <para>At the start of a statement, the objects <c>db</c>, <c>rs</c> and <c>sh</c>, the keywords and the global
///          functions are offered; after <c>show</c> what it lists and after <c>use</c> the databases. A space only opens the
///          list after <c>show</c> and <c>use</c>, a dot only for members.</para></remarks>
internal static partial class _MongoDbCompletion
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private types                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Types of shell objects.</summary>
	private enum _Type
	{
		/// <summary>Unknown.</summary>
		NONE,
		/// <summary>Database.</summary>
		DATABASE,
		/// <summary>Collection.</summary>
		COLLECTION,
		/// <summary>Cursor of <c>find</c>.</summary>
		FIND_CURSOR,
		/// <summary>Cursor of <c>aggregate</c>.</summary>
		AGGREGATE_CURSOR,
		/// <summary>Result of <c>explain()</c>.</summary>
		EXPLAINABLE,
		/// <summary>Client (<c>getMongo()</c>).</summary>
		CLIENT,
		/// <summary>Session.</summary>
		SESSION,
		/// <summary>Replica set (<c>rs</c>).</summary>
		REPLICA_SET,
		/// <summary>Sharding (<c>sh</c>).</summary>
		SHARDING,
		/// <summary>GridFS bucket.</summary>
		GRIDFS
	}


	/// <summary>Roles of documents and arrays.</summary>
	private enum _Role
	{
		/// <summary>Unknown.</summary>
		NONE,
		/// <summary>Filter: fields and query operators.</summary>
		FILTER,
		/// <summary>Operators of a field.</summary>
		FIELD_OPERATORS,
		/// <summary>Array of filters, for example of <c>$or</c>.</summary>
		FILTERS,
		/// <summary>Update: update operators.</summary>
		UPDATE,
		/// <summary>Fields, for example of a projection, a sort or a document.</summary>
		FIELDS,
		/// <summary>Array of documents.</summary>
		DOCUMENTS,
		/// <summary>Pipeline: array of stages.</summary>
		PIPELINE,
		/// <summary>Stage.</summary>
		STAGE,
		/// <summary>Fields with expressions, for example of <c>$project</c>.</summary>
		PROJECTION,
		/// <summary>Group: new fields with accumulators.</summary>
		GROUP,
		/// <summary>Accumulator.</summary>
		ACCUMULATOR,
		/// <summary>Expression.</summary>
		EXPRESSION,
		/// <summary>Options with fixed names, for example of <c>$lookup</c>.</summary>
		OPTIONS,
		/// <summary>Documents with pipelines, for example of <c>$facet</c>.</summary>
		FACETS
	}


	/// <summary>This class describes a shell object.</summary>
	/// <param name="Type">Type.</param>
	/// <param name="Database">Database, NULL if unknown.</param>
	/// <param name="Collection">Collection, NULL if unknown.</param>
	private sealed record class _Object(_Type Type, string? Database = null, string? Collection = null);


	/// <summary>This class describes an open bracket.</summary>
	private sealed class _Frame
	{
		/// <summary>Bracket: <c>(</c>, <c>[</c> or <c>{</c>.</summary>
		public char Bracket;

		/// <summary>Called method for <c>(</c>, NULL if none.</summary>
		public string? Method;

		/// <summary>Object whose method is called, NULL if unknown.</summary>
		public _Object? Object;

		/// <summary>Index of the argument or element.</summary>
		public int Index;

		/// <summary>For <c>{</c>: TRUE at the position of a key, FALSE at the position of a value.</summary>
		public bool AtKey = true;

		/// <summary>For <c>{</c>: key of the current value, NULL if none.</summary>
		public string? Key;

		/// <summary>Key under which the bracket has been opened, NULL if none.</summary>
		public string? ParentKey;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum depth of nested fields that are offered as paths.</summary>
	private const int _MAX_PATH_DEPTH = 3;

	/// <summary>Rank of fields and collections.</summary>
	private const int _RANK_NAME = 0;

	/// <summary>Rank of nested fields.</summary>
	private const int _RANK_PATH = 1;

	/// <summary>Rank of operators and methods.</summary>
	private const int _RANK_MEMBER = 2;

	/// <summary>Rank of keywords and functions.</summary>
	private const int _RANK_OTHER = 3;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Arguments of <c>show</c>.</summary>
	private static readonly string[] _ShowArguments = ["dbs", "databases", "collections", "tables", "users", "roles", "profile", "logs", "log"];

	/// <summary>Keywords that are offered in expressions.</summary>
	private static readonly string[] _ValueKeywords = ["true", "false", "null", "undefined", "new", "function", "typeof"];

	/// <summary>Methods whose first argument is a filter.</summary>
	private static readonly HashSet<string> _FilterMethods = new(["find", "findOne", "countDocuments", "count", "deleteOne", "deleteMany", "remove", "updateOne",
																  "updateMany", "update", "replaceOne", "findOneAndUpdate", "findOneAndReplace", "findOneAndDelete"],
																 StringComparer.Ordinal);

	/// <summary>Methods whose second argument is an update.</summary>
	private static readonly HashSet<string> _UpdateMethods = new(["updateOne", "updateMany", "update", "findOneAndUpdate"], StringComparer.Ordinal);

	/// <summary>Methods whose first argument has fields as keys, on collections and cursors.</summary>
	private static readonly HashSet<string> _FieldMethods = new(["createIndex", "sort", "hint", "projection", "project", "min", "max"], StringComparer.Ordinal);

	/// <summary>Methods that return another database and take its name.</summary>
	private static readonly HashSet<string> _DatabaseMethods = new(["getSiblingDB", "getDB", "getDatabase"], StringComparer.Ordinal);

	/// <summary>Logical query operators whose value is an array of filters.</summary>
	private static readonly HashSet<string> _LogicalOperators = new(["$and", "$or", "$nor"], StringComparer.Ordinal);

	/// <summary>Options of stages.</summary>
	private static readonly Dictionary<string, string[]> _StageOptions = new(StringComparer.Ordinal)
	{
		["$lookup"] = ["from", "localField", "foreignField", "as", "let", "pipeline"],
		["$graphLookup"] = ["from", "startWith", "connectFromField", "connectToField", "as", "maxDepth", "depthField", "restrictSearchWithMatch"],
		["$unwind"] = ["path", "includeArrayIndex", "preserveNullAndEmptyArrays"],
		["$unionWith"] = ["coll", "pipeline"],
		["$bucket"] = ["groupBy", "boundaries", "default", "output"],
		["$bucketAuto"] = ["groupBy", "buckets", "output", "granularity"],
		["$replaceRoot"] = ["newRoot"],
		["$merge"] = ["into", "on", "let", "whenMatched", "whenNotMatched"],
		["$sample"] = ["size"],
		["$out"] = ["db", "coll"],
		["$setWindowFields"] = ["partitionBy", "sortBy", "output"],
		["$densify"] = ["field", "partitionByFields", "range"],
		["$fill"] = ["partitionBy", "partitionByFields", "sortBy", "output"],
		["$geoNear"] = ["near", "distanceField", "spherical", "maxDistance", "minDistance", "query", "key", "includeLocs", "distanceMultiplier"]
	};

	/// <summary>Shell types of the objects.</summary>
	private static readonly Dictionary<_Type, Type> _ShellTypes = new()
	{
		[_Type.DATABASE] = typeof(MongoDbShellDatabase),
		[_Type.COLLECTION] = typeof(MongoDbShellCollection),
		[_Type.FIND_CURSOR] = typeof(MongoDbFindCursor),
		[_Type.AGGREGATE_CURSOR] = typeof(MongoDbAggregateCursor),
		[_Type.EXPLAINABLE] = typeof(MongoDbShellExplainable),
		[_Type.CLIENT] = typeof(MongoDbShellClient),
		[_Type.SESSION] = typeof(MongoDbShellSession),
		[_Type.REPLICA_SET] = typeof(MongoDbShellReplicaSet),
		[_Type.SHARDING] = typeof(MongoDbShellSharding),
		[_Type.GRIDFS] = typeof(MongoDbShellGridFS)
	};

	/// <summary>Pattern of <c>use</c>.</summary>
	private static readonly Regex _UsePattern = new(@"^\s*use\s+[""']?([^\s""';]+)", RegexOptions.CultureInvariant);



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


	/// <summary>Gets if a token is a dot.</summary>
	/// <param name="text">Text.</param>
	/// <param name="token">Token.</param>
	/// <returns>Returns TRUE for <c>.</c> and <c>?.</c>.</returns>
	private static bool _IsDot(string text, SqlToken token)
	{
		return (_Is(text, token, ".") || _Is(text, token, "?."));
	}


	/// <summary>Gets the value of a string token.</summary>
	/// <param name="text">String with quotes.</param>
	/// <returns>Returns the value without quotes; escapes are resolved.</returns>
	private static string _Unquote(string text)
	{
		if(text.Length < 2) { return string.Empty; }

		string inner = text[1..^1];
		if(!inner.Contains('\\')) { return inner; }
		try { return Regex.Unescape(inner); } catch(ArgumentException) { return inner; }
	}


	/// <summary>Gets the name of a key token.</summary>
	/// <param name="text">Text.</param>
	/// <param name="token">Token.</param>
	/// <returns>Returns the name, NULL if the token is no name or string.</returns>
	private static string? _GetKey(string text, SqlToken token)
	{
		return token.Kind switch
		{
			SqlTokenKind.IDENTIFIER or SqlTokenKind.KEYWORD => token.GetText(text),
			SqlTokenKind.STRING => _Unquote(token.GetText(text)),
			_ => null
		};
	}


	/// <summary>Gets if a name can be written without quotes.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns TRUE if the name is a valid JavaScript name.</returns>
	private static bool _IsPlain(string name)
	{
		return ((name.Length > 0) && MongoDbLanguage._IsNameStart(name[0]) && name.All(MongoDbLanguage._IsNamePart));
	}


	/// <summary>Gets the current database: the database of the last <c>use</c> in the script, otherwise the database of the
	///          editor's connection, otherwise the default database of the catalog.</summary>
	/// <param name="statements">Statements before the current one.</param>
	/// <param name="catalog">Catalog cache, NULL if none.</param>
	/// <param name="database">Database of the editor's connection, NULL or empty if unknown.</param>
	/// <returns>Returns the name of the database.</returns>
	private static string _GetCurrentDatabase(IEnumerable<SqlStatement> statements, SqlCatalogCache? catalog, string? database)
	{
		string rval = (string.IsNullOrWhiteSpace(database) ? ((catalog?.Catalog as MongoDbCatalog)?.DefaultDatabase ?? "test") : database.Trim());
		foreach(SqlStatement i in statements)
		{
			Match m = _UsePattern.Match(i.Text);
			if(m.Success) { rval = m.Groups[1].Value; }
		}
		return rval;
	}


	/// <summary>Finds the token that opens a bracket.</summary>
	/// <param name="text">Text.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="close">Index of the closing bracket.</param>
	/// <returns>Returns the index of the opening bracket, -1 if there is none.</returns>
	private static int _FindOpening(string text, List<SqlToken> tokens, int close)
	{
		string c = tokens[close].GetText(text), o = c switch { ")" => "(", "]" => "[", _ => "{" };
		int depth = 0;
		for(int i = close; i >= 0; i--)
		{
			if(_Is(text, tokens[i], c)) { depth++; }
			else if(_Is(text, tokens[i], o) && (--depth == 0)) { return i; }
		}
		return -1;
	}


	/// <summary>Gets the string argument of a call.</summary>
	/// <param name="text">Text.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="open">Index of the opening parenthesis.</param>
	/// <param name="close">Index of the closing parenthesis.</param>
	/// <returns>Returns the value of the string, NULL if the argument is no single string.</returns>
	private static string? _GetStringArgument(string text, List<SqlToken> tokens, int open, int close)
	{
		if((close - open < 2) || (tokens[open + 1].Kind != SqlTokenKind.STRING)) { return null; }
		if((close - open > 2) && (!_Is(text, tokens[open + 2], ","))) { return null; }

		string s = tokens[open + 1].GetText(text);
		return ((s[0] is '"' or '\'') ? _Unquote(s) : null);
	}


	/// <summary>Gets the object of a member access or a call.</summary>
	/// <param name="target">Object.</param>
	/// <param name="name">Name of the member.</param>
	/// <param name="call">TRUE for a call.</param>
	/// <param name="argument">String argument of the call, NULL if none.</param>
	/// <param name="language">Language.</param>
	/// <returns>Returns the object, NULL if unknown.</returns>
	private static _Object? _GetMember(_Object target, string name, bool call, string? argument, MongoDbLanguage language)
	{
		if(!call)
		{
			return target.Type switch
			{
				_Type.DATABASE => new(_Type.COLLECTION, target.Database, name),
				_Type.COLLECTION => new(_Type.COLLECTION, target.Database, ((target.Collection is null) ? null : (target.Collection + "." + name))),
				_ => null
			};
		}

		switch(target.Type)
		{
			case _Type.DATABASE:
				if(_DatabaseMethods.Contains(name)) { return new(_Type.DATABASE, argument); }
				if(name == "getCollection") { return new(_Type.COLLECTION, target.Database, argument); }
				if(name == "aggregate") { return new(_Type.AGGREGATE_CURSOR, target.Database); }
				if(name == "getGridFS") { return new(_Type.GRIDFS, target.Database); }
				break;
			case _Type.COLLECTION:
				if(name == "find") { return (target with { Type = _Type.FIND_CURSOR }); }
				if(name == "aggregate") { return (target with { Type = _Type.AGGREGATE_CURSOR }); }
				if(name == "explain") { return (target with { Type = _Type.EXPLAINABLE }); }
				if(name == "getDB") { return new(_Type.DATABASE, target.Database); }
				break;
			case _Type.FIND_CURSOR:
			case _Type.AGGREGATE_CURSOR:
				if(name == "explain") { return null; }
				if(language.GetSignatures(name).FirstOrDefault()?.ReturnType == "CURSOR") { return target; }
				break;
			case _Type.EXPLAINABLE:
				if(name == "find") { return (target with { Type = _Type.FIND_CURSOR }); }
				if(name == "aggregate") { return (target with { Type = _Type.AGGREGATE_CURSOR }); }
				return null;
			case _Type.CLIENT:
			case _Type.SESSION:
				if(_DatabaseMethods.Contains(name)) { return new(_Type.DATABASE, argument); }
				break;
		}

		return language.GetSignatures(name).FirstOrDefault()?.ReturnType switch
		{
			"DATABASE" => new(_Type.DATABASE, target.Database),
			"COLLECTION" => new(_Type.COLLECTION, target.Database),
			"CURSOR" => new(_Type.FIND_CURSOR, target.Database, target.Collection),
			"EXPLAINABLE" => new(_Type.EXPLAINABLE, target.Database, target.Collection),
			"SESSION" => new(_Type.SESSION, target.Database),
			"CLIENT" => new(_Type.CLIENT, target.Database),
			"GRIDFS" => new(_Type.GRIDFS, target.Database),
			_ => null
		};
	}


	/// <summary>Gets the object of an expression that ends at a token.</summary>
	/// <param name="text">Text.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="end">Index of the last token of the expression.</param>
	/// <param name="database">Current database.</param>
	/// <param name="language">Language.</param>
	/// <returns>Returns the object, NULL if unknown.</returns>
	private static _Object? _Resolve(string text, List<SqlToken> tokens, int end, string database, MongoDbLanguage language)
	{
		List<(string Name, bool Call, string? Argument)> chain = [];

		int i = end;
		while(i >= 0)
		{
			SqlToken t = tokens[i];
			bool index = false;
			if(_Is(text, t, ")"))
			{
				int open = _FindOpening(text, tokens, i);
				if((open < 1) || (tokens[open - 1].Kind != SqlTokenKind.IDENTIFIER)) { return null; }
				chain.Add((tokens[open - 1].GetText(text), true, _GetStringArgument(text, tokens, open, i)));
				i = open - 2;
			}
			else if(_Is(text, t, "]"))
			{
				int open = _FindOpening(text, tokens, i);
				if((open < 1) || (_GetStringArgument(text, tokens, open, i) is not string name) || (i - open != 2)) { return null; }
				chain.Add((name, false, null));
				i = open - 1;
				index = true;
			}
			else if(t.Kind == SqlTokenKind.IDENTIFIER)
			{
				chain.Add((t.GetText(text), false, null));
				i--;
			}
			else { return null; }

			if(index) { continue; }
			if((i >= 0) && _IsDot(text, tokens[i])) { i--; continue; }
			break;
		}
		if((i >= 0) && _IsDot(text, tokens[i])) { return null; }
		if(chain.Count == 0) { return null; }

		chain.Reverse();
		if(chain[0].Call) { return null; }

		_Object? rval = chain[0].Name switch
		{
			"db" => new(_Type.DATABASE, database),
			"rs" => new(_Type.REPLICA_SET),
			"sh" => new(_Type.SHARDING),
			_ => null
		};
		for(int j = 1; (rval is not null) && (j < chain.Count); j++) { rval = _GetMember(rval, chain[j].Name, chain[j].Call, chain[j].Argument, language); }
		return rval;
	}


	/// <summary>Gets the role of an argument of a call.</summary>
	/// <param name="frame">Frame of the call.</param>
	/// <param name="bracket">Bracket of the argument.</param>
	/// <returns>Returns the role.</returns>
	private static _Role _GetArgumentRole(_Frame frame, char bracket)
	{
		if((frame.Object is null) || (frame.Method is null)) { return _Role.NONE; }

		string m = frame.Method;
		bool collection = (frame.Object.Type is _Type.COLLECTION or _Type.EXPLAINABLE);
		bool cursor = (frame.Object.Type is _Type.FIND_CURSOR or _Type.AGGREGATE_CURSOR);

		if(bracket == '[')
		{
			if((m == "aggregate") && (frame.Index == 0)) { return _Role.PIPELINE; }
			if(collection && (frame.Index == 1) && _UpdateMethods.Contains(m)) { return _Role.PIPELINE; }
			if(collection && (frame.Index == 0) && (m is "insertMany" or "insert")) { return _Role.DOCUMENTS; }
			return _Role.NONE;
		}

		if(collection)
		{
			if((frame.Index == 0) && _FilterMethods.Contains(m)) { return _Role.FILTER; }
			if((frame.Index == 1) && (m == "distinct")) { return _Role.FILTER; }
			if((frame.Index == 1) && _UpdateMethods.Contains(m)) { return _Role.UPDATE; }
			if((frame.Index == 1) && (m is "find" or "findOne" or "replaceOne" or "findOneAndReplace")) { return _Role.FIELDS; }
			if((frame.Index == 0) && (m is "insertOne" or "insert")) { return _Role.FIELDS; }
		}
		if((collection || cursor) && (frame.Index == 0) && _FieldMethods.Contains(m)) { return _Role.FIELDS; }
		return _Role.NONE;
	}


	/// <summary>Gets the role of a value of a document or array.</summary>
	/// <param name="role">Role of the document or array.</param>
	/// <param name="key">Key of the value, NULL for elements of arrays.</param>
	/// <param name="bracket">Bracket of the value.</param>
	/// <returns>Returns the role of the value.</returns>
	private static _Role _GetValueRole(_Role role, string? key, char bracket)
	{
		switch(role)
		{
			case _Role.FILTER:
				if(key is null) { return _Role.NONE; }
				if(_LogicalOperators.Contains(key)) { return ((bracket == '[') ? _Role.FILTERS : _Role.NONE); }
				if(key == "$expr") { return _Role.EXPRESSION; }
				if(key.StartsWith('$')) { return _Role.NONE; }
				return ((bracket == '{') ? _Role.FIELD_OPERATORS : _Role.NONE);
			case _Role.FIELD_OPERATORS:
				if(key is "$not") { return _Role.FIELD_OPERATORS; }
				if(key is "$elemMatch") { return _Role.FILTER; }
				return _Role.NONE;
			case _Role.FILTERS:
				return ((bracket == '{') ? _Role.FILTER : _Role.NONE);
			case _Role.UPDATE:
				return (((key is not null) && key.StartsWith('$') && (bracket == '{')) ? _Role.FIELDS : _Role.NONE);
			case _Role.FIELDS:
				return (((key is not null) && (!key.StartsWith('$')) && (bracket == '{')) ? _Role.FIELDS : _Role.NONE);
			case _Role.DOCUMENTS:
				return ((bracket == '{') ? _Role.FIELDS : _Role.NONE);
			case _Role.PIPELINE:
				return ((bracket == '{') ? _Role.STAGE : _Role.NONE);
			case _Role.STAGE:
				return key switch
				{
					"$match" => _Role.FILTER,
					"$sort" => _Role.FIELDS,
					"$project" or "$addFields" or "$set" => _Role.PROJECTION,
					"$group" => _Role.GROUP,
					"$facet" => _Role.FACETS,
					null => _Role.NONE,
					_ => (_StageOptions.ContainsKey(key) ? _Role.OPTIONS : _Role.EXPRESSION)
				};
			case _Role.FACETS:
				return ((bracket == '[') ? _Role.PIPELINE : _Role.NONE);
			case _Role.OPTIONS:
				if(key is "pipeline") { return ((bracket == '[') ? _Role.PIPELINE : _Role.NONE); }
				if(key is "restrictSearchWithMatch") { return _Role.FILTER; }
				return _Role.EXPRESSION;
			case _Role.PROJECTION:
			case _Role.ACCUMULATOR:
			case _Role.EXPRESSION:
				return _Role.EXPRESSION;
			case _Role.GROUP:
				return ((key == "_id") ? _Role.EXPRESSION : _Role.ACCUMULATOR);
		}
		return _Role.NONE;
	}


	/// <summary>Analyzes the brackets of a statement.</summary>
	/// <param name="text">Text.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="database">Current database.</param>
	/// <param name="language">Language.</param>
	/// <returns>Returns the open brackets, the outermost first.</returns>
	private static List<_Frame> _Analyze(string text, List<SqlToken> tokens, string database, MongoDbLanguage language)
	{
		List<_Frame> rval = [];
		for(int i = 0; i < tokens.Count; i++)
		{
			SqlToken t = tokens[i];
			_Frame? top = ((rval.Count > 0) ? rval[^1] : null);
			if(t.Kind != SqlTokenKind.OPERATOR) { continue; }

			string op = t.GetText(text);
			switch(op)
			{
				case "(":
					_Frame call = new() { Bracket = '(', ParentKey = top?.Key };
					if((i > 0) && (tokens[i - 1].Kind == SqlTokenKind.IDENTIFIER))
					{
						call.Method = tokens[i - 1].GetText(text);
						if((i > 2) && _IsDot(text, tokens[i - 2])) { call.Object = _Resolve(text, tokens, i - 3, database, language); }
					}
					rval.Add(call);
					break;
				case "[":
				case "{":
					rval.Add(new() { Bracket = op[0], ParentKey = (((top is not null) && (top.Bracket == '{') && (!top.AtKey)) ? top.Key : null) });
					break;
				case ")":
				case "]":
				case "}":
					if(rval.Count > 0) { rval.RemoveAt(rval.Count - 1); }
					break;
				case ",":
					if(top is null) { break; }
					top.Index++;
					if(top.Bracket == '{') { top.AtKey = true; top.Key = null; }
					break;
				case ":":
					if((top is null) || (top.Bracket != '{') || (!top.AtKey)) { break; }
					top.AtKey = false;
					top.Key = ((i > 0) ? _GetKey(text, tokens[i - 1]) : null);
					break;
			}
		}
		return rval;
	}


	/// <summary>Gets the role of the innermost document or array and the object of the call it belongs to.</summary>
	/// <param name="frames">Open brackets.</param>
	/// <returns>Returns the role and the object, NULL if the brackets belong to no known call.</returns>
	private static (_Role Role, _Object? Object) _GetRole(List<_Frame> frames)
	{
		int call = frames.FindLastIndex(m => (m.Bracket == '(') && (m.Object is not null));
		if((call < 0) || (call == frames.Count - 1)) { return (_Role.NONE, null); }
		if(frames.Skip(call + 1).Any(m => m.Bracket == '(')) { return (_Role.NONE, frames[call].Object); }

		_Role role = _GetArgumentRole(frames[call], frames[call + 1].Bracket);
		for(int i = call + 2; (i < frames.Count) && (role != _Role.NONE); i++) { role = _GetValueRole(role, frames[i].ParentKey, frames[i].Bracket); }
		return (role, frames[call].Object);
	}


	/// <summary>Creates an item.</summary>
	/// <param name="text">Text.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="rank">Rank.</param>
	/// <param name="insert">Inserted text, NULL for the text.</param>
	/// <returns>Returns the item.</returns>
	private static SqlCompletionItem _Item(string text, SqlCompletionItemKind kind, int rank, string? insert = null)
	{
		return new(text, kind) { Rank = rank, InsertText = insert };
	}


	/// <summary>Creates the item of a function or method.</summary>
	/// <param name="name">Name.</param>
	/// <param name="language">Language.</param>
	/// <param name="rank">Rank.</param>
	/// <returns>Returns the item.</returns>
	private static SqlCompletionItem _Function(string name, MongoDbLanguage language, int rank)
	{
		IReadOnlyList<SqlFunctionSignature> signatures = language.GetSignatures(name);
		bool arguments = ((signatures.Count > 0) && signatures.All(m => m.Parameters.Count > 0));
		string? description = ((signatures.Count == 0) ? null :
							   string.Join("\n", signatures.Take(4).Select(m => m.ToString())) + ((signatures[0].Description is string d) ? ("\n\n" + d) : string.Empty));
		return new(name, SqlCompletionItemKind.FUNCTION)
		{
			InsertText = name + "()",
			CaretPosition = (arguments ? (name.Length + 1) : null),
			Detail = signatures.FirstOrDefault()?.ReturnType?.ToLowerInvariant(),
			Description = description,
			Rank = rank
		};
	}


	/// <summary>Finds a database in the catalog.</summary>
	/// <param name="catalog">Catalog cache.</param>
	/// <param name="name">Name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the database, NULL if it is unknown.</returns>
	private static async Task<MongoDbDatabaseItem?> _FindDatabaseAsync(SqlCatalogCache? catalog, string? name, CancellationToken cancellationToken)
	{
		if((catalog is null) || (name is null)) { return null; }
		return (await catalog.GetContainersAsync(cancellationToken).ConfigureAwait(false)).OfType<MongoDbDatabaseItem>()
																							 .FirstOrDefault(m => string.Equals(m.Name, name, StringComparison.Ordinal));
	}


	/// <summary>Gets the collections of a database.</summary>
	/// <param name="catalog">Catalog cache.</param>
	/// <param name="database">Database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the collections, empty if the database is unknown.</returns>
	private static async Task<List<MongoDbCollectionItem>> _GetCollectionsAsync(SqlCatalogCache? catalog, string? database, CancellationToken cancellationToken)
	{
		if((catalog is null) || (await _FindDatabaseAsync(catalog, database, cancellationToken).ConfigureAwait(false) is not MongoDbDatabaseItem db)) { return []; }
		return (await catalog.GetObjectsAsync(db, cancellationToken).ConfigureAwait(false)).OfType<MongoDbCollectionItem>().ToList();
	}


	/// <summary>Gets the fields of a collection.</summary>
	/// <param name="catalog">Catalog cache.</param>
	/// <param name="target">Object with database and collection.</param>
	/// <param name="prefix">Path of the parent field, NULL for the top level.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the fields, empty if the collection is unknown.</returns>
	private static async Task<List<MongoDbFieldItem>> _GetFieldsAsync(SqlCatalogCache? catalog, _Object? target, string? prefix, CancellationToken cancellationToken)
	{
		if((catalog is null) || (target?.Collection is null)) { return []; }

		MongoDbCollectionItem? collection = (await _GetCollectionsAsync(catalog, target.Database, cancellationToken).ConfigureAwait(false))
											.FirstOrDefault(m => string.Equals(m.Name, target.Collection, StringComparison.Ordinal));
		if(collection is null) { return []; }

		List<MongoDbFieldItem> rval = (await catalog.GetColumnsAsync(collection, cancellationToken).ConfigureAwait(false)).OfType<MongoDbFieldItem>().ToList();
		if(string.IsNullOrEmpty(prefix)) { return rval; }

		foreach(string i in prefix.Split('.'))
		{
			MongoDbFieldItem? field = rval.FirstOrDefault(m => string.Equals(m.Name, i, StringComparison.Ordinal));
			if(field is null) { return []; }
			rval = (await field.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<MongoDbFieldItem>().ToList();
		}
		return rval;
	}


	/// <summary>Adds fields as keys of a document.</summary>
	/// <param name="items">Items.</param>
	/// <param name="fields">Fields.</param>
	/// <param name="paths">TRUE to add nested fields as paths.</param>
	/// <param name="quoted">TRUE if the key is written in a string.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	private static async Task _AddKeysAsync(List<SqlCompletionItem> items, IEnumerable<MongoDbFieldItem> fields, bool paths, bool quoted, CancellationToken cancellationToken)
	{
		async Task add(MongoDbFieldItem field, string path, int depth)
		{
			bool nested = (depth > 0);
			string insert = ((quoted || ((!nested) && _IsPlain(path))) ? path : MongoDbLanguage._Quote(path));
			items.Add(new(path, SqlCompletionItemKind.COLUMN) { InsertText = insert, Detail = field.DataType, CatalogItem = field, Rank = (nested ? _RANK_PATH : _RANK_NAME) });

			if((!paths) || (depth + 1 >= _MAX_PATH_DEPTH) || (!field.HasChildren)) { return; }
			foreach(MongoDbFieldItem i in (await field.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<MongoDbFieldItem>())
			{
				await add(i, (path + "." + i.Name), (depth + 1)).ConfigureAwait(false);
			}
		}

		foreach(MongoDbFieldItem i in fields) { await add(i, i.Name, 0).ConfigureAwait(false); }
	}


	/// <summary>Adds operators.</summary>
	/// <param name="items">Items.</param>
	/// <param name="operators">Operators.</param>
	private static void _AddOperators(List<SqlCompletionItem> items, params IEnumerable<string>[] operators)
	{
		foreach(string i in operators.SelectMany(m => m).Distinct(StringComparer.Ordinal)) { items.Add(_Item(i, SqlCompletionItemKind.OPERATOR, _RANK_MEMBER)); }
	}


	/// <summary>Adds the items of an expression: <c>db</c>, <c>rs</c>, <c>sh</c>, global functions and keywords.</summary>
	/// <param name="items">Items.</param>
	/// <param name="language">Language.</param>
	/// <param name="statement">TRUE at the start of a statement.</param>
	private static void _AddExpression(List<SqlCompletionItem> items, MongoDbLanguage language, bool statement)
	{
		foreach(string i in new[] { "db", "rs", "sh" }) { items.Add(_Item(i, SqlCompletionItemKind.OBJECT, _RANK_NAME)); }
		foreach(string i in MongoDbLanguage._GlobalFunctions) { items.Add(_Function(i, language, _RANK_OTHER)); }
		foreach(string i in (statement ? language.StatementKeywords.Concat(["return", "await"]) : _ValueKeywords)) { items.Add(_Item(i, SqlCompletionItemKind.KEYWORD, _RANK_OTHER)); }
	}


	/// <summary>Adds the members of an object.</summary>
	/// <param name="items">Items.</param>
	/// <param name="target">Object.</param>
	/// <param name="catalog">Catalog cache.</param>
	/// <param name="language">Language.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	private static async Task _AddMembersAsync(List<SqlCompletionItem> items, _Object target, SqlCatalogCache? catalog, MongoDbLanguage language, CancellationToken cancellationToken)
	{
		if(target.Type == _Type.DATABASE)
		{
			foreach(MongoDbCollectionItem i in await _GetCollectionsAsync(catalog, target.Database, cancellationToken).ConfigureAwait(false))
			{
				items.Add(new(i.Name, SqlCompletionItemKind.OBJECT)
				{
					InsertText = (_IsPlain(i.Name) && (!language.Keywords.Contains(i.Name)) && (!MongoDbMethods.GetNames(typeof(MongoDbShellDatabase)).Contains(i.Name))
								  ? i.Name : ("getCollection(" + MongoDbLanguage._Quote(i.Name) + ")")),
					Detail = i.Kind.Text,
					CatalogItem = i,
					Rank = _RANK_NAME
				});
			}
		}
		else if((target.Type == _Type.COLLECTION) && (target.Collection is not null))
		{
			string prefix = target.Collection + ".";
			foreach(MongoDbCollectionItem i in await _GetCollectionsAsync(catalog, target.Database, cancellationToken).ConfigureAwait(false))
			{
				if(!i.Name.StartsWith(prefix, StringComparison.Ordinal)) { continue; }

				string rest = i.Name[prefix.Length..];
				if(_IsPlain(rest)) { items.Add(new(rest, SqlCompletionItemKind.OBJECT) { Detail = i.Kind.Text, CatalogItem = i, Rank = _RANK_NAME }); }
			}
		}

		if(_ShellTypes.TryGetValue(target.Type, out Type? type))
		{
			foreach(string i in MongoDbMethods.GetNames(type)) { items.Add(_Function(i, language, _RANK_MEMBER)); }
		}
	}


	/// <summary>Gets the items in a string.</summary>
	/// <param name="items">Items.</param>
	/// <param name="content">Text of the string before the position, without the quote.</param>
	/// <param name="frames">Open brackets.</param>
	/// <param name="catalog">Catalog cache.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	private static async Task _AddStringItemsAsync(List<SqlCompletionItem> items, string content, List<_Frame> frames, SqlCatalogCache? catalog, CancellationToken cancellationToken)
	{
		_Frame? top = ((frames.Count > 0) ? frames[^1] : null);
		if(top is null) { return; }

		int dot = content.LastIndexOf('.');
		string? prefix = ((dot < 0) ? null : content[..dot]);

		if((top.Bracket == '(') && (top.Index == 0) && (top.Object is not null) && (prefix is null))
		{
			if((top.Method == "getCollection") && (top.Object.Type == _Type.DATABASE))
			{
				foreach(MongoDbCollectionItem i in await _GetCollectionsAsync(catalog, top.Object.Database, cancellationToken).ConfigureAwait(false))
				{
					items.Add(new(i.Name, SqlCompletionItemKind.OBJECT) { Detail = i.Kind.Text, CatalogItem = i, Rank = _RANK_NAME });
				}
				return;
			}
			if((top.Method is not null) && _DatabaseMethods.Contains(top.Method))
			{
				await _AddDatabasesAsync(items, catalog, cancellationToken).ConfigureAwait(false);
				return;
			}
		}

		(_Role role, _Object? target) = _GetRole(frames);
		if(target is null) { return; }

		if((top.Bracket == '{') && top.AtKey && (role is _Role.FILTER or _Role.FIELDS or _Role.PROJECTION))
		{
			string? path = ((role == _Role.FIELDS) ? _GetPath(frames) : null);
			if(prefix is not null) { path = ((path is null) ? prefix : (path + "." + prefix)); }
			await _AddKeysAsync(items, await _GetFieldsAsync(catalog, target, path, cancellationToken).ConfigureAwait(false), false, true, cancellationToken).ConfigureAwait(false);
			return;
		}

		if(content.StartsWith('$') && (!content.StartsWith("$$", StringComparison.Ordinal)))
		{
			string? path = ((prefix is null) ? null : prefix[1..]);
			foreach(MongoDbFieldItem i in await _GetFieldsAsync(catalog, target, path, cancellationToken).ConfigureAwait(false))
			{
				string text = ((path is null) ? ("$" + i.Name) : i.Name);
				items.Add(new(text, SqlCompletionItemKind.COLUMN) { Detail = i.DataType, CatalogItem = i, Rank = _RANK_NAME });
			}
		}
	}


	/// <summary>Adds the databases.</summary>
	/// <param name="items">Items.</param>
	/// <param name="catalog">Catalog cache.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	private static async Task _AddDatabasesAsync(List<SqlCompletionItem> items, SqlCatalogCache? catalog, CancellationToken cancellationToken)
	{
		if(catalog is null) { return; }
		foreach(MongoDbDatabaseItem i in (await catalog.GetContainersAsync(cancellationToken).ConfigureAwait(false)).OfType<MongoDbDatabaseItem>())
		{
			items.Add(new(i.Name, SqlCompletionItemKind.OBJECT) { CatalogItem = i, Rank = _RANK_NAME });
		}
	}


	/// <summary>Adds the keys of a document.</summary>
	/// <param name="items">Items.</param>
	/// <param name="frames">Open brackets.</param>
	/// <param name="catalog">Catalog cache.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	private static async Task _AddDocumentKeysAsync(List<SqlCompletionItem> items, List<_Frame> frames, SqlCatalogCache? catalog, CancellationToken cancellationToken)
	{
		(_Role role, _Object? target) = _GetRole(frames);
		string? parent = frames[^1].ParentKey;
		switch(role)
		{
			case _Role.FILTER:
				await _AddKeysAsync(items, await _GetFieldsAsync(catalog, target, null, cancellationToken).ConfigureAwait(false), true, false, cancellationToken).ConfigureAwait(false);
				_AddOperators(items, MongoDbLanguage._QueryOperators);
				break;
			case _Role.FIELD_OPERATORS:
				_AddOperators(items, MongoDbLanguage._FieldOperators);
				break;
			case _Role.UPDATE:
				_AddOperators(items, MongoDbLanguage._UpdateOperators);
				break;
			case _Role.FIELDS:
				bool nested = ((frames.Count >= 2) && (parent is not null) && (!parent.StartsWith('$')) && (frames[^2].Bracket == '{'));
				string? prefix = (nested ? _GetPath(frames) : null);
				await _AddKeysAsync(items, await _GetFieldsAsync(catalog, target, prefix, cancellationToken).ConfigureAwait(false), (!nested), false, cancellationToken).ConfigureAwait(false);
				break;
			case _Role.PROJECTION:
				await _AddKeysAsync(items, await _GetFieldsAsync(catalog, target, null, cancellationToken).ConfigureAwait(false), true, false, cancellationToken).ConfigureAwait(false);
				break;
			case _Role.STAGE:
				_AddOperators(items, MongoDbLanguage._StageOperators);
				break;
			case _Role.GROUP:
				items.Add(_Item("_id", SqlCompletionItemKind.COLUMN, _RANK_NAME));
				break;
			case _Role.ACCUMULATOR:
				_AddOperators(items, MongoDbLanguage._AccumulatorOperators);
				break;
			case _Role.EXPRESSION:
				_AddOperators(items, MongoDbLanguage._ExpressionOperators, MongoDbLanguage._AccumulatorOperators);
				break;
			case _Role.OPTIONS:
				if((parent is not null) && _StageOptions.TryGetValue(parent, out string[]? options))
				{
					foreach(string i in options) { items.Add(_Item(i, SqlCompletionItemKind.OTHER, _RANK_NAME)); }
				}
				break;
		}
	}


	/// <summary>Gets the path of nested documents of the fields of a document.</summary>
	/// <param name="frames">Open brackets.</param>
	/// <returns>Returns the keys of the documents above the innermost one up to the first key with <c>$</c> or the argument,
	///          for example <c>address.geo</c>.</returns>
	private static string? _GetPath(List<_Frame> frames)
	{
		List<string> rval = [];
		for(int i = frames.Count - 1; i > 0; i--)
		{
			if((frames[i].Bracket != '{') || (frames[i - 1].Bracket != '{') || (frames[i].ParentKey is not string key) || key.StartsWith('$')) { break; }
			rval.Insert(0, key);
		}
		return ((rval.Count == 0) ? null : string.Join('.', rval));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the items for a position of a script.</summary>
	/// <param name="language">Language.</param>
	/// <param name="script">Script.</param>
	/// <param name="position">Position of the cursor.</param>
	/// <param name="catalog">Catalog cache, NULL if none.</param>
	/// <param name="trigger">Typed trigger character, NULL if none.</param>
	/// <param name="database">Database of the editor's connection, NULL or empty if unknown.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the items, NULL if nothing fits.</returns>
	internal static async ValueTask<SqlCompletionList?> GetAsync(MongoDbLanguage language, string script, int position, SqlCatalogCache? catalog, char? trigger,
																 string? database, CancellationToken cancellationToken)
	{
		position = Math.Clamp(position, 0, script.Length);

		int ws = position, we = position;
		while((ws > 0) && MongoDbLanguage._IsNamePart(script[ws - 1])) { ws--; }
		while((we < script.Length) && MongoDbLanguage._IsNamePart(script[we])) { we++; }
		if((ws < position) && char.IsAsciiDigit(script[ws])) { return null; }

		IReadOnlyList<SqlStatement> statements = language.Split(script[..ws] + "x");
		SqlStatement? current = statements.LastOrDefault();
		int start = Math.Min((current?.Start ?? 0), ws);
		database = _GetCurrentDatabase(statements.Take(Math.Max(statements.Count - 1, 0)), catalog, database);

		if((current is not null) && language._IsSql(current.Text))
		{
			SqlStatement? whole = language.Split(script).FirstOrDefault(m => m.Start == current.Start);
			int end = Math.Max(((whole is null) ? 0 : (whole.Start + whole.Length)), we);
			SqlStatement sql = new(script[current.Start..end], current.Start, (end - current.Start), current.Kind, current.Verb);
			return await _GetSqlAsync(language, script, sql, ws, we, database, catalog, trigger, cancellationToken).ConfigureAwait(false);
		}

		string text = script[start..position];
		List<SqlToken> all = language.Tokenize(text).ToList();
		SqlToken? last = ((all.Count > 0) ? all[^1] : null);
		if((last is SqlToken l) && (l.Kind == SqlTokenKind.COMMENT) && (l.End >= text.Length)) { return null; }

		List<SqlCompletionItem> items = [];

		// strings
		if((last is SqlToken s) && (s.End >= text.Length) && (s.Kind is SqlTokenKind.UNKNOWN or SqlTokenKind.STRING) && (text[s.Start] is '"' or '\'') &&
		   ((s.Kind == SqlTokenKind.UNKNOWN) || (s.Length < 2) || (text[^1] != text[s.Start])))
		{
			string content = text[(s.Start + 1)..];
			if((trigger == ' ') || ((trigger == '.') && (!content.Contains('.')))) { return null; }

			List<SqlToken> before = all.Take(all.Count - 1).Where(m => m.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)).ToList();
			List<_Frame> sf = _Analyze(text, before, database, language);
			await _AddStringItemsAsync(items, content, sf, catalog, cancellationToken).ConfigureAwait(false);

			int replace = start + s.Start + 1 + Math.Max(content.LastIndexOf('.') + 1, 0);
			if(content.StartsWith('$') && (content.LastIndexOf('.') < 0)) { replace = start + s.Start + 1; }
			int end = replace;
			while((end < script.Length) && (MongoDbLanguage._IsNamePart(script[end]) || ((end < position) && (script[end] == '.')))) { end++; }
			return ((items.Count == 0) ? null : new SqlCompletionList(replace, Math.Max(end, position) - replace, items));
		}

		List<SqlToken> tokens = all.Where(m => (m.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)) && (m.End <= (ws - start))).ToList();
		bool member = ((tokens.Count > 0) && _IsDot(text, tokens[^1]));

		if(trigger == '.' && (!member)) { return null; }
		if((trigger == ' ') && (!((tokens.Count == 1) && (tokens[0].GetText(text) is "show" or "use") && (ws == position)))) { return null; }

		if(member)
		{
			if(tokens.Count < 2) { return null; }
			_Object? target = _Resolve(text, tokens, tokens.Count - 2, database, language);
			if(target is null) { return null; }
			await _AddMembersAsync(items, target, catalog, language, cancellationToken).ConfigureAwait(false);
		}
		else if((tokens.Count == 1) && (tokens[0].GetText(text) == "show"))
		{
			foreach(string i in _ShowArguments) { items.Add(_Item(i, SqlCompletionItemKind.KEYWORD, _RANK_NAME)); }
		}
		else if((tokens.Count == 1) && (tokens[0].GetText(text) == "use"))
		{
			await _AddDatabasesAsync(items, catalog, cancellationToken).ConfigureAwait(false);
		}
		else
		{
			List<_Frame> frames = _Analyze(text, tokens, database, language);
			_Frame? top = ((frames.Count > 0) ? frames[^1] : null);

			if((top is not null) && (top.Bracket == '{') && top.AtKey)
			{
				await _AddDocumentKeysAsync(items, frames, catalog, cancellationToken).ConfigureAwait(false);
			}
			else if((top is not null) && (top.Bracket == '{') && (top.Key is not null) && (ws < position) && (script[ws] == '$'))
			{
				return null;
			}
			else
			{
				_AddExpression(items, language, ((tokens.Count == 0) && (top is null)));
			}
		}

		return ((items.Count == 0) ? null : new SqlCompletionList(ws, (we - ws), items));
	}
}
