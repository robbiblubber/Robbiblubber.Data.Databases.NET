namespace Robbiblubber.Data.Databases.MongoDb;

using System.Globalization;
using System.Text;

using MongoDB.Bson;

using Robbiblubber.Data.MongoDb.Shell;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class describes the command language of MongoDB in rqoon: the shell syntax of mongosh and JavaScript.</summary>
/// <remarks><para><b>Tokens.</b> The language reads JavaScript: comments (<c>//</c>, <c>/* */</c>), strings with <c>'</c>,
///          <c>"</c> and <c>`</c> (as <see cref="SqlTokenKind.STRING"/>), regular expressions (<c>/^A/i</c>, also as
///          <see cref="SqlTokenKind.STRING"/>), numbers, names with <c>$</c> and the operators of JavaScript. Bind variables start
///          with <c>@</c>, as parameters of the shell syntax do.</para>
///          <para><b>Splitting.</b> Statements end at <c>;</c> and, as in JavaScript, at the end of a line, unless the statement
///          goes on: inside brackets, after an operator, before a line that starts with <c>.</c> or an operator, before
///          <c>else</c>, <c>catch</c> and <c>finally</c>, and after the head of <c>if</c>, <c>for</c>, <c>while</c>,
///          <c>switch</c>, <c>catch</c> and of a function. A block of a function or a loop is therefore one statement. A client
///          command (<c>/set</c> …) at the start of a line always starts a statement of its own. A string that is not closed at
///          the end of its line ends the statement there, so that the server reports the error.</para>
///          <para><b>SQL.</b> A statement that starts with <c>SELECT</c> followed by a name, a literal or <c>*</c>, with
///          <c>INSERT INTO</c>, with <c>UPDATE</c> followed by a name and a word, or with <c>DELETE FROM</c> followed by a name is
///          an SQL statement (<see cref="MongoDbProvider.Sql"/>): it ends at <c>;</c>, at an empty line, before a line that
///          starts another SQL statement or at the end of the script, so that it may span lines freely. SELECT is a <see cref="SqlStatementKind.QUERY"/>, the others are
///          <see cref="SqlStatementKind.DML"/>; the verb is the first word.</para>
///          <para><b>Kinds.</b> Statements are classified by the methods they call: writes (<c>insertOne</c>, <c>updateMany</c>,
///          <c>bulkWrite</c> …) are DML, reads (<c>find</c>, <c>aggregate</c>, <c>countDocuments</c>, <c>distinct</c>) queries,
///          <c>createCollection</c>, <c>createIndex</c>, <c>drop</c> and pipelines with <c>$out</c> or <c>$merge</c> DDL, users
///          and roles DCL, and everything else, such as <c>show</c>, <c>use</c> or <c>rs.status()</c>, other statements. A
///          statement that ends with <c>startTransaction()</c>, <c>commitTransaction()</c> or <c>abortTransaction()</c> is
///          transaction control with the verb <c>BEGIN</c>, <c>COMMIT</c> or <c>ROLLBACK</c>.</para>
///          <para><see cref="ISqlLanguage.DataTypes"/> holds the operators with <c>$</c> (<c>$gt</c>, <c>$match</c> …), so that they
///          are colored; the functions are the global functions of the shell and the methods of its objects. Methods are called
///          after a dot (<see cref="HasMethodCalls"/>).</para>
///          <para><b>Auto completion.</b> The language completes scripts itself (<see cref="ISqlCompletionSource"/>): members of
///          databases, collections and cursors after a dot, fields and operators in documents, stages in pipelines; see
///          <see cref="_MongoDbCompletion"/>.</para>
///          <para><b>Editing.</b> Edited results are written with <c>updateOne</c>, <c>insertOne</c> and <c>deleteOne</c>
///          (<see cref="ISqlEditStatementSource"/>); edited texts of documents, arrays and ObjectIds are read in the shell
///          syntax (<see cref="ParseValue"/>). See <see cref="_MongoDbEditing"/>.</para></remarks>
public sealed class MongoDbLanguage: SqlLanguageBase, ISqlLanguage, ISqlCompletionSource, ISqlEditStatementSource, ISqlContextualTokenizer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Verb of statements that begin a transaction.</summary>
	public const string BEGIN_VERB = "BEGIN";

	/// <summary>Verb of statements that commit a transaction.</summary>
	public const string COMMIT_VERB = "COMMIT";

	/// <summary>Verb of statements that roll back a transaction.</summary>
	public const string ROLLBACK_VERB = "ROLLBACK";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static members                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Query operators of the top level of a filter.</summary>
	internal static readonly string[] _QueryOperators = ["$and", "$or", "$nor", "$expr", "$jsonSchema", "$text", "$where", "$comment"];

	/// <summary>Query operators of a field.</summary>
	internal static readonly string[] _FieldOperators =
	[
		"$eq", "$ne", "$gt", "$gte", "$lt", "$lte", "$in", "$nin", "$not", "$exists", "$type", "$mod", "$regex", "$options", "$all", "$elemMatch",
		"$size", "$bitsAllClear", "$bitsAllSet", "$bitsAnyClear", "$bitsAnySet", "$geoIntersects", "$geoWithin", "$near", "$nearSphere"
	];

	/// <summary>Other operators of queries and projections, for example the options of <c>$text</c> and the shapes of geo queries.</summary>
	internal static readonly string[] _OtherQueryOperators =
	[
		"$search", "$language", "$caseSensitive", "$diacriticSensitive", "$box", "$center", "$centerSphere", "$geometry", "$maxDistance",
		"$minDistance", "$polygon", "$slice", "$rand", "$natural"
	];

	/// <summary>Update operators and their modifiers.</summary>
	internal static readonly string[] _UpdateOperators =
	[
		"$set", "$unset", "$inc", "$mul", "$rename", "$min", "$max", "$currentDate", "$setOnInsert", "$addToSet", "$pop", "$pull", "$pullAll",
		"$push", "$each", "$position", "$sort", "$bit"
	];

	/// <summary>Aggregation stages.</summary>
	internal static readonly string[] _StageOperators =
	[
		"$addFields", "$bucket", "$bucketAuto", "$changeStream", "$collStats", "$count", "$densify", "$documents", "$facet", "$fill",
		"$geoNear", "$graphLookup", "$group", "$indexStats", "$limit", "$listSessions", "$lookup", "$match", "$merge", "$out", "$project",
		"$redact", "$replaceRoot", "$replaceWith", "$sample", "$search", "$searchMeta", "$set", "$setWindowFields", "$skip", "$sort",
		"$sortByCount", "$unionWith", "$unset", "$unwind", "$vectorSearch", "$currentOp", "$listLocalSessions", "$planCacheStats"
	];

	/// <summary>Accumulators and window functions.</summary>
	internal static readonly string[] _AccumulatorOperators =
	[
		"$accumulator", "$addToSet", "$avg", "$bottom", "$bottomN", "$count", "$first", "$firstN", "$last", "$lastN", "$max", "$maxN", "$median",
		"$mergeObjects", "$min", "$minN", "$percentile", "$push", "$stdDevPop", "$stdDevSamp", "$sum", "$top", "$topN", "$covariancePop",
		"$covarianceSamp", "$denseRank", "$derivative", "$documentNumber", "$expMovingAvg", "$integral", "$linearFill", "$locf", "$rank", "$shift"
	];

	/// <summary>Expression operators of aggregations.</summary>
	internal static readonly string[] _ExpressionOperators =
	[
		"$abs", "$add", "$ceil", "$divide", "$exp", "$floor", "$ln", "$log", "$log10", "$multiply", "$pow", "$round", "$sqrt", "$subtract",
		"$trunc", "$arrayElemAt", "$arrayToObject", "$concatArrays", "$filter", "$indexOfArray", "$isArray", "$map", "$objectToArray",
		"$range", "$reduce", "$reverseArray", "$zip", "$cmp", "$cond", "$ifNull", "$switch", "$branches", "$case", "$then", "$default",
		"$dateAdd", "$dateDiff", "$dateFromParts", "$dateFromString", "$dateSubtract", "$dateToParts", "$dateToString", "$dateTrunc",
		"$dayOfMonth", "$dayOfWeek", "$dayOfYear", "$hour", "$isoDayOfWeek", "$isoWeek", "$isoWeekYear", "$millisecond", "$minute", "$month",
		"$second", "$week", "$year", "$literal", "$getField", "$setField", "$unsetField", "$let", "$concat", "$indexOfBytes", "$indexOfCP",
		"$ltrim", "$regexFind", "$regexFindAll", "$regexMatch", "$replaceOne", "$replaceAll", "$rtrim", "$split", "$strLenBytes", "$strLenCP",
		"$strcasecmp", "$substr", "$substrBytes", "$substrCP", "$toLower", "$toUpper", "$trim", "$convert", "$toBool", "$toDate",
		"$toDecimal", "$toDouble", "$toInt", "$toLong", "$toObjectId", "$toString", "$toUUID", "$isNumber", "$setDifference", "$setEquals",
		"$setIntersection", "$setIsSubset", "$setUnion", "$allElementsTrue", "$anyElementTrue", "$binarySize", "$bsonSize", "$function",
		"$tsIncrement", "$tsSecond", "$sortArray", "$and", "$or", "$not", "$eq", "$ne", "$gt", "$gte", "$lt", "$lte", "$in", "$size"
	];

	/// <summary>Global functions of the shell and of JavaScript in rqoon.</summary>
	internal static readonly string[] _GlobalFunctions =
	[
		"ObjectId", "ISODate", "Date", "NumberInt", "Int32", "NumberLong", "Long", "NumberDecimal", "Decimal128", "Double", "UUID", "BinData",
		"HexData", "Timestamp", "MinKey", "MaxKey", "DBRef", "RegExp", "Code", "print", "printjson", "sleep", "load", "output"
	];



	/// <summary>Keywords of the SQL statements (<see cref="MongoDbProvider.Sql"/>), colored as keywords in SQL statements.</summary>
	internal static readonly HashSet<string> _SqlKeywords = new(["SELECT", "DISTINCT", "ALL", "FROM", "WHERE", "GROUP", "BY", "HAVING", "ORDER", "ASC",
																 "DESC", "LIMIT", "OFFSET", "FETCH", "FIRST", "NEXT", "ROW", "ROWS", "ONLY", "AND", "OR",
																 "NOT", "IN", "LIKE", "ILIKE", "ESCAPE", "BETWEEN", "IS", "NULL", "MISSING", "TRUE", "FALSE",
																 "AS", "JOIN", "INNER", "LEFT", "OUTER", "ON", "INSERT", "INTO", "VALUES", "UPDATE", "SET",
																 "DELETE"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Functions of the SQL statements.</summary>
	internal static readonly string[] _SqlFunctions =
	[
		"COUNT", "SUM", "AVG", "MIN", "MAX", "UPPER", "LOWER", "LENGTH", "TRIM", "LTRIM", "RTRIM", "SUBSTRING", "CONCAT", "COALESCE", "ABS",
		"ROUND", "FLOOR", "CEIL", "SQRT", "POWER", "MOD", "YEAR", "MONTH", "DAY", "HOUR", "MINUTE", "SECOND", "NOW", "ObjectId"
	];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords of JavaScript and the shell.</summary>
	private static readonly string[] _KeywordList =
	[
		"async", "await", "break", "case", "catch", "class", "const", "continue", "debugger", "default", "delete", "do", "else", "export",
		"extends", "false", "finally", "for", "function", "if", "import", "in", "instanceof", "let", "new", "null", "of", "return", "super",
		"switch", "this", "throw", "true", "try", "typeof", "undefined", "var", "void", "while", "with", "yield", "show", "use"
	];

	/// <summary>Names of objects and values that the shell syntax knows without JavaScript.</summary>
	private static readonly HashSet<string> _ShellNames = new(["db", "rs", "sh", "MinKey", "MaxKey", "true", "false", "null", "undefined", "NaN", "Infinity"],
															  StringComparer.Ordinal);

	/// <summary>Keywords that make a statement JavaScript.</summary>
	private static readonly HashSet<string> _JavaScriptKeywords = new(["async", "await", "break", "class", "const", "continue", "delete", "do", "for",
																	   "function", "if", "let", "new", "return", "switch", "this", "throw", "try",
																	   "typeof", "var", "void", "while", "with", "yield"], StringComparer.Ordinal);

	/// <summary>Methods that write documents.</summary>
	private static readonly HashSet<string> _DmlMethods = new(["insertOne", "insertMany", "insert", "updateOne", "updateMany", "update", "replaceOne",
															   "deleteOne", "deleteMany", "remove", "bulkWrite", "findOneAndUpdate", "findOneAndReplace",
															   "findOneAndDelete", "import"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Methods that read documents and may run in a transaction.</summary>
	private static readonly HashSet<string> _QueryMethods = new(["find", "findOne", "aggregate", "countDocuments", "distinct"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Methods that change the structure.</summary>
	private static readonly HashSet<string> _DdlMethods = new(["createCollection", "createView", "createIndex", "ensureIndex", "createIndexes", "drop",
															   "dropDatabase", "dropIndex", "dropIndexes", "hideIndex", "unhideIndex", "renameCollection",
															   "createSearchIndex", "createSearchIndexes", "dropSearchIndex", "updateSearchIndex",
															   "enableSharding", "shardCollection", "restore", "runCommand", "adminCommand"],
															  StringComparer.OrdinalIgnoreCase);

	/// <summary>Methods that manage users and roles.</summary>
	private static readonly HashSet<string> _DclMethods = new(["createUser", "updateUser", "dropUser", "dropAllUsers", "grantRolesToUser",
															   "revokeRolesFromUser", "changeUserPassword", "createRole", "updateRole", "dropRole",
															   "dropAllRoles", "grantRolesToRole", "revokeRolesFromRole", "grantPrivilegesToRole",
															   "revokePrivilegesFromRole"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Methods that manage a transaction of their own.</summary>
	private static readonly HashSet<string> _SessionMethods = new(["withTransaction", "startTransaction", "commitTransaction", "abortTransaction"],
																  StringComparer.OrdinalIgnoreCase);

	/// <summary>Operators that need a right-hand side, longest first.</summary>
	private static readonly string[] _OperatorList =
	[
		">>>=", "...", "===", "!==", "**=", "<<=", ">>=", ">>>", "&&=", "||=", "??=", "=>", "==", "!=", "<=", ">=", "&&", "||", "??", "?.", "++", "--",
		"+=", "-=", "*=", "/=", "%=", "&=", "|=", "^=", "**", "<<", ">>"
	];

	/// <summary>Keywords after which a statement goes on in the next line.</summary>
	private static readonly HashSet<string> _ContinuingKeywords = new(["else", "do", "new", "typeof", "in", "of", "instanceof", "void", "delete", "await",
																	   "yield", "extends", "case", "function", "class", "const", "let", "var", "async",
																	   "try", "finally"], StringComparer.Ordinal);

	/// <summary>Keywords that continue the statement of the previous line.</summary>
	private static readonly HashSet<string> _ContinuationKeywords = new(["else", "catch", "finally", "in", "of", "instanceof"], StringComparer.Ordinal);

	/// <summary>Keywords before which a <c>/</c> starts a regular expression.</summary>
	private static readonly HashSet<string> _RegexKeywords = new(["return", "typeof", "case", "in", "of", "new", "delete", "void", "throw", "else", "do",
																  "instanceof", "yield", "await"], StringComparer.Ordinal);

	/// <summary>Shared instance.</summary>
	public static readonly MongoDbLanguage Instance = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Names that the shell syntax knows, NULL until needed.</summary>
	private HashSet<string>? _ShellFunctions = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	private MongoDbLanguage(): base("mongodb", _KeywordList, _GetOperators(),
									[.. _GlobalFunctions, .. _ReadSignatures(typeof(MongoDbLanguage).Assembly, "mongodb.functions").Select(m => m.Name), .. _SqlFunctions])
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes a string in double quotes.</summary>
	/// <param name="s">String.</param>
	/// <returns>Returns the string literal.</returns>
	internal static string _Quote(string s)
	{
		StringBuilder rval = new("\"");

		foreach(char c in s)
		{
			switch(c)
			{
				case '"': rval.Append("\\\""); break;
				case '\\': rval.Append("\\\\"); break;
				case '\n': rval.Append("\\n"); break;
				case '\r': rval.Append("\\r"); break;
				case '\t': rval.Append("\\t"); break;
				default:
					if(char.IsControl(c)) { rval.Append("\\u").Append(((int) c).ToString("x4", CultureInfo.InvariantCulture)); }
					else { rval.Append(c); }
					break;
			}
		}
		return rval.Append('"').ToString();
	}


	/// <summary>Gets if a character can start a name.</summary>
	/// <param name="c">Character.</param>
	/// <returns>Returns TRUE if the character can start a name, otherwise returns FALSE.</returns>
	internal static bool _IsNameStart(char c)
	{
		return (char.IsLetter(c) || (c == '_') || (c == '$'));
	}


	/// <summary>Gets if a character can be part of a name.</summary>
	/// <param name="c">Character.</param>
	/// <returns>Returns TRUE if the character can be part of a name, otherwise returns FALSE.</returns>
	internal static bool _IsNamePart(char c)
	{
		return (char.IsLetterOrDigit(c) || (c == '_') || (c == '$'));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the operators with <c>$</c>: query, update, aggregation stages, accumulators and expressions.</summary>
	/// <returns>Returns the operators, each once.</returns>
	private static string[] _GetOperators()
	{
		return [.. new[] { _QueryOperators, _FieldOperators, _OtherQueryOperators, _UpdateOperators, _StageOperators, _AccumulatorOperators, _ExpressionOperators }
					.SelectMany(m => m).Distinct(StringComparer.Ordinal)];
	}


	/// <summary>Gets the position after a string.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position of the opening quote.</param>
	/// <returns>Returns the position after the closing quote; the negated position of the line end or of the end of the text if
	///          the string is not terminated.</returns>
	private static int _SkipString(string text, int position)
	{
		char q = text[position];

		for(int i = position + 1; i < text.Length; i++)
		{
			char c = text[i];

			if(c == '\\') { i++; continue; }
			if(c == q) { return (i + 1); }
			if((q != '`') && ((c == '\n') || (c == '\r'))) { return -i; }
		}
		return -text.Length;
	}


	/// <summary>Gets the position after a number.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position of the first character.</param>
	/// <returns>Returns the position after the number.</returns>
	private static int _SkipNumber(string text, int position)
	{
		int rval = position;

		if((text[rval] == '0') && (rval + 2 < text.Length) && ("xXbBoO".Contains(text[rval + 1])) && char.IsAsciiHexDigit(text[rval + 2]))
		{
			rval += 2;
			while((rval < text.Length) && (char.IsAsciiHexDigit(text[rval]) || (text[rval] == '_'))) { rval++; }
		}
		else
		{
			while((rval < text.Length) && (char.IsAsciiDigit(text[rval]) || (text[rval] == '_'))) { rval++; }
			if((rval < text.Length) && (text[rval] == '.'))
			{
				rval++;
				while((rval < text.Length) && (char.IsAsciiDigit(text[rval]) || (text[rval] == '_'))) { rval++; }
			}
			if((rval < text.Length) && ((text[rval] == 'e') || (text[rval] == 'E')))
			{
				int n = rval + 1;

				if((n < text.Length) && ((text[n] == '+') || (text[n] == '-'))) { n++; }
				if((n < text.Length) && char.IsAsciiDigit(text[n]))
				{
					rval = n;
					while((rval < text.Length) && char.IsAsciiDigit(text[rval])) { rval++; }
				}
			}
		}
		if((rval < text.Length) && (text[rval] == 'n')) { rval++; }
		return rval;
	}


	/// <summary>Gets if a <c>/</c> at a position starts a regular expression, judged by the text before it.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position of the slash.</param>
	/// <returns>Returns TRUE if a regular expression may start, FALSE if the slash divides.</returns>
	private static bool _MayStartRegex(string text, int position)
	{
		int i = position - 1;

		while((i >= 0) && char.IsWhiteSpace(text[i])) { i--; }
		if(i < 0) { return true; }

		char c = text[i];
		if((c == ')') || (c == ']') || (c == '}') || (c == '"') || (c == '\'') || (c == '`')) { return false; }
		if(!_IsNamePart(c)) { return true; }

		int end = i + 1;
		while((i >= 0) && _IsNamePart(text[i])) { i--; }
		return _RegexKeywords.Contains(text[(i + 1)..end]);
	}


	/// <summary>Gets the position after a regular expression.</summary>
	/// <param name="text">Text.</param>
	/// <param name="position">Position of the opening slash.</param>
	/// <returns>Returns the position after the flags, -1 if there is no regular expression at the position.</returns>
	private static int _SkipRegex(string text, int position)
	{
		bool inClass = false;

		for(int i = position + 1; i < text.Length; i++)
		{
			char c = text[i];

			if((c == '\n') || (c == '\r')) { return -1; }
			if(c == '\\') { i++; continue; }
			if(c == '[') { inClass = true; }
			else if(c == ']') { inClass = false; }
			else if((c == '/') && (!inClass))
			{
				if(i == position + 1) { return -1; }

				int rval = i + 1;
				while((rval < text.Length) && char.IsAsciiLetter(text[rval])) { rval++; }
				return rval;
			}
		}
		return -1;
	}


	/// <summary>Gets if a token is an operator with a given text.</summary>
	/// <param name="script">Script.</param>
	/// <param name="token">Token.</param>
	/// <param name="text">Text.</param>
	/// <returns>Returns TRUE if the token is the operator.</returns>
	private static bool _Is(string script, SqlToken token, string text)
	{
		return ((token.Kind == SqlTokenKind.OPERATOR) && (token.Length == text.Length) && (string.CompareOrdinal(script, token.Start, text, 0, text.Length) == 0));
	}


	/// <summary>Gets if a token is a keyword of a set.</summary>
	/// <param name="script">Script.</param>
	/// <param name="token">Token.</param>
	/// <param name="keywords">Keywords.</param>
	/// <returns>Returns TRUE if the token is a keyword of the set.</returns>
	private static bool _IsKeyword(string script, SqlToken token, HashSet<string> keywords)
	{
		return ((token.Kind == SqlTokenKind.KEYWORD) && keywords.Contains(token.GetText(script)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a statement goes on after a line end.</summary>
	/// <param name="script">Script.</param>
	/// <param name="tokens">Significant tokens of the statement so far.</param>
	/// <param name="next">Next significant token.</param>
	/// <param name="headClose">Determines if the last token closes the head of a block statement or of a
	///                         function.</param>
	/// <returns>Returns TRUE if the statement goes on.</returns>
	private static bool _Continues(string script, List<SqlToken> tokens, SqlToken next, bool headClose)
	{
		SqlToken prev = tokens[^1];

		if(headClose) { return true; }
		if(prev.Kind == SqlTokenKind.OPERATOR)
		{
			string p = prev.GetText(script);
			if(p is not (")" or "]" or "}" or "++" or "--")) { return true; }
		}
		if(_IsKeyword(script, prev, _ContinuingKeywords)) { return true; }

		if(next.Kind == SqlTokenKind.OPERATOR)
		{
			string n = next.GetText(script);
			if(n is not ("(" or "[" or "{" or "++" or "--" or "!" or "~" or ")" or "]" or "}")) { return true; }
		}
		if(_IsKeyword(script, next, _ContinuationKeywords)) { return true; }
		if((next.Kind == SqlTokenKind.KEYWORD) && (next.GetText(script) == "while") && (tokens[0].Kind == SqlTokenKind.KEYWORD) && (tokens[0].GetText(script) == "do"))
		{
			return true;
		}
		return false;
	}


	/// <summary>Gets if a closing parenthesis ends the head of a block statement or of a function.</summary>
	/// <param name="script">Script.</param>
	/// <param name="tokens">Significant tokens of the statement so far.</param>
	/// <param name="open">Index of the opening parenthesis.</param>
	/// <returns>Returns TRUE if a body may follow on the next line.</returns>
	private static bool _ClosesHead(string script, List<SqlToken> tokens, int open)
	{
		SqlToken before = tokens[open - 1];

		if(before.Kind == SqlTokenKind.KEYWORD)
		{
			string k = before.GetText(script);
			if(k is "if" or "for" or "with" or "catch" or "switch" or "function") { return true; }
			if(k == "while") { return !((tokens[0].Kind == SqlTokenKind.KEYWORD) && (tokens[0].GetText(script) == "do")); }
			return false;
		}
		return ((before.Kind == SqlTokenKind.IDENTIFIER) && (open > 1) && (tokens[open - 2].Kind == SqlTokenKind.KEYWORD) &&
				(tokens[open - 2].GetText(script) == "function"));
	}


	/// <summary>Gets if a token starts a client command.</summary>
	/// <param name="script">Script.</param>
	/// <param name="token">Token.</param>
	/// <returns>Returns TRUE if the token is the client command prefix followed by a letter.</returns>
	private bool _IsClientCommand(string script, SqlToken token)
	{
		return ((ClientCommandPrefix.Length > 0) && (string.CompareOrdinal(script, token.Start, ClientCommandPrefix, 0, ClientCommandPrefix.Length) == 0) &&
				(token.Start + ClientCommandPrefix.Length < script.Length) && char.IsLetter(script[token.Start + ClientCommandPrefix.Length]));
	}


	/// <summary>Gets the verb of an SQL statement that significant tokens start: <c>SELECT</c> followed by a name, a literal or
	///          <c>*</c>; <c>INSERT INTO</c>; <c>UPDATE</c> followed by a name and a word (<c>SET</c> or an alias);
	///          <c>DELETE FROM</c> followed by a name. Words are compared without case. JavaScript such as <c>select(…)</c>,
	///          <c>select = 1</c> or <c>delete x.y</c> is not taken for SQL.</summary>
	/// <param name="text">Text.</param>
	/// <param name="tokens">The first (up to three) significant tokens.</param>
	/// <returns>Returns SELECT, INSERT, UPDATE or DELETE, NULL if the tokens start no SQL statement.</returns>
	private static string? _GetSqlVerb(string text, IReadOnlyList<SqlToken> tokens)
	{
		bool word(int n) { return ((tokens.Count > n) && (tokens[n].Kind is SqlTokenKind.IDENTIFIER or SqlTokenKind.KEYWORD)); }
		bool name(int n) { return (word(n) || ((tokens.Count > n) && (tokens[n].Kind == SqlTokenKind.STRING))); }
		bool isWord(int n, string s) { return (word(n) && string.Equals(tokens[n].GetText(text), s, StringComparison.OrdinalIgnoreCase)); }

		if(isWord(0, "select"))
		{
			return ((tokens.Count > 1) && (name(1) || (tokens[1].Kind == SqlTokenKind.NUMBER) || _Is(text, tokens[1], "*"))) ? "SELECT" : null;
		}
		if(isWord(0, "insert")) { return (isWord(1, "into") ? "INSERT" : null); }
		if(isWord(0, "update")) { return ((name(1) && word(2)) ? "UPDATE" : null); }
		if(isWord(0, "delete")) { return ((isWord(1, "from") && name(2)) ? "DELETE" : null); }
		return null;
	}


	/// <summary>Reads the next significant tokens.</summary>
	/// <param name="script">Script.</param>
	/// <param name="first">First token (already read).</param>
	/// <param name="position">Position after the first token.</param>
	/// <returns>Returns the first token and up to two following significant tokens.</returns>
	private List<SqlToken> _PeekSignificant(string script, SqlToken first, int position)
	{
		List<SqlToken> rval = [first];
		while((position < script.Length) && (rval.Count < 3))
		{
			_TryReadToken(script, position, out SqlToken t);
			if(t.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)) { rval.Add(t); }
			position = t.End;
		}
		return rval;
	}


	/// <summary>Creates a statement from its significant tokens.</summary>
	/// <param name="script">Script.</param>
	/// <param name="tokens">Significant tokens.</param>
	/// <returns>Returns the statement.</returns>
	private SqlStatement _CreateStatement(string script, List<SqlToken> tokens)
	{
		int start = tokens[0].Start;
		int end = tokens[^1].End;
		string text = script[start..end];
		List<SqlToken> shifted = tokens.Select(m => new SqlToken(m.Kind, m.Start - start, m.Length)).ToList();
		(SqlStatementKind kind, string verb) = _Classify(text, shifted);

		return new(text, start, end - start, kind, verb);
	}


	/// <summary>Gets the names of the calls in a statement.</summary>
	/// <param name="text">Statement text.</param>
	/// <param name="tokens">Significant tokens.</param>
	/// <returns>Returns the names in their order.</returns>
	private static List<string> _GetCalls(string text, IReadOnlyList<SqlToken> tokens)
	{
		List<string> rval = [];

		for(int i = 0; i + 1 < tokens.Count; i++)
		{
			if((tokens[i].Kind is SqlTokenKind.IDENTIFIER or SqlTokenKind.KEYWORD) && _Is(text, tokens[i + 1], "(")) { rval.Add(tokens[i].GetText(text)); }
		}
		return rval;
	}


	/// <summary>Classifies a statement.</summary>
	/// <param name="text">Statement text.</param>
	/// <param name="tokens">Significant tokens; positions refer to the statement text.</param>
	/// <returns>Returns the kind and the verb.</returns>
	private static (SqlStatementKind Kind, string Verb) _Classify(string text, IReadOnlyList<SqlToken> tokens)
	{
		if(_GetSqlVerb(text, tokens) is string sql) { return ((sql == "SELECT") ? SqlStatementKind.QUERY : SqlStatementKind.DML, sql); }

		List<string> calls = _GetCalls(text, tokens);
		string first = ((tokens.Count > 0) ? tokens[0].GetText(text) : string.Empty);

		if((tokens.Count > 0) && (tokens[0].Kind == SqlTokenKind.KEYWORD) && (first is "show" or "use")) { return (SqlStatementKind.OTHER, first.ToUpperInvariant()); }

		if((calls.Count > 0) && _Is(text, tokens[^1], ")"))
		{
			string last = calls[^1];
			bool single = (calls.Count(m => _SessionMethods.Contains(m)) == 1) && (!calls.Any(m => _DmlMethods.Contains(m) || _DdlMethods.Contains(m)));

			if(single && _IsLastCall(text, tokens, last))
			{
				if(string.Equals(last, "startTransaction", StringComparison.OrdinalIgnoreCase)) { return (SqlStatementKind.TRANSACTION, BEGIN_VERB); }
				if(string.Equals(last, "commitTransaction", StringComparison.OrdinalIgnoreCase)) { return (SqlStatementKind.TRANSACTION, COMMIT_VERB); }
				if(string.Equals(last, "abortTransaction", StringComparison.OrdinalIgnoreCase)) { return (SqlStatementKind.TRANSACTION, ROLLBACK_VERB); }
			}
		}

		string? verb;
		if((verb = calls.FirstOrDefault(m => _DmlMethods.Contains(m))) is not null) { return (SqlStatementKind.DML, verb.ToUpperInvariant()); }
		if(tokens.Any(m => (m.Kind == SqlTokenKind.IDENTIFIER) && (m.GetText(text) is "$out" or "$merge")))
		{
			return (SqlStatementKind.DDL, (calls.LastOrDefault(m => _QueryMethods.Contains(m)) ?? "AGGREGATE").ToUpperInvariant());
		}
		if((verb = calls.FirstOrDefault(m => _DdlMethods.Contains(m))) is not null) { return (SqlStatementKind.DDL, verb.ToUpperInvariant()); }
		if((verb = calls.FirstOrDefault(m => _DclMethods.Contains(m))) is not null) { return (SqlStatementKind.DCL, verb.ToUpperInvariant()); }
		if((verb = calls.FirstOrDefault(m => _QueryMethods.Contains(m))) is not null) { return (SqlStatementKind.QUERY, verb.ToUpperInvariant()); }

		return (SqlStatementKind.OTHER, ((calls.Count > 0) ? calls[^1] : first).ToUpperInvariant());
	}


	/// <summary>Gets if a call is the last call of a statement and nothing follows its parentheses.</summary>
	/// <param name="text">Statement text.</param>
	/// <param name="tokens">Significant tokens.</param>
	/// <param name="name">Name of the call.</param>
	/// <returns>Returns TRUE if the statement ends with the call.</returns>
	private static bool _IsLastCall(string text, IReadOnlyList<SqlToken> tokens, string name)
	{
		int depth = 0;

		for(int i = tokens.Count - 1; i >= 0; i--)
		{
			if(_Is(text, tokens[i], ")")) { depth++; }
			else if(_Is(text, tokens[i], "("))
			{
				if(--depth == 0) { return ((i > 0) && (tokens[i - 1].GetText(text) == name)); }
			}
		}
		return false;
	}


	/// <summary>Gets the names that the shell syntax knows.</summary>
	/// <returns>Returns the names.</returns>
	private HashSet<string> _GetShellFunctions()
	{
		return LazyInitializer.EnsureInitialized(ref _ShellFunctions, () =>
		{
			HashSet<string> rval = new(StringComparer.OrdinalIgnoreCase);
			try
			{
				rval.UnionWith(MongoDbMethods.GetObjectNames());
				rval.UnionWith(MongoDbMethods.GetNames(null));
			}
			catch(Exception ex) { ErrorLog.Write(ex, "MongoDB language: shell functions"); }
			return rval;
		});
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the significant tokens of a text, without white space and comments.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the tokens.</returns>
	internal List<SqlToken> _GetSignificantTokens(string text)
	{
		return base.Tokenize(text, 0).Where(m => m.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)).ToList();
	}


	/// <summary>Gets the ranges of the SQL statements of a text.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the ranges (start, end) in their order, empty if the text has no SQL statement.</returns>
	internal List<(int Start, int End)> _GetSqlRanges(string text)
	{
		if(!_MayContainSql(text)) { return []; }
		return Split(text).Where(m => (m.Verb is "SELECT" or "INSERT" or "UPDATE" or "DELETE") && _IsSql(m.Text)).Select(m => (m.Start, m.Start + m.Length)).ToList();
	}


	/// <summary>Gets if a text contains a word that may start an SQL statement (a quick test before <see cref="Split"/>).</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns TRUE if the text contains select, insert, update or delete in any case.</returns>
	private static bool _MayContainSql(string text)
	{
		return (text.Contains("select", StringComparison.OrdinalIgnoreCase) || text.Contains("insert", StringComparison.OrdinalIgnoreCase) ||
				text.Contains("update", StringComparison.OrdinalIgnoreCase) || text.Contains("delete", StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Reads the tokens of a text, with SQL comments (<c>--</c>), keywords and quoted names in SQL statements.</summary>
	/// <param name="text">Text.</param>
	/// <param name="start">Start position.</param>
	/// <param name="ranges">Ranges of the SQL statements.</param>
	/// <returns>Returns the tokens.</returns>
	private IEnumerable<SqlToken> _TokenizeSql(string text, int start, List<(int Start, int End)> ranges)
	{
		int r = 0;
		for(int pos = start; pos < text.Length;)
		{
			while((r < ranges.Count) && (ranges[r].End <= pos)) { r++; }
			bool sql = ((r < ranges.Count) && (ranges[r].Start <= pos));

			if(sql && (text[pos] == '-') && (pos + 1 < text.Length) && (text[pos + 1] == '-'))
			{
				int eol = text.IndexOfAny(['\r', '\n'], pos);
				if(eol < 0) { eol = text.Length; }
				yield return new(SqlTokenKind.COMMENT, pos, eol - pos);
				pos = eol;
				continue;
			}

			if(!_TryReadToken(text, pos, out SqlToken t) || (t.Length == 0)) { t = base.Tokenize(text, pos).First(); }
			if(sql)
			{
				if(t.Kind is SqlTokenKind.IDENTIFIER or SqlTokenKind.KEYWORD)
				{
					bool keyword = (!((t.Start > 0) && (text[t.Start - 1] == '.'))) && _SqlKeywords.Contains(t.GetText(text));
					t = new(keyword ? SqlTokenKind.KEYWORD : SqlTokenKind.IDENTIFIER, t.Start, t.Length);
				}
				else if((t.Kind == SqlTokenKind.STRING) && (text[t.Start] is '"' or '`')) { t = new(SqlTokenKind.QUOTED_IDENTIFIER, t.Start, t.Length); }
			}

			yield return t;
			pos = t.End;
		}
	}


	/// <summary>Gets if a text is an SQL statement (see <see cref="MongoDbLanguage"/>).</summary>
	/// <param name="text">Statement text.</param>
	/// <returns>Returns TRUE if the text starts with SELECT, INSERT, UPDATE or DELETE as SQL.</returns>
	internal bool _IsSql(string text)
	{
		return (_GetSqlVerb(text, _GetSignificantTokens(text)) is not null);
	}


	/// <summary>Gets if a statement needs JavaScript: if it uses names that the shell syntax does not know, such as variables, or
	///          keywords of JavaScript.</summary>
	/// <remarks>Names after a dot and keys of objects do not count; <c>show</c> and <c>use</c> are shell commands.</remarks>
	/// <param name="text">Statement text.</param>
	/// <returns>Returns TRUE if the statement needs JavaScript, FALSE if the shell syntax may understand it.</returns>
	internal bool _NeedsJavaScript(string text)
	{
		List<SqlToken> tokens = _GetSignificantTokens(text);
		if(tokens.Count == 0) { return false; }
		if((tokens[0].Kind == SqlTokenKind.KEYWORD) && (tokens[0].GetText(text) is "show" or "use")) { return false; }

		HashSet<string> functions = _GetShellFunctions();
		for(int i = 0; i < tokens.Count; i++)
		{
			SqlToken t = tokens[i];
			string name = t.GetText(text);

			if(t.Kind == SqlTokenKind.KEYWORD)
			{
				if(_JavaScriptKeywords.Contains(name)) { return true; }
				continue;
			}
			if(t.Kind == SqlTokenKind.OPERATOR)
			{
				if(name is "=" or "=>" or "+=" or "-=" or "++" or "--" or "*=" or "/=" or "`") { return true; }
				continue;
			}
			if((t.Kind == SqlTokenKind.STRING) && (name[0] == '`')) { return true; }
			if(t.Kind != SqlTokenKind.IDENTIFIER) { continue; }

			if((i > 0) && (_Is(text, tokens[i - 1], ".") || _Is(text, tokens[i - 1], "?."))) { continue; }
			if((i + 1 < tokens.Count) && _Is(text, tokens[i + 1], ":") && (i > 0) && (_Is(text, tokens[i - 1], "{") || _Is(text, tokens[i - 1], ","))) { continue; }
			if(_ShellNames.Contains(name) || functions.Contains(name)) { continue; }

			return true;
		}
		return false;
	}


	/// <summary>Analyzes the transaction handling of a statement.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns if the statement manages a transaction of its own (<c>withTransaction</c>, <c>startTransaction</c> …).</returns>
	internal bool _ManagesTransaction(SqlStatement statement)
	{
		if(statement.Kind == SqlStatementKind.TRANSACTION) { return true; }
		return _GetCalls(statement.Text, _GetSignificantTokens(statement.Text)).Any(m => _SessionMethods.Contains(m));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlLanguageBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Bind variables start with <c>@</c>.</remarks>
	protected override string _ParameterPrefixes
	{
		get { return "@"; }
	}


	/// <inheritdoc/>
	protected override IEnumerable<SqlFunctionSignature> _GetSignatures()
	{
		return _ReadSignatures(typeof(MongoDbLanguage).Assembly, "mongodb.functions");
	}


	/// <inheritdoc/>
	/// <remarks>Reads all tokens of JavaScript.</remarks>
	protected override bool _TryReadToken(string text, int position, out SqlToken token)
	{
		int i = position;
		char c = text[i];

		if(char.IsWhiteSpace(c))
		{
			while((i < text.Length) && char.IsWhiteSpace(text[i])) { i++; }
			token = new(SqlTokenKind.WHITESPACE, position, i - position);
			return true;
		}

		if((c == '/') && (i + 1 < text.Length) && (text[i + 1] == '/'))
		{
			while((i < text.Length) && (text[i] != '\n') && (text[i] != '\r')) { i++; }
			token = new(SqlTokenKind.COMMENT, position, i - position);
			return true;
		}

		if((c == '/') && (i + 1 < text.Length) && (text[i + 1] == '*'))
		{
			int end = text.IndexOf("*/", i + 2, StringComparison.Ordinal);
			token = new(SqlTokenKind.COMMENT, position, ((end < 0) ? text.Length : (end + 2)) - position);
			return true;
		}

		if((c == '\'') || (c == '"') || (c == '`'))
		{
			int end = _SkipString(text, i);
			token = ((end < 0) ? new(SqlTokenKind.UNKNOWN, position, Math.Max(-end - position, 1)) : new(SqlTokenKind.STRING, position, end - position));
			return true;
		}

		if((c == '/') && _MayStartRegex(text, i))
		{
			int end = _SkipRegex(text, i);
			if(end > 0)
			{
				token = new(SqlTokenKind.STRING, position, end - position);
				return true;
			}
		}

		if(char.IsAsciiDigit(c) || ((c == '.') && (i + 1 < text.Length) && char.IsAsciiDigit(text[i + 1])))
		{
			token = new(SqlTokenKind.NUMBER, position, _SkipNumber(text, i) - position);
			return true;
		}

		if((c == '@') && (i + 1 < text.Length) && _IsNameStart(text[i + 1]))
		{
			i++;
			while((i < text.Length) && _IsNamePart(text[i])) { i++; }
			token = new(SqlTokenKind.PARAMETER, position, i - position);
			return true;
		}

		if(_IsNameStart(c))
		{
			while((i < text.Length) && _IsNamePart(text[i])) { i++; }
			token = new((Keywords.Contains(text[position..i]) && _KeywordList.Contains(text[position..i], StringComparer.Ordinal)) ? SqlTokenKind.KEYWORD : SqlTokenKind.IDENTIFIER,
						position, i - position);
			return true;
		}

		if(c == ';')
		{
			token = new(SqlTokenKind.DELIMITER, position, 1);
			return true;
		}

		foreach(string j in _OperatorList)
		{
			if(string.CompareOrdinal(text, i, j, 0, j.Length) != 0) { continue; }
			if((j == "?.") && (i + 2 < text.Length) && char.IsAsciiDigit(text[i + 2])) { continue; }

			token = new(SqlTokenKind.OPERATOR, position, j.Length);
			return true;
		}

		token = new(SqlTokenKind.OPERATOR, position, 1);
		return true;
	}


	/// <inheritdoc/>
	/// <remarks>Names are valid JavaScript names.</remarks>
	protected override bool _NeedsQuotes(string name)
	{
		if((name.Length == 0) || (!_IsNameStart(name[0]))) { return true; }
		if(!name.All(_IsNamePart)) { return true; }
		return _KeywordList.Contains(name, StringComparer.Ordinal);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlLanguage                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns <c>@</c>.</remarks>
	public override string BindPrefixes
	{
		get { return "@"; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns the shell commands and the keywords that start statements in JavaScript.</remarks>
	public override IReadOnlyList<string> StatementKeywords
	{
		get { return ["show", "use", "const", "let", "var", "function", "if", "for", "while", "do", "try", "switch", "class"]; }
	}


	/// <inheritdoc/>
	/// <remarks><para>If the previous or the new text may contain SQL, the whole text is read again: a change can turn statements
	///          before and after it into SQL or back (where a statement ends depends on the text before it), and it can open or close
	///          a block comment.</para>
	///          <para>Otherwise the tokens are read again from the start of the line, because a <c>/</c> before the change starts a
	///          regular expression only if the line holds a closing <c>/</c>, up to the next empty line and the first character after
	///          it, because a <c>/</c> after the change starts a regular expression or divides depending on the text before
	///          it.</para></remarks>
	public (int Start, int End) GetContext(string previous, string text, int start, int end)
	{
		ArgumentNullException.ThrowIfNull(previous);
		ArgumentNullException.ThrowIfNull(text);
		if(_MayContainSql(previous) || _MayContainSql(text)) { return (0, text.Length); }

		start = Math.Clamp(start, 0, text.Length);
		end = Math.Clamp(end, start, text.Length);
		int s = ((start == 0) ? 0 : (text.LastIndexOf('\n', start - 1) + 1));

		for(int i = end; i < text.Length; i++)
		{
			if(text[i] != '\n') { continue; }
			int k = i + 1;
			while((k < text.Length) && (text[k] is ' ' or '\t' or '\r')) { k++; }
			if((k < text.Length) && (text[k] == '\n'))
			{
				while((k < text.Length) && char.IsWhiteSpace(text[k])) { k++; }
				return (s, Math.Min(k + 1, text.Length));
			}
		}
		return (s, text.Length);
	}


	/// <inheritdoc/>
	/// <remarks>In SQL statements, <c>--</c> starts a comment, SQL keywords (<c>SELECT</c>, <c>FROM</c>, <c>JOIN</c> …) are
	///          keywords in any case (but not directly after a dot), other names are names and names in double quotes or backticks are
	///          quoted names.</remarks>
	public override IEnumerable<SqlToken> Tokenize(string text, int start)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentOutOfRangeException.ThrowIfNegative(start);
		ArgumentOutOfRangeException.ThrowIfGreaterThan(start, text.Length);

		List<(int Start, int End)> ranges = _GetSqlRanges(text);
		return ((ranges.Count == 0) ? base.Tokenize(text, start) : _TokenizeSql(text, start, ranges));
	}


	/// <inheritdoc/>
	/// <remarks>Statements end at <c>;</c> and at line ends where JavaScript would end them, see <see cref="MongoDbLanguage"/>.</remarks>
	public override IReadOnlyList<SqlStatement> Split(string script)
	{
		ArgumentNullException.ThrowIfNull(script);

		List<SqlStatement> rval = [];
		List<SqlToken> tokens = [];
		Stack<int> opens = [];
		bool newline = false, headClose = false, sql = false;

		for(int pos = 0; pos < script.Length;)
		{
			_TryReadToken(script, pos, out SqlToken t);
			pos = t.End;

			if((t.Kind == SqlTokenKind.WHITESPACE) || (t.Kind == SqlTokenKind.COMMENT))
			{
				if(script.AsSpan(t.Start, t.Length).ContainsAny('\n', '\r')) { newline = true; }
				if(sql && (t.Kind == SqlTokenKind.WHITESPACE) && (script.AsSpan(t.Start, t.Length).Count('\n') > 1))
				{
					rval.Add(_CreateStatement(script, tokens));
					tokens.Clear();
					sql = false;
				}
				continue;
			}

			if(sql)
			{
				if(newline && _IsClientCommand(script, t))
				{
					rval.Add(_CreateStatement(script, tokens));
					tokens.Clear();
					sql = false;
				}
				else if(newline && (_GetSqlVerb(script, _PeekSignificant(script, t, pos)) is not null))
				{
					rval.Add(_CreateStatement(script, tokens));
					tokens.Clear();
					tokens.Add(t);
					newline = false;
					continue;
				}
				else if(t.Kind == SqlTokenKind.DELIMITER)
				{
					rval.Add(_CreateStatement(script, tokens));
					tokens.Clear();
					sql = false;
					newline = false;
					continue;
				}
				else
				{
					tokens.Add(t);
					newline = false;
					continue;
				}
			}

			if(newline && (opens.Count == 0) && (tokens.Count > 0) && _IsClientCommand(script, t))
			{
				rval.Add(_CreateStatement(script, tokens));
				tokens.Clear();
			}

			if(tokens.Count == 0)
			{
				newline = false;
				if(t.Kind == SqlTokenKind.DELIMITER) { continue; }

				if((_GetSqlVerb(script, _PeekSignificant(script, t, pos)) is not null))
				{
					tokens.Add(t);
					opens.Clear();
					sql = true;
					continue;
				}

				if(_IsClientCommand(script, t))
				{
					int eol = script.IndexOfAny(['\r', '\n'], t.Start);
					pos = ((eol < 0) ? script.Length : eol);

					foreach(SqlStatement j in base.Split(script[t.Start..pos]))
					{
						rval.Add(new SqlStatement(j.Text, j.Start + t.Start, j.Length, j.Kind, j.Verb) { SqlOffset = j.SqlOffset });
					}
					continue;
				}
			}
			else if(newline && (opens.Count == 0) && (!_Continues(script, tokens, t, headClose)))
			{
				rval.Add(_CreateStatement(script, tokens));
				tokens.Clear();
				if(t.Kind == SqlTokenKind.DELIMITER) { newline = false; continue; }
				if((_GetSqlVerb(script, _PeekSignificant(script, t, pos)) is not null))
				{
					tokens.Add(t);
					opens.Clear();
					newline = false;
					sql = true;
					continue;
				}
			}
			newline = false;

			if((t.Kind == SqlTokenKind.DELIMITER) && (opens.Count == 0))
			{
				if(tokens.Count > 0) { rval.Add(_CreateStatement(script, tokens)); }
				tokens.Clear();
				headClose = false;
				continue;
			}

			tokens.Add(t);
			headClose = false;
			if((t.Kind == SqlTokenKind.UNKNOWN) && (script[t.Start] is '\'' or '"')) { opens.Clear(); }
			if(t.Kind != SqlTokenKind.OPERATOR) { continue; }

			string op = t.GetText(script);
			if(op is "(" or "[" or "{") { opens.Push(tokens.Count - 1); }
			else if((op is ")" or "]" or "}") && (opens.Count > 0))
			{
				int open = opens.Pop();
				if((op == ")") && (opens.Count == 0) && (open > 0)) { headClose = _ClosesHead(script, tokens, open); }
			}
		}

		if(tokens.Count > 0) { rval.Add(_CreateStatement(script, tokens)); }
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>Names that are no valid JavaScript names are written as strings.</remarks>
	public override string QuoteIdentifier(string name)
	{
		ArgumentNullException.ThrowIfNull(name);
		return (_NeedsQuotes(name) ? _Quote(name) : name);
	}


	/// <inheritdoc/>
	/// <remarks>Parts that are no valid JavaScript names are written in brackets, for example <c>db["my collection"]</c>.</remarks>
	public override string QuoteQualifiedName(params string[] parts)
	{
		ArgumentNullException.ThrowIfNull(parts);
		if(parts.Length == 0) { throw new ArgumentException("At least one name part is required.", nameof(parts)); }

		StringBuilder rval = new(QuoteIdentifier(parts[0]));
		foreach(string i in parts.Skip(1))
		{
			if(_NeedsQuotes(i)) { rval.Append('[').Append(_Quote(i)).Append(']'); }
			else { rval.Append('.').Append(i); }
		}
		return rval.ToString();
	}


	/// <inheritdoc/>
	/// <remarks>Returns the expression; it is evaluated by the shell syntax or JavaScript.</remarks>
	public override string GetExpressionQuery(string expression)
	{
		ArgumentNullException.ThrowIfNull(expression);
		return expression;
	}


	/// <inheritdoc/>
	/// <remarks>Writes values in the shell syntax: strings in double quotes, <c>ISODate("…")</c>, <c>NumberLong("…")</c>,
	///          <c>NumberDecimal("…")</c>, <c>BinData(0, "…")</c>, <c>UUID("…")</c> and BSON values as relaxed Extended JSON.</remarks>
	public override string FormatLiteral(object? value)
	{
		switch(value)
		{
			case null:
			case DBNull:
			case BsonNull:
				return "null";
			case string s:
				return _Quote(s);
			case char c:
				return _Quote(c.ToString());
			case bool b:
				return (b ? "true" : "false");
			case byte[] bytes:
				return "BinData(0, \"" + Convert.ToBase64String(bytes) + "\")";
			case Guid g:
				return "UUID(\"" + g.ToString("D") + "\")";
			case float f when (!float.IsFinite(f)):
			case double d when (!double.IsFinite(d)):
				double x = Convert.ToDouble(value, CultureInfo.InvariantCulture);
				return (double.IsNaN(x) ? "NaN" : ((x > 0) ? "Infinity" : "-Infinity"));
			case Enum e:
				return Convert.ToInt64(e, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
			case long l when ((l < int.MinValue) || (l > int.MaxValue)):
				return "NumberLong(\"" + l.ToString(CultureInfo.InvariantCulture) + "\")";
			case ulong ul when (ul > int.MaxValue):
				return "NumberLong(\"" + ul.ToString(CultureInfo.InvariantCulture) + "\")";
			case decimal m:
				return "NumberDecimal(\"" + m.ToString(CultureInfo.InvariantCulture) + "\")";
			case sbyte or byte or short or ushort or int or uint or long or ulong:
				return Convert.ToString(value, CultureInfo.InvariantCulture)!;
			case float f:
				return f.ToString("R", CultureInfo.InvariantCulture);
			case double d:
				return d.ToString("R", CultureInfo.InvariantCulture);
			case DateTime dt:
				return "ISODate(\"" + ((dt.Kind == DateTimeKind.Unspecified) ? DateTime.SpecifyKind(dt, DateTimeKind.Utc) : dt.ToUniversalTime()).ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture) + "\")";
			case DateTimeOffset dto:
				return "ISODate(\"" + dto.UtcDateTime.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture) + "\")";
			case DateOnly da:
				return "ISODate(\"" + da.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00.000Z\")";
			case ObjectId oid:
				return "ObjectId(\"" + oid.ToString() + "\")";
			case Decimal128 d128:
				return "NumberDecimal(\"" + d128.ToString() + "\")";
			case BsonValue bv:
				return _MongoDbShellWriter.Write(bv);
		}
		throw new NotSupportedException($"Values of type {value.GetType().FullName} cannot be written as literals.");
	}


	/// <inheritdoc/>
	/// <remarks>MongoDB has no savepoints.</remarks>
	public override string? GetSavepointStatement(string name)
	{
		return null;
	}


	/// <inheritdoc/>
	/// <remarks>MongoDB has no savepoints.</remarks>
	public override string? GetRollbackToSavepointStatement(string name)
	{
		return null;
	}


	/// <inheritdoc/>
	/// <remarks>MongoDB has no savepoints.</remarks>
	public override string? GetReleaseSavepointStatement(string name)
	{
		return null;
	}


	/// <inheritdoc/>
	/// <remarks>Methods of the shell objects are called after a dot, for example <c>db.people.find()</c>.</remarks>
	public bool HasMethodCalls
	{
		get { return true; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>Shell</c>: the statements are commands of the MongoDB shell.</remarks>
	public string? StatementsTitle
	{
		get { return "mongodb:language.statements".LookUp("Shell"); }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>//</c>, the line comment of JavaScript.</remarks>
	public string LineCommentPrefix
	{
		get { return "//"; }
	}


	/// <inheritdoc/>
	/// <remarks>Returns <c>Sort:</c>.</remarks>
	public string? TableOrderLabel
	{
		get { return "mongodb:editor.order".LookUp("&Sort:"); }
	}


	/// <inheritdoc/>
	/// <remarks>The filter is a query document (see <see cref="MongoDbInterpreter.GetTableQueryAsync"/>).</remarks>
	public string? TableFilterHint
	{
		get { return "mongodb:editor.filter.tip".LookUp("Query document, for example { age: { $gt: 30 } }; the braces may be left out. Enter reads the documents."); }
	}


	/// <inheritdoc/>
	/// <remarks>The order is a sort document or fields with <c>ASC</c> and <c>DESC</c>.</remarks>
	public string? TableOrderHint
	{
		get
		{
			return "mongodb:editor.order.tip".LookUp("Sort document, for example { name: 1, age: -1 }, or fields as in name, age DESC; a click on a column header sorts by the field. Enter reads the documents.");
		}
	}


	/// <inheritdoc/>
	/// <remarks>Texts of ObjectId columns are 24 hexadecimal digits or <c>ObjectId("…")</c>; texts of columns with documents or
	///          arrays are read in the shell syntax (<c>{ city: "Wien" }</c>, <c>[1, 2]</c>). In columns with values of several
	///          types, a text that looks like a value of the shell syntax (a document, an array, a string in quotes, a number,
	///          <c>true</c>, <c>false</c> or <c>ObjectId("…")</c> …) becomes that value, any other text a string.</remarks>
	public override object? ParseValue(string text, SqlColumn column, IFormatProvider? provider = null)
	{
		ArgumentNullException.ThrowIfNull(text);
		ArgumentNullException.ThrowIfNull(column);

		(bool handled, object? value) = _MongoDbEditing.ParseValue(text, (Nullable.GetUnderlyingType(column.Type) ?? column.Type));
		return (handled ? value : base.ParseValue(text, column, provider));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	// [interface] ISqlCompletionSource                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////


	/// <inheritdoc/>
	/// <remarks>See <see cref="_MongoDbCompletion"/>.</remarks>
	public ValueTask<SqlCompletionList?> GetCompletionsAsync(string script, int position, SqlCatalogCache? catalog, char? trigger,
															 string? database = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(script);
		return _MongoDbCompletion.GetAsync(this, script, position, catalog, trigger, database, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlEditStatementSource                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Creates <c>updateOne</c>, <c>insertOne</c> and <c>deleteOne</c>; see <see cref="_MongoDbEditing"/>.</remarks>
	public SqlEditStatement CreateEditStatement(SqlTableChanges changes, SqlEditRow row, SqlEditTable table, SqlEditRowState kind, IReadOnlyList<int> ordinals)
	{
		ArgumentNullException.ThrowIfNull(changes);
		ArgumentNullException.ThrowIfNull(row);
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(ordinals);

		return _MongoDbEditing.CreateStatement(this, changes, row, table, kind, ordinals);
	}


	/// <inheritdoc/>
	/// <remarks>Creates an aggregation that matches the original <c>_id</c> and returns the fields in the order of the
	///          columns.</remarks>
	public (string Query, IReadOnlyList<KeyValuePair<string, object?>> Parameters)? CreateRowQuery(SqlTableChanges changes, SqlEditRow row, SqlEditTable table)
	{
		ArgumentNullException.ThrowIfNull(changes);
		ArgumentNullException.ThrowIfNull(row);
		ArgumentNullException.ThrowIfNull(table);

		return _MongoDbEditing.CreateRowQuery(changes, row, table);
	}
}
