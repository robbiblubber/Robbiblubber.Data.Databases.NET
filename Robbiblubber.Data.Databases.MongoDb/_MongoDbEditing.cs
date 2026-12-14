namespace Robbiblubber.Data.Databases.MongoDb;

using System.Globalization;
using System.Text;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class implements the editing of results of MongoDB: which results can be edited, the statements that write
///          the changes and the conversion of edited texts.</summary>
/// <remarks><para>A result can be edited if it comes from <c>find()</c> on one collection, optionally with a projection that only
///          includes or excludes fields and with cursor methods that do not change the documents (<c>sort</c>, <c>limit</c>,
///          <c>skip</c> …). The fields of the top level are the columns; <c>_id</c> is the key. The column <c>$more</c> with the
///          fields that are no columns is read-only.</para>
///          <para>Changes are written with <c>updateOne({ _id, … }, { $set, $unset })</c>, <c>insertOne</c> and
///          <c>deleteOne({ _id, … })</c>. The filter also holds the original values of the compared fields
///          (<see cref="SqlTableChanges.CheckOriginalValues"/>); <c>null</c> matches a missing field as well. A field set to
///          NULL is removed (<c>$unset</c>); a new document without <c>_id</c> receives a new ObjectId. The written document
///          is read again with an aggregation that returns the fields in the order of the columns.</para>
///          <para>Statements address the collection with its database, for example <c>db.getSiblingDB("shop").people</c>, so
///          that they are right whatever <c>use</c> has chosen in the window.</para></remarks>
internal static class _MongoDbEditing
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Cursor methods that do not change the documents of a result.</summary>
	private static readonly HashSet<string> _CursorMethods = new(["sort", "limit", "skip", "hint", "collation", "comment", "maxTimeMS", "maxAwaitTimeMS",
																  "batchSize", "allowDiskUse", "allowPartialResults", "noCursorTimeout", "pretty", "min",
																  "max"], StringComparer.Ordinal);

	/// <summary>Names of functions that start a value of the shell syntax.</summary>
	private static readonly string[] _ValueFunctions = ["ObjectId(", "ISODate(", "NumberLong(", "NumberInt(", "NumberDecimal(", "UUID(", "BinData(",
														 "HexData(", "Timestamp(", "new Date(", "MinKey", "MaxKey"];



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
		if((token.Kind != SqlTokenKind.STRING) || (token.Length < 2) || (text[token.Start] is not ('"' or '\''))) { return null; }
		string inner = text.Substring(token.Start + 1, token.Length - 2);
		if(!inner.Contains('\\')) { return inner; }
		try { return System.Text.RegularExpressions.Regex.Unescape(inner); } catch(ArgumentException) { return inner; }
	}


	/// <summary>Finds the token that closes a bracket.</summary>
	/// <param name="text">Text.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="open">Index of the opening bracket.</param>
	/// <returns>Returns the index of the closing bracket, -1 if there is none.</returns>
	private static int _FindClosing(string text, List<SqlToken> tokens, int open)
	{
		int depth = 0;
		for(int i = open; i < tokens.Count; i++)
		{
			if(_Is(text, tokens[i], "(") || _Is(text, tokens[i], "[") || _Is(text, tokens[i], "{")) { depth++; }
			else if((_Is(text, tokens[i], ")") || _Is(text, tokens[i], "]") || _Is(text, tokens[i], "}")) && (--depth == 0)) { return i; }
		}
		return -1;
	}


	/// <summary>Reads a string argument in parentheses.</summary>
	/// <param name="text">Text.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="open">Index of the opening parenthesis.</param>
	/// <returns>Returns the string, NULL if the parentheses hold no single string.</returns>
	private static string? _StringArgument(string text, List<SqlToken> tokens, int open)
	{
		if((open + 2 >= tokens.Count) || (!_Is(text, tokens[open + 2], ")") && !_Is(text, tokens[open + 2], "]"))) { return null; }
		return _String(text, tokens[open + 1]);
	}


	/// <summary>Checks a projection: it may only include or exclude fields.</summary>
	/// <param name="text">Text.</param>
	/// <param name="tokens">Tokens.</param>
	/// <param name="start">Index of the first token of the projection.</param>
	/// <param name="end">Index after the last token.</param>
	/// <returns>Returns TRUE if the projection includes or excludes fields only.</returns>
	private static bool _IsPlainProjection(string text, List<SqlToken> tokens, int start, int end)
	{
		if((end - start < 2) || (!_Is(text, tokens[start], "{")) || (!_Is(text, tokens[end - 1], "}"))) { return false; }

		int i = start + 1;
		while(i < end - 1)
		{
			if((i + 2 >= end) || (tokens[i].Kind is not (SqlTokenKind.IDENTIFIER or SqlTokenKind.STRING or SqlTokenKind.KEYWORD)) || (!_Is(text, tokens[i + 1], ":"))) { return false; }

			SqlToken v = tokens[i + 2];
			string s = v.GetText(text);
			if(!((v.Kind == SqlTokenKind.NUMBER) || (s is "true" or "false"))) { return false; }
			i += 3;
			if((i < end - 1) && (!_Is(text, tokens[i++], ","))) { return false; }
		}
		return true;
	}


	/// <summary>Gets the name of a field as a key of a document.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name, in quotes if it is no valid JavaScript name.</returns>
	private static string _Key(string name)
	{
		return (((name.Length > 0) && MongoDbLanguage._IsNameStart(name[0]) && name.All(MongoDbLanguage._IsNamePart)) ? name : MongoDbLanguage._Quote(name));
	}


	/// <summary>Gets the expression of the collection of a table.</summary>
	/// <param name="table">Table.</param>
	/// <returns>Returns the expression with the database, for example <c>db.getSiblingDB("shop").people</c>.</returns>
	/// <exception cref="NotSupportedException">Thrown when the table is no collection of MongoDB.</exception>
	private static string _GetCollection(SqlEditTable table)
	{
		if(table.Item is not MongoDbCollectionItem c) { throw new NotSupportedException("Only collections of MongoDB can be edited."); }
		return ("db.getSiblingDB(" + MongoDbLanguage._Quote(c.Database) + ")" + MongoDbCatalog._GetCollectionAccess(c.Name));
	}


	/// <summary>Gets the aggregation that reads a document by its key and returns fields in a given order.</summary>
	/// <param name="collection">Expression of the collection.</param>
	/// <param name="key">Expression of the key value.</param>
	/// <param name="fields">Names of the fields.</param>
	/// <returns>Returns the aggregation; the fields are named <c>c0</c>, <c>c1</c> … and are <c>null</c> if they are missing.</returns>
	private static string _GetReadQuery(string collection, string key, IReadOnlyList<string> fields)
	{
		StringBuilder rval = new(collection + ".aggregate([{ $match: { _id: " + key + " } }, { $project: { _id: 0");
		for(int i = 0; i < fields.Count; i++)
		{
			string f = fields[i];
			string value = ((MongoDbLanguage._IsNameStart(f.FirstOrDefault()) && (f[0] != '$') && f.All(MongoDbLanguage._IsNamePart))
							? MongoDbLanguage._Quote("$" + f) : ("{ $getField: { field: { $literal: " + MongoDbLanguage._Quote(f) + " }, input: \"$$ROOT\" } }"));
			rval.Append(", c").Append(i.ToString(CultureInfo.InvariantCulture)).Append(": { $ifNull: [").Append(value).Append(", null] }");
		}
		return rval.Append(" } }])").ToString();
	}


	/// <summary>Parses a value of the shell syntax.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the value.</returns>
	/// <exception cref="FormatException">Thrown when the text is no value.</exception>
	internal static BsonValue _ParseBson(string text)
	{
		try
		{
			string t = text.Trim();
			if(t.StartsWith("new Date(", StringComparison.Ordinal)) { t = "ISODate(" + t["new Date(".Length..]; }
			return BsonDocument.Parse("{ \"v\": " + t + " }")["v"];
		}
		catch(Exception ex) when (ex is not OutOfMemoryException) { throw new FormatException(ex.Message, ex); }
	}


	/// <summary>Gets if a text looks like a value of the shell syntax rather than plain text.</summary>
	/// <param name="text">Text, trimmed.</param>
	/// <returns>Returns TRUE for documents, arrays, strings in quotes, numbers, <c>true</c>, <c>false</c> and values like
	///          <c>ObjectId("…")</c>.</returns>
	private static bool _LooksLikeValue(string text)
	{
		if(text.Length == 0) { return false; }
		if(text[0] is '{' or '[' or '"' or '\'') { return true; }
		if(text is "true" or "false") { return true; }
		if(double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out _)) { return true; }
		return _ValueFunctions.Any(m => text.StartsWith(m, StringComparison.Ordinal));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the collection that a statement reads with <c>find()</c>, if its result can be edited.</summary>
	/// <param name="language">Language.</param>
	/// <param name="text">Text of the statement.</param>
	/// <param name="database">Current database of the connection.</param>
	/// <returns>Returns database and collection, NULL if the statement is no <c>find()</c> on a collection whose result can be
	///          edited.</returns>
	internal static (string Database, string Collection)? GetFindTarget(MongoDbLanguage language, string text, string database)
	{
		List<SqlToken> tokens = language._GetSignificantTokens(text);
		if((tokens.Count > 0) && (tokens[^1].Kind == SqlTokenKind.DELIMITER)) { tokens.RemoveAt(tokens.Count - 1); }
		if((tokens.Count < 5) || (tokens[0].Kind != SqlTokenKind.IDENTIFIER) || (tokens[0].GetText(text) != "db")) { return null; }

		string db = database;
		List<string> parts = [];
		int i = 1;
		while(true)
		{
			if(i + 1 >= tokens.Count) { return null; }
			if(_Is(text, tokens[i], "["))
			{
				if(_StringArgument(text, tokens, i) is not string part) { return null; }
				parts.Add(part);
				i += 3;
				continue;
			}
			if((!_Is(text, tokens[i], ".")) || (tokens[i + 1].Kind != SqlTokenKind.IDENTIFIER)) { return null; }

			string name = tokens[i + 1].GetText(text);
			bool call = ((i + 2 < tokens.Count) && _Is(text, tokens[i + 2], "("));
			if(call && (name == "find")) { break; }
			if(call && (name is "getSiblingDB" or "getCollection") && (parts.Count == 0))
			{
				if(_StringArgument(text, tokens, i + 2) is not string arg) { return null; }
				if(name == "getSiblingDB") { db = arg; } else { parts.Add(arg); }
				i += 5;
				continue;
			}
			if(call) { return null; }
			parts.Add(name);
			i += 2;
		}
		if(parts.Count == 0) { return null; }

		int open = i + 2, close = _FindClosing(text, tokens, open);
		if(close < 0) { return null; }

		List<int> commas = [];
		for(int j = open + 1, depth = 0; j < close; j++)
		{
			if(_Is(text, tokens[j], "(") || _Is(text, tokens[j], "[") || _Is(text, tokens[j], "{")) { depth++; }
			else if(_Is(text, tokens[j], ")") || _Is(text, tokens[j], "]") || _Is(text, tokens[j], "}")) { depth--; }
			else if((depth == 0) && _Is(text, tokens[j], ",")) { commas.Add(j); }
		}
		if(commas.Count > 1) { return null; }
		if((commas.Count == 1) && (!_IsPlainProjection(text, tokens, commas[0] + 1, close))) { return null; }

		for(i = close + 1; i < tokens.Count;)
		{
			if((i + 2 >= tokens.Count) || (!_Is(text, tokens[i], ".")) || (!_CursorMethods.Contains(tokens[i + 1].GetText(text))) || (!_Is(text, tokens[i + 2], "("))) { return null; }
			int end = _FindClosing(text, tokens, i + 2);
			if(end < 0) { return null; }
			i = end + 1;
		}
		return (db, string.Join('.', parts));
	}


	/// <summary>Creates the statement that writes a change of a row.</summary>
	/// <param name="language">Language.</param>
	/// <param name="changes">Changes.</param>
	/// <param name="row">Row.</param>
	/// <param name="table">Table.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="ordinals">Positions of the columns that are written.</param>
	/// <returns>Returns the statement.</returns>
	internal static SqlEditStatement CreateStatement(MongoDbLanguage language, SqlTableChanges changes, SqlEditRow row, SqlEditTable table, SqlEditRowState kind,
													 IReadOnlyList<int> ordinals)
	{
		string collection = _GetCollection(table);
		StringBuilder text = new(collection), script = new(collection);
		List<KeyValuePair<string, object?>> parameters = [];

		void append(string s)
		{
			text.Append(s);
			script.Append(s);
		}
		void value(object? v)
		{
			if(v is null)
			{
				append("null");
				return;
			}
			string name = "@p" + parameters.Count.ToString(CultureInfo.InvariantCulture);
			parameters.Add(new(name, v));
			text.Append(name);
			script.Append(language.FormatLiteral(v));
		}
		string field(int ordinal) => (changes.Target.Columns[ordinal].BaseColumn ?? changes.Target.Columns[ordinal].Column.Name);

		bool checks = false;
		void filter(IEnumerable<int> compared)
		{
			append("{ ");
			bool first = true;
			foreach(int k in table.KeyOrdinals)
			{
				if(!first) { append(", "); }
				first = false;
				append(_Key(field(k)) + ": ");
				value(row.Original![k]);
			}
			foreach(int k in compared.Where(m => (!table.KeyOrdinals.Contains(m)) && changes.IsCompared(language, m, row.Original![m])).Distinct())
			{
				append(", " + _Key(field(k)) + ": ");
				value(row.Original![k]);
				checks = true;
			}
			append(" }");
		}

		object? key = null;
		switch(kind)
		{
			case SqlEditRowState.DELETED:
				append(".deleteOne(");
				filter(table.Ordinals);
				append(")");
				break;
			case SqlEditRowState.MODIFIED:
				append(".updateOne(");
				filter(ordinals);
				append(", { ");
				List<int> set = ordinals.Where(m => row[m] is not null).ToList(), unset = ordinals.Where(m => row[m] is null).ToList();
				if(set.Count > 0)
				{
					append("$set: { ");
					for(int i = 0; i < set.Count; i++)
					{
						if(i > 0) { append(", "); }
						append(_Key(field(set[i])) + ": ");
						value(row[set[i]]);
					}
					append(" }");
				}
				if(unset.Count > 0)
				{
					append(((set.Count > 0) ? ", " : string.Empty) + "$unset: { " + string.Join(", ", unset.Select(m => _Key(field(m)) + ": \"\"")) + " }");
				}
				append(" })");
				key = ((table.KeyOrdinals.Count == 1) ? row[table.KeyOrdinals[0]] : null);
				break;
			default:
				append(".insertOne({ ");
				int id = ((table.KeyOrdinals.Count == 1) ? table.KeyOrdinals[0] : -1);
				key = ((id >= 0) ? (row[id] ?? ObjectId.GenerateNewId()) : null);
				bool first = true;
				if(key is not null)
				{
					append(_Key(field(id)) + ": ");
					value(key);
					first = false;
				}
				foreach(int i in ordinals.Where(m => (m != id) && (row[m] is not null)))
				{
					if(!first) { append(", "); }
					first = false;
					append(_Key(field(i)) + ": ");
					value(row[i]);
				}
				append(" })");
				break;
		}

		List<int> returns = ((kind == SqlEditRowState.DELETED) ? [] : table.Ordinals.ToList());
		List<string> names = returns.Select(field).ToList();
		string? query = null;
		List<KeyValuePair<string, object?>> queryParameters = [];
		if((returns.Count > 0) && (key is not null))
		{
			queryParameters.Add(new("@p0", key));
			query = _GetReadQuery(collection, "@p0", names);
		}

		return new SqlEditStatement(row, table, kind, text.ToString(), parameters, script.ToString(), false, returns, query, queryParameters, checks, false, names);
	}


	/// <summary>Creates the query that reads a row by its original key.</summary>
	/// <param name="changes">Changes.</param>
	/// <param name="row">Row.</param>
	/// <param name="table">Table.</param>
	/// <returns>Returns the query and its parameters, NULL if the row is new or the table has no single key.</returns>
	internal static (string Query, IReadOnlyList<KeyValuePair<string, object?>> Parameters)? CreateRowQuery(SqlTableChanges changes, SqlEditRow row, SqlEditTable table)
	{
		if((row.Original is null) || (table.KeyOrdinals.Count != 1)) { return null; }

		List<string> names = table.Ordinals.Select(m => (changes.Target.Columns[m].BaseColumn ?? changes.Target.Columns[m].Column.Name)).ToList();
		return (_GetReadQuery(_GetCollection(table), "@p0", names), [new("@p0", row.Original[table.KeyOrdinals[0]])]);
	}


	/// <summary>Converts a BSON value into the .NET value that the data readers of MongoDB return.</summary>
	/// <param name="value">BSON value.</param>
	/// <returns>Returns the value, NULL for <c>null</c>.</returns>
	internal static object? FromBson(BsonValue value)
	{
		switch(value.BsonType)
		{
			case BsonType.Null:
			case BsonType.Undefined:
				return null;
			case BsonType.Int32: return value.AsInt32;
			case BsonType.Int64: return value.AsInt64;
			case BsonType.Double: return value.AsDouble;
			case BsonType.String: return value.AsString;
			case BsonType.Boolean: return value.AsBoolean;
			case BsonType.ObjectId: return value.AsObjectId;
			case BsonType.Decimal128:
				Decimal128 d = value.AsDecimal128;
				try
				{
					if(!(Decimal128.IsNaN(d) || Decimal128.IsInfinity(d))) { return Decimal128.ToDecimal(d); }
				}
				catch(OverflowException) {}
				return d;
			case BsonType.DateTime:
				BsonDateTime dt = value.AsBsonDateTime;
				if((dt.MillisecondsSinceEpoch >= BsonConstants.DateTimeMinValueMillisecondsSinceEpoch) &&
				   (dt.MillisecondsSinceEpoch <= BsonConstants.DateTimeMaxValueMillisecondsSinceEpoch))
				{
					return dt.ToUniversalTime();
				}
				return dt;
			case BsonType.Binary:
				BsonBinaryData b = value.AsBsonBinaryData;
				if((b.SubType == BsonBinarySubType.UuidStandard) && (b.Bytes.Length == 16)) { return b.ToGuid(GuidRepresentation.Standard); }
				return b.Bytes;
		}
		return value;
	}


	/// <summary>Converts an edited text into a value of a column.</summary>
	/// <param name="text">Text.</param>
	/// <param name="type">.NET type of the column.</param>
	/// <returns>Returns the value, NULL if the type is not handled here.</returns>
	/// <exception cref="FormatException">Thrown when the text is no value of the column.</exception>
	internal static (bool Handled, object? Value) ParseValue(string text, Type type)
	{
		string t = text.Trim();
		if(t.Length == 0) { return (false, null); }
		if(type == typeof(ObjectId))
		{
			if(ObjectId.TryParse(t, out ObjectId oid)) { return (true, oid); }
			if(_ParseBson(t) is BsonObjectId b) { return (true, b.Value); }
			throw new FormatException("mongodb:error.objectid".LookUp("\"$text\" is no ObjectId: 24 hexadecimal digits or ObjectId(\"…\").", ("text", text)));
		}
		if(type == typeof(Decimal128)) { return (true, (Decimal128.TryParse(t, out Decimal128 d) ? d : FromBson(_ParseBson(t)))); }
		if(typeof(BsonValue).IsAssignableFrom(type))
		{
			BsonValue v = _ParseBson(t);
			if(!type.IsInstanceOfType(v)) { throw new FormatException("mongodb:error.value".LookUp("\"$text\" is no value of the type $type.", ("text", text), ("type", type.Name))); }
			return (true, v);
		}
		if(type == typeof(object))
		{
			if(!_LooksLikeValue(t)) { return (true, text); }
			try { return (true, FromBson(_ParseBson(t))); } catch(FormatException) { return (true, text); }
		}
		return (false, null);
	}
}
