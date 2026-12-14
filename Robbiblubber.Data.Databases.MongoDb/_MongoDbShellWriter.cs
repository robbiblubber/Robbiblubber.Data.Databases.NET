namespace Robbiblubber.Data.Databases.MongoDb;

using System.Globalization;
using System.Text;

using MongoDB.Bson;



/// <summary>This class writes BSON values in the syntax of the shell, for definitions and literals.</summary>
/// <remarks><para>Names of fields are written without quotes where JavaScript allows it (<c>{ name: 1 }</c>), other names in
///          double quotes. Special types are written as in mongosh: <c>ObjectId("…")</c>, <c>ISODate("…")</c>,
///          <c>NumberLong("…")</c>, <c>NumberDecimal("…")</c>, <c>UUID("…")</c>, <c>BinData(…)</c>, <c>Timestamp(…)</c>,
///          regular expressions as <c>/…/i</c>.</para>
///          <para>Written indented, a document or an array that does not fit in one line of
///          <see cref="_LINE_LENGTH"/> characters gets one line per element.</para></remarks>
internal static class _MongoDbShellWriter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum length of a document or array that is written in one line.</summary>
	private const int _LINE_LENGTH = 100;

	/// <summary>Indentation of a level.</summary>
	private const string _INDENT = "  ";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes a value in one line.</summary>
	/// <param name="value">Value.</param>
	/// <param name="text">Text.</param>
	private static void _WriteLine(BsonValue value, StringBuilder text)
	{
		switch(value)
		{
			case BsonDocument d:
				if(d.ElementCount == 0) { text.Append("{}"); return; }
				text.Append("{ ");
				bool first = true;
				foreach(BsonElement i in d)
				{
					if(!first) { text.Append(", "); }
					first = false;
					text.Append(WriteName(i.Name)).Append(": ");
					_WriteLine(i.Value, text);
				}
				text.Append(" }");
				return;
			case BsonArray a:
				text.Append('[');
				for(int i = 0; i < a.Count; i++)
				{
					if(i > 0) { text.Append(", "); }
					_WriteLine(a[i], text);
				}
				text.Append(']');
				return;
		}
		text.Append(Format(value));
	}


	/// <summary>Writes a value indented.</summary>
	/// <param name="value">Value.</param>
	/// <param name="text">Text.</param>
	/// <param name="level">Level of indentation of the line the value starts in.</param>
	private static void _WriteIndented(BsonValue value, StringBuilder text, int level)
	{
		StringBuilder line = new();
		_WriteLine(value, line);
		if((line.Length + (level * _INDENT.Length) <= _LINE_LENGTH) || (value is not (BsonDocument or BsonArray)))
		{
			text.Append(line);
			return;
		}

		string inner = string.Concat(Enumerable.Repeat(_INDENT, level + 1)), outer = string.Concat(Enumerable.Repeat(_INDENT, level));
		if(value is BsonDocument d)
		{
			text.Append("{\n");
			int n = 0;
			foreach(BsonElement i in d)
			{
				text.Append(inner).Append(WriteName(i.Name)).Append(": ");
				_WriteIndented(i.Value, text, level + 1);
				text.Append((++n < d.ElementCount) ? ",\n" : "\n");
			}
			text.Append(outer).Append('}');
			return;
		}

		BsonArray a = (BsonArray) value;
		text.Append("[\n");
		for(int i = 0; i < a.Count; i++)
		{
			text.Append(inner);
			_WriteIndented(a[i], text, level + 1);
			text.Append((i + 1 < a.Count) ? ",\n" : "\n");
		}
		text.Append(outer).Append(']');
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes a value.</summary>
	/// <param name="value">Value.</param>
	/// <param name="indented">Determines if long documents and arrays are written in several lines.</param>
	/// <param name="level">Level of indentation of the line the value starts in.</param>
	/// <returns>Returns the text.</returns>
	internal static string Write(BsonValue value, bool indented = false, int level = 0)
	{
		ArgumentNullException.ThrowIfNull(value);

		StringBuilder rval = new();
		if(indented) { _WriteIndented(value, rval, level); } else { _WriteLine(value, rval); }
		return rval.ToString();
	}


	/// <summary>Writes the name of a field.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name, in quotes if it is no JavaScript name.</returns>
	internal static string WriteName(string name)
	{
		if((name.Length > 0) && MongoDbLanguage._IsNameStart(name[0]) && name.All(MongoDbLanguage._IsNamePart)) { return name; }
		return MongoDbLanguage._Quote(name);
	}


	/// <summary>Writes a value that is no document or array.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the text.</returns>
	internal static string Format(BsonValue value)
	{
		switch(value.BsonType)
		{
			case BsonType.Document:
			case BsonType.Array:
				return Write(value);
			case BsonType.Null:
			case BsonType.Undefined:
				return "null";
			case BsonType.String:
				return MongoDbLanguage._Quote(value.AsString);
			case BsonType.Boolean:
				return (value.AsBoolean ? "true" : "false");
			case BsonType.Int32:
				return value.AsInt32.ToString(CultureInfo.InvariantCulture);
			case BsonType.Int64:
				return "NumberLong(\"" + value.AsInt64.ToString(CultureInfo.InvariantCulture) + "\")";
			case BsonType.Double:
				double d = value.AsDouble;
				if(double.IsNaN(d)) { return "NaN"; }
				if(double.IsInfinity(d)) { return ((d > 0) ? "Infinity" : "-Infinity"); }
				return d.ToString("R", CultureInfo.InvariantCulture);
			case BsonType.Decimal128:
				return "NumberDecimal(\"" + value.AsDecimal128.ToString() + "\")";
			case BsonType.ObjectId:
				return "ObjectId(\"" + value.AsObjectId.ToString() + "\")";
			case BsonType.DateTime:
				DateTime t = value.ToUniversalTime();
				return "ISODate(\"" + t.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture) + "\")";
			case BsonType.Timestamp:
				BsonTimestamp ts = value.AsBsonTimestamp;
				return "Timestamp(" + ts.Timestamp.ToString(CultureInfo.InvariantCulture) + ", " + ts.Increment.ToString(CultureInfo.InvariantCulture) + ")";
			case BsonType.RegularExpression:
				BsonRegularExpression r = value.AsBsonRegularExpression;
				return "/" + ((r.Pattern.Length == 0) ? "(?:)" : r.Pattern.Replace("/", "\\/")) + "/" + r.Options;
			case BsonType.Binary:
				BsonBinaryData b = value.AsBsonBinaryData;
				if((b.SubType == BsonBinarySubType.UuidStandard) && (b.Bytes.Length == 16)) { return "UUID(\"" + b.ToGuid(GuidRepresentation.Standard).ToString("D") + "\")"; }
				return "BinData(" + ((int) b.SubType).ToString(CultureInfo.InvariantCulture) + ", \"" + Convert.ToBase64String(b.Bytes) + "\")";
			case BsonType.MinKey:
				return "MinKey";
			case BsonType.MaxKey:
				return "MaxKey";
			case BsonType.JavaScript:
			case BsonType.JavaScriptWithScope:
				return "Code(" + MongoDbLanguage._Quote(value.AsBsonJavaScript.Code) + ")";
			case BsonType.Symbol:
				return MongoDbLanguage._Quote(value.AsBsonSymbol.Name);
		}
		return value.ToJson();
	}
}
