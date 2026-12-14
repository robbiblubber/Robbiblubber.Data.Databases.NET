namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Globalization;
using System.Text.RegularExpressions;

using Robbiblubber.Localization;



/// <summary>This class provides methods for the definitions of views, triggers, events and routines of the MySQL family.</summary>
internal static class _MySqlBaseDefinitions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keyword that makes the definer the current user.</summary>
	internal const string CURRENT_USER = "CURRENT_USER";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Expression of a time literal, for example <c>2030-01-01 12:00:00</c>.</summary>
	private static readonly Regex _TimeLiteral = new(@"^\d{4}-\d{1,2}-\d{1,2}( \d{1,2}:\d{1,2}(:\d{1,2}(\.\d+)?)?)?$", RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the DEFINER clause of a statement.</summary>
	/// <param name="definer">Definer as <c>user@host</c>, <see cref="CURRENT_USER"/>; NULL or empty for the current user.</param>
	/// <returns>Returns the clause with a trailing space, for example <c>DEFINER='app'@'%' </c>; empty if there is no definer.</returns>
	internal static string _GetDefinerClause(string? definer)
	{
		if(string.IsNullOrWhiteSpace(definer)) { return string.Empty; }

		definer = definer.Trim();
		if(string.Equals(definer, CURRENT_USER, StringComparison.OrdinalIgnoreCase)) { return ("DEFINER=" + CURRENT_USER + " "); }

		int n = definer.LastIndexOf('@');
		if(n < 0) { return ("DEFINER=" + MySqlBaseCatalog._Literal(definer) + " "); }
		return ("DEFINER=" + MySqlBaseCatalog._Literal(definer[..n]) + "@" + MySqlBaseCatalog._Literal(definer[(n + 1)..]) + " ");
	}


	/// <summary>Gets why a definer cannot be used.</summary>
	/// <param name="definer">Definer, NULL or empty for the current user.</param>
	/// <returns>Returns the error text, NULL if the definer is valid.</returns>
	internal static string? _GetDefinerError(string? definer)
	{
		if(string.IsNullOrWhiteSpace(definer) || string.Equals(definer.Trim(), CURRENT_USER, StringComparison.OrdinalIgnoreCase)) { return null; }

		int n = definer.Trim().LastIndexOf('@');
		if(n > 0) { return null; }
		return "mysqlbase:definer.error".LookUp("The definer is written as user@host, for example app@localhost.");
	}


	/// <summary>Gets if two definers are the same.</summary>
	/// <param name="a">Definer.</param>
	/// <param name="b">Definer.</param>
	/// <returns>Returns TRUE if they are the same; NULL and empty are the same.</returns>
	internal static bool _SameDefiner(string? a, string? b)
	{
		return string.Equals((a ?? string.Empty).Trim(), (b ?? string.Empty).Trim(), StringComparison.Ordinal);
	}


	/// <summary>Gets the index of the parenthesis that closes a parenthesis.</summary>
	/// <param name="text">Text.</param>
	/// <param name="open">Index of the opening parenthesis.</param>
	/// <returns>Returns the index, -1 if the parenthesis is not closed. Parentheses in quotes and comments do not count.</returns>
	internal static int _FindClosing(string text, int open)
	{
		int depth = 0;
		for(int i = open; i < text.Length; i++)
		{
			char c = text[i];
			if(c is '\'' or '"' or '`') { i = _SkipQuoted(text, i); }
			else if(c == '(') { depth++; }
			else if(c == ')')
			{
				depth--;
				if(depth == 0) { return i; }
			}
		}
		return -1;
	}


	/// <summary>Splits a text at the commas outside of parentheses and quotes.</summary>
	/// <param name="text">Text, for example a parameter list.</param>
	/// <returns>Returns the trimmed parts; empty for an empty text.</returns>
	internal static List<string> _SplitList(string text)
	{
		List<string> rval = [];
		if(string.IsNullOrWhiteSpace(text)) { return rval; }

		int depth = 0, start = 0;
		for(int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			if(c is '\'' or '"' or '`') { i = _SkipQuoted(text, i); }
			else if(c == '(') { depth++; }
			else if(c == ')') { depth--; }
			else if((c == ',') && (depth == 0))
			{
				rval.Add(text[start..i].Trim());
				start = (i + 1);
			}
		}
		rval.Add(text[start..].Trim());
		return rval;
	}


	/// <summary>Reads a name at a position.</summary>
	/// <param name="text">Text.</param>
	/// <param name="pos">Position; it is moved behind the name.</param>
	/// <returns>Returns the unquoted name, empty if there is none.</returns>
	internal static string _ReadName(string text, ref int pos)
	{
		while((pos < text.Length) && char.IsWhiteSpace(text[pos])) { pos++; }
		if(pos >= text.Length) { return string.Empty; }

		if(text[pos] == '`')
		{
			int end = _SkipQuoted(text, pos);
			string rval = text[(pos + 1)..Math.Min(end, text.Length)].Replace("``", "`");
			pos = Math.Min(end + 1, text.Length);
			return rval;
		}

		int start = pos;
		while((pos < text.Length) && (char.IsLetterOrDigit(text[pos]) || (text[pos] is '_' or '$'))) { pos++; }
		return text[start..pos];
	}


	/// <summary>Reads a qualified name at a position: a name or a database and a name.</summary>
	/// <param name="text">Text.</param>
	/// <param name="pos">Position; it is moved behind the name.</param>
	/// <returns>Returns the unquoted name without the database.</returns>
	internal static string _ReadQualifiedName(string text, ref int pos)
	{
		string rval = _ReadName(text, ref pos);
		while((pos < text.Length) && (text[pos] == '.'))
		{
			pos++;
			rval = _ReadName(text, ref pos);
		}
		return rval;
	}


	/// <summary>Gets a time as it is written in SQL.</summary>
	/// <param name="time">Time: a literal such as <c>2030-01-01 12:00:00</c> or an expression such as
	///                    <c>CURRENT_TIMESTAMP + INTERVAL 1 HOUR</c>.</param>
	/// <returns>Returns literals in quotes and expressions as they are.</returns>
	internal static string _Time(string time)
	{
		time = time.Trim();
		return (_TimeLiteral.IsMatch(time) ? MySqlBaseCatalog._Literal(time) : time);
	}


	/// <summary>Gets a time that has been read from the database as text.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the time as <c>yyyy-MM-dd HH:mm:ss</c>, NULL for NULL.</returns>
	internal static string? _TimeText(object? value)
	{
		return value switch
		{
			null => null,
			DateTime d => d.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
			_ => MySqlBaseCatalog._String(value)
		};
	}


	/// <summary>Gets a text without its terminating semicolons and white space.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text.</returns>
	internal static string _TrimStatement(string text)
	{
		text = text.Trim();
		while(text.EndsWith(';')) { text = text[..^1].TrimEnd(); }
		return text;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the index of the quote that ends a quoted text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="start">Index of the opening quote.</param>
	/// <returns>Returns the index of the closing quote, the length of the text if it is not closed. Doubled quotes and
	///          backslashes in strings are skipped.</returns>
	private static int _SkipQuoted(string text, int start)
	{
		char q = text[start];
		for(int i = start + 1; i < text.Length; i++)
		{
			if((text[i] == '\\') && (q != '`')) { i++; continue; }
			if(text[i] != q) { continue; }
			if((i + 1 < text.Length) && (text[i + 1] == q)) { i++; continue; }
			return i;
		}
		return text.Length;
	}
}
