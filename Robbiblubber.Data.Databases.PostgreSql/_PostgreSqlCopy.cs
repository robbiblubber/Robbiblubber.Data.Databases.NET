namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Globalization;
using System.Text;

using Robbiblubber.Localization;



/// <summary>This class turns <c>COPY … FROM STDIN</c> with its data into <c>INSERT</c> statements, for connections without Npgsql,
///          which cannot send the data of <c>COPY</c>.</summary>
/// <remarks><para>The values are sent as text literals, so the server converts them to the types of the columns as <c>COPY</c>
///          does. <c>OVERRIDING SYSTEM VALUE</c> writes identities as <c>COPY</c> does.</para>
///          <para>The text format (as written by pg_dump and <see cref="PostgreSqlExporter"/>) and CSV with its defaults (comma,
///          double quotes, with or without header) are supported; binary and other delimiters, quotes or NULL texts are
///          not.</para></remarks>
internal static class _PostgreSqlCopy
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Options of <c>COPY</c> that are not supported.</summary>
	private static readonly HashSet<string> _Unsupported = new(["BINARY", "DELIMITER", "NULL", "QUOTE", "ESCAPE", "FORCE_QUOTE", "FORCE_NOT_NULL",
																 "FORCE_NULL", "DEFAULT", "WHERE", "PROGRAM", "MATCH"], StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the <c>INSERT</c> statements for <c>COPY … FROM STDIN</c>.</summary>
	/// <param name="command">Command, for example <c>COPY public.t (a, b) FROM stdin</c>.</param>
	/// <param name="data">Data, as <c>COPY</c> reads it in text format or as CSV.</param>
	/// <param name="rowsPerInsert">Number of rows of each statement.</param>
	/// <returns>Returns the statements and the number of rows.</returns>
	/// <exception cref="NotSupportedException">Thrown when the command is no <c>COPY … FROM STDIN</c> in text format or as CSV, or
	///                                         has options that are not supported.</exception>
	internal static (List<string> Statements, int Rows) _ToInserts(string command, string data, int rowsPerInsert = 500)
	{
		ArgumentNullException.ThrowIfNull(command);
		ArgumentNullException.ThrowIfNull(data);

		(string target, bool csv, bool header) = _ReadCommand(command);
		IEnumerable<List<string?>> rows = (csv ? _ReadCsv(data) : _ReadText(data));
		if(header) { rows = rows.Skip(1); }

		string insert = ("INSERT INTO " + target + " OVERRIDING SYSTEM VALUE VALUES");
		List<string> rval = [];
		StringBuilder text = new();
		int count = 0;
		foreach(List<string?> i in rows)
		{
			text.Append(((count % rowsPerInsert) == 0) ? (insert + "\n    (") : ",\n    (");
			text.AppendJoin(", ", i.Select(_Literal)).Append(')');
			count++;

			if((count % rowsPerInsert) == 0)
			{
				rval.Add(text.ToString());
				text.Clear();
			}
		}
		if(text.Length > 0) { rval.Add(text.ToString()); }

		return (rval, count);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a command.</summary>
	/// <param name="command">Command.</param>
	/// <returns>Returns the text between <c>COPY</c> and <c>FROM</c>, if the format is CSV and if CSV has a header.</returns>
	/// <exception cref="NotSupportedException">Thrown when the command is no <c>COPY … FROM STDIN</c> in a supported format.</exception>
	private static (string Target, bool Csv, bool Header) _ReadCommand(string command)
	{
		SqlToken[] tokens = PostgreSqlLanguage.Instance.Tokenize(command).Where(m => m.Kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT)).ToArray();
		string word(int n) => ((n < tokens.Length) ? tokens[n].GetText(command).Trim('\'') : string.Empty);
		int depth = 0, from = -1;
		for(int i = 1; i < tokens.Length; i++)
		{
			string t = word(i);
			if(t == "(") { depth++; }
			else if(t == ")") { depth--; }
			else if((depth == 0) && t.Equals("FROM", StringComparison.OrdinalIgnoreCase)) { from = i; break; }
		}

		bool ok = ((tokens.Length > 2) && word(0).Equals("COPY", StringComparison.OrdinalIgnoreCase) && (from > 1) &&
				   word(from + 1).Equals("STDIN", StringComparison.OrdinalIgnoreCase));
		bool csv = false, header = false;
		for(int i = (from + 2); ok && (i < tokens.Length); i++)
		{
			string t = word(i).ToUpperInvariant();
			if(_Unsupported.Contains(t)) { ok = false; }
			else if(t == "CSV") { csv = true; }
			else if(t == "FORMAT")
			{
				string f = word(++i).ToUpperInvariant();
				if(f == "CSV") { csv = true; }
				else if(f != "TEXT") { ok = false; }
			}
			else if(t == "HEADER")
			{
				string v = word(i + 1).ToUpperInvariant();
				header = !(v is "FALSE" or "OFF" or "0");
				if(v is "TRUE" or "ON" or "1" or "FALSE" or "OFF" or "0") { i++; }
			}
		}
		if(header && (!csv)) { ok = false; }
		if(!ok)
		{
			throw new NotSupportedException("postgresql:copy.error.format".LookUp("Without Npgsql, only COPY … FROM STDIN in text format or CSV is supported."));
		}

		return (command[tokens[1].Start..tokens[from].Start].Trim(), csv, header);
	}


	/// <summary>Reads the rows of data in text format.</summary>
	/// <param name="data">Data.</param>
	/// <returns>Returns the values of each row, NULL for <c>\N</c>.</returns>
	private static IEnumerable<List<string?>> _ReadText(string data)
	{
		foreach(string i in data.Split('\n'))
		{
			string line = i.TrimEnd('\r');
			if(line == "\\.") { yield break; }
			if(line.Length == 0) { continue; }

			yield return line.Split('\t').Select(m => ((m == "\\N") ? null : _Unescape(m))).ToList();
		}
	}


	/// <summary>Reads the rows of data in CSV format.</summary>
	/// <param name="data">Data.</param>
	/// <returns>Returns the values of each row, NULL for an empty value without quotes.</returns>
	private static IEnumerable<List<string?>> _ReadCsv(string data)
	{
		List<string?> row = [];
		StringBuilder value = new();
		bool quoted = false, wasQuoted = false, any = false;

		for(int i = 0; i <= data.Length; i++)
		{
			char c = ((i < data.Length) ? data[i] : '\n');
			if(quoted)
			{
				if(c != '"') { value.Append(c); }
				else if(((i + 1) < data.Length) && (data[i + 1] == '"')) { value.Append('"'); i++; }
				else { quoted = false; }
				continue;
			}

			if(c == '"') { quoted = wasQuoted = any = true; }
			else if(c == ',')
			{
				row.Add((wasQuoted || (value.Length > 0)) ? value.ToString() : null);
				value.Clear();
				wasQuoted = false;
				any = true;
			}
			else if(c == '\n')
			{
				string last = value.ToString().TrimEnd('\r');
				if((row.Count == 0) && (!wasQuoted) && (last == "\\.")) { yield break; }
				if(any || (last.Length > 0))
				{
					row.Add((wasQuoted || (last.Length > 0)) ? last : null);
					yield return row;
				}
				row = [];
				value.Clear();
				wasQuoted = any = false;
			}
			else
			{
				value.Append(c);
				any = any || (c != '\r');
			}
		}
	}


	/// <summary>Removes the escapes of <c>COPY</c> in text format from a value.</summary>
	/// <param name="value">Value with escapes.</param>
	/// <returns>Returns the value.</returns>
	private static string _Unescape(string value)
	{
		if(!value.Contains('\\')) { return value; }

		StringBuilder rval = new();
		for(int i = 0; i < value.Length; i++)
		{
			char c = value[i];
			if((c != '\\') || ((i + 1) >= value.Length))
			{
				rval.Append(c);
				continue;
			}

			char n = value[++i];
			switch(n)
			{
				case 'b': rval.Append('\b'); break;
				case 'f': rval.Append('\f'); break;
				case 'n': rval.Append('\n'); break;
				case 'r': rval.Append('\r'); break;
				case 't': rval.Append('\t'); break;
				case 'v': rval.Append('\v'); break;
				case >= '0' and <= '7':
				{
					int end = i;
					while(((end + 1) < value.Length) && ((end - i) < 2) && (value[end + 1] is >= '0' and <= '7')) { end++; }
					rval.Append((char) Convert.ToInt32(value[i..(end + 1)], 8));
					i = end;
					break;
				}
				case 'x' when (((i + 1) < value.Length) && Uri.IsHexDigit(value[i + 1])):
				{
					int end = (i + 1);
					if(((end + 1) < value.Length) && Uri.IsHexDigit(value[end + 1])) { end++; }
					rval.Append((char) int.Parse(value[(i + 1)..(end + 1)], NumberStyles.HexNumber, CultureInfo.InvariantCulture));
					i = end;
					break;
				}
				default: rval.Append(n); break;
			}
		}

		return rval.ToString();
	}


	/// <summary>Gets the literal of a value.</summary>
	/// <param name="value">Value, NULL for NULL.</param>
	/// <returns>Returns <c>NULL</c> or a string literal; an escape string if the value has a backslash, so that the literal does not
	///          depend on <c>standard_conforming_strings</c>.</returns>
	private static string _Literal(string? value)
	{
		if(value is null) { return "NULL"; }
		return (value.Contains('\\') ? ("E'" + value.Replace("\\", "\\\\").Replace("'", "''") + "'") : ("'" + value.Replace("'", "''") + "'"));
	}
}
