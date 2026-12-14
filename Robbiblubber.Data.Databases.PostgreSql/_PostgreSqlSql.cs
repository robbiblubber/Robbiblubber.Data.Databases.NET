namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class provides methods to read parts of SQL that PostgreSQL returns, such as <c>pg_get_indexdef</c> and
///          <c>pg_get_triggerdef</c>.</summary>
internal static class _PostgreSqlSql
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds the parenthesis that closes a parenthesis; quoted text is skipped.</summary>
	/// <param name="text">Text.</param>
	/// <param name="start">Position of the opening parenthesis.</param>
	/// <returns>Returns the position of the closing parenthesis, -1 if there is none.</returns>
	internal static int _FindClose(string text, int start)
	{
		int depth = 0;
		for(int i = start; i < text.Length; i++)
		{
			char c = text[i];
			if(c is '\'' or '"')
			{
				i = _SkipQuoted(text, i);
				continue;
			}
			if(c == '(') { depth++; }
			else if((c == ')') && (--depth == 0)) { return i; }
		}
		return -1;
	}


	/// <summary>Splits a list at the commas that are not inside parentheses or quotes.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the trimmed elements.</returns>
	internal static List<string> _Split(string text)
	{
		List<string> rval = [];
		int depth = 0, last = 0;
		for(int i = 0; i < text.Length; i++)
		{
			char c = text[i];
			if(c is '\'' or '"')
			{
				i = _SkipQuoted(text, i);
				continue;
			}
			if(c == '(') { depth++; }
			else if(c == ')') { depth--; }
			else if((c == ',') && (depth == 0))
			{
				rval.Add(text[last..i].Trim());
				last = (i + 1);
			}
		}
		if(text[last..].Trim().Length > 0) { rval.Add(text[last..].Trim()); }

		return rval;
	}


	/// <summary>Removes one pair of parentheses around a text, if they enclose all of it.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text without the parentheses.</returns>
	internal static string _Unwrap(string text)
	{
		text = text.Trim();
		if(text.StartsWith('(') && (_FindClose(text, 0) == (text.Length - 1))) { return text[1..^1].Trim(); }
		return text;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Skips a quoted text; doubled quotes are part of the text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="start">Position of the opening quote.</param>
	/// <returns>Returns the position of the closing quote.</returns>
	private static int _SkipQuoted(string text, int start)
	{
		char quote = text[start];
		for(int i = start + 1; i < text.Length; i++)
		{
			if(text[i] != quote) { continue; }
			if(((i + 1) < text.Length) && (text[i + 1] == quote))
			{
				i++;
				continue;
			}
			return i;
		}
		return (text.Length - 1);
	}
}
