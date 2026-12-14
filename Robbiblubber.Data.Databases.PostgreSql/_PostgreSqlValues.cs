namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Collections;
using System.Globalization;
using System.Text;



/// <summary>This class converts values to the text that PostgreSQL reads as input of a type, for parameters of edits and for
///          <c>COPY</c>.</summary>
/// <remarks>Values are written in the invariant culture and in ISO format, so the server reads them whatever its settings
///          (<c>DateStyle</c>, <c>lc_numeric</c>) are. The server converts the text to the type of the column, as it does with a
///          literal.</remarks>
internal static class _PostgreSqlValues
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the input text of a value.</summary>
	/// <param name="value">Value, not NULL.</param>
	/// <returns>Returns the text: booleans as <c>true</c>/<c>false</c>, numbers in the invariant culture (<c>NaN</c>,
	///          <c>Infinity</c>), dates and times in ISO format (UTC times with <c>+00</c>), time spans as intervals, byte arrays as
	///          <c>\x…</c> and arrays as <c>{…}</c>.</returns>
	internal static string _ToText(object value)
	{
		switch(value)
		{
			case string s:
				return s;
			case bool b:
				return (b ? "true" : "false");
			case byte[] bytes:
				return ("\\x" + Convert.ToHexString(bytes).ToLowerInvariant());
			case float f when (!float.IsFinite(f)):
				return (float.IsNaN(f) ? "NaN" : ((f > 0) ? "Infinity" : "-Infinity"));
			case double d when (!double.IsFinite(d)):
				return (double.IsNaN(d) ? "NaN" : ((d > 0) ? "Infinity" : "-Infinity"));
			case DateTime dt:
				return (dt.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + ((dt.Kind == DateTimeKind.Utc) ? "+00" : string.Empty));
			case DateTimeOffset dto:
				return (dto.ToString("yyyy-MM-dd HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.') + dto.ToString("zzz", CultureInfo.InvariantCulture));
			case DateOnly da:
				return da.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
			case TimeOnly ti:
				return ti.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.');
			case TimeSpan ts:
				return (((ts < TimeSpan.Zero) ? "-" : string.Empty) + ((long) Math.Abs(ts.TotalDays)).ToString(CultureInfo.InvariantCulture) + " days " +
						ts.Duration().ToString(@"hh\:mm\:ss\.FFFFFFF", CultureInfo.InvariantCulture).TrimEnd('.'));
			case Guid g:
				return g.ToString("D");
			case IEnumerable e:
				return _ArrayText(e);
			case IFormattable x:
				return x.ToString(null, CultureInfo.InvariantCulture);
		}
		return (Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty);
	}


	/// <summary>Reads the output text of a one-dimensional array.</summary>
	/// <param name="text">Text, for example <c>{1,"a b",NULL}</c>.</param>
	/// <returns>Returns the elements, NULL for <c>NULL</c>; NULL if the text is no array. Elements of nested arrays are read as
	///          they are written.</returns>
	/// <remarks>Drivers that do not know arrays, such as psqlODBC, return them as text.</remarks>
	internal static List<string?>? _ParseArray(string text)
	{
		text = text.Trim();
		if(text.StartsWith('[') && (text.IndexOf('=') is int eq and > 0)) { text = text[(eq + 1)..].Trim(); }
		if((text.Length < 2) || (text[0] != '{') || (text[^1] != '}')) { return null; }

		List<string?> rval = [];
		if(text.Length == 2) { return rval; }

		StringBuilder item = new();
		bool quoted = false, wasQuoted = false;
		int depth = 0;
		for(int i = 1; i < (text.Length - 1); i++)
		{
			char c = text[i];
			if(quoted)
			{
				if((c == '\\') && ((i + 1) < (text.Length - 1))) { item.Append(text[++i]); }
				else if(c == '"') { quoted = false; }
				else { item.Append(c); }
			}
			else if(c == '"') { quoted = wasQuoted = true; }
			else if(c == '{') { depth++; item.Append(c); }
			else if(c == '}') { depth--; item.Append(c); }
			else if((c == ',') && (depth == 0))
			{
				rval.Add(_Element(item, wasQuoted));
				item.Clear();
				wasQuoted = false;
			}
			else { item.Append(c); }
		}
		rval.Add(_Element(item, wasQuoted));
		return rval;
	}


	/// <summary>Appends a value to a line of <c>COPY</c> in text format.</summary>
	/// <param name="line">Line.</param>
	/// <param name="value">Value, NULL for NULL.</param>
	/// <remarks>NULL is written as <c>\N</c>; backslashes, tabs, line feeds and carriage returns are escaped with a backslash.</remarks>
	internal static void _AppendCopy(StringBuilder line, object? value)
	{
		if((value is null) || (value is DBNull))
		{
			line.Append("\\N");
			return;
		}

		foreach(char i in _ToText(value))
		{
			switch(i)
			{
				case '\\': line.Append("\\\\"); break;
				case '\t': line.Append("\\t"); break;
				case '\n': line.Append("\\n"); break;
				case '\r': line.Append("\\r"); break;
				default: line.Append(i); break;
			}
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets an element of the output text of an array.</summary>
	/// <param name="item">Text of the element.</param>
	/// <param name="quoted">Determines if the element was quoted.</param>
	/// <returns>Returns the element, NULL for an unquoted <c>NULL</c>.</returns>
	private static string? _Element(StringBuilder item, bool quoted)
	{
		string rval = (quoted ? item.ToString() : item.ToString().Trim());
		return (((!quoted) && rval.Equals("NULL", StringComparison.OrdinalIgnoreCase)) ? null : rval);
	}


	/// <summary>Gets the input text of an array.</summary>
	/// <param name="values">Elements.</param>
	/// <returns>Returns the text, for example <c>{"1","a b",NULL}</c>; nested arrays are written as nested braces.</returns>
	private static string _ArrayText(IEnumerable values)
	{
		StringBuilder rval = new("{");
		bool first = true;
		foreach(object? i in values)
		{
			if(!first) { rval.Append(','); }
			first = false;

			if((i is null) || (i is DBNull)) { rval.Append("NULL"); }
			else if((i is IEnumerable) && (i is not string) && (i is not byte[])) { rval.Append(_ArrayText((IEnumerable) i)); }
			else { rval.Append('"').Append(_ToText(i).Replace("\\", "\\\\").Replace("\"", "\\\"")).Append('"'); }
		}
		return rval.Append('}').ToString();
	}
}
