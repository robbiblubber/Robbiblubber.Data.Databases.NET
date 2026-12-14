namespace Robbiblubber.Data.Databases.Controls;

using System.Text;
using System.Text.RegularExpressions;



/// <summary>This class searches text in the parts of a window (<see cref="_SearchTarget"/>).</summary>
/// <remarks><para>Every search is carried out with a regular expression: plain search texts are escaped, and a whole word is a match
///          that is neither preceded nor followed by a letter, digit or underscore. Empty matches are not found.</para>
///          <para>The targets are searched in their order, unit by unit, starting at the current position of a target. When the
///          search passes the end of the last target, it continues at the beginning of the first one, so the current match is found
///          again if it is the only one.</para></remarks>
internal sealed class _TextSearch
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum time a regular expression may take for a unit.</summary>
	private static readonly TimeSpan _TIMEOUT = TimeSpan.FromSeconds(1);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Regular expression.</summary>
	private readonly Regex _Regex;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="text">Search text.</param>
	/// <param name="matchCase">Determines if upper and lower case are distinguished.</param>
	/// <param name="wholeWord">Determines if only whole words are found.</param>
	/// <param name="regularExpression">Determines if the search text is a regular expression.</param>
	/// <exception cref="ArgumentException">Thrown when the search text is empty or not a valid regular expression.</exception>
	internal _TextSearch(string text, bool matchCase, bool wholeWord, bool regularExpression)
	{
		if(string.IsNullOrEmpty(text)) { throw new ArgumentException("The search text must not be empty.", nameof(text)); }

		string pattern = (regularExpression ? text : Regex.Escape(text));
		if(wholeWord) { pattern = @"(?<!\w)(?:" + pattern + @")(?!\w)"; }

		_Regex = new Regex(pattern, (RegexOptions.CultureInvariant | (matchCase ? RegexOptions.None : RegexOptions.IgnoreCase)), _TIMEOUT);
		_Text = text;
		_IsRegularExpression = regularExpression;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the search text.</summary>
	internal string _Text
	{
		get;
	}


	/// <summary>Gets if the search text is a regular expression.</summary>
	internal bool _IsRegularExpression
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds the search text in a text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="start">Position the search starts at; searching backwards, the match has to start before it.</param>
	/// <param name="backward">Determines if the text is searched backwards: the last match before the position is found.</param>
	/// <returns>Returns the position and the length of the match, NULL if there is none.</returns>
	/// <exception cref="RegexMatchTimeoutException">Thrown when the regular expression takes too long.</exception>
	internal (int Index, int Length)? _FindIn(string text, int start, bool backward)
	{
		if(backward)
		{
			(int Index, int Length)? rval = null;
			for(Match m = _Regex.Match(text); m.Success && (m.Index < start); m = m.NextMatch())
			{
				if(m.Length > 0) { rval = (m.Index, m.Length); }
			}
			return rval;
		}

		for(Match m = _Regex.Match(text, Math.Clamp(start, 0, text.Length)); m.Success; m = m.NextMatch())
		{
			if(m.Length > 0) { return (m.Index, m.Length); }
		}
		return null;
	}


	/// <summary>Gets the replacement for a match at a position.</summary>
	/// <param name="text">Text.</param>
	/// <param name="index">Position of the match.</param>
	/// <param name="length">Length of the match.</param>
	/// <param name="replacement">Replacement; for regular expressions, <c>$1</c>, <c>${name}</c> and <c>$$</c> are replaced as
	///                           in <see cref="Regex.Replace(string, string)"/>, otherwise it is used as it is.</param>
	/// <returns>Returns the text that replaces the match, NULL if the text has no match at exactly this position and length.</returns>
	/// <exception cref="RegexMatchTimeoutException">Thrown when the regular expression takes too long.</exception>
	internal string? _GetReplacement(string text, int index, int length, string replacement)
	{
		if((length <= 0) || (index < 0) || ((index + length) > text.Length)) { return null; }

		for(Match m = _Regex.Match(text, index); m.Success && (m.Index == index); m = m.NextMatch())
		{
			if(m.Length == length) { return (_IsRegularExpression ? m.Result(replacement) : replacement); }
			if(m.Length > 0) { break; }
		}
		return null;
	}


	/// <summary>Replaces all matches in a part of a text.</summary>
	/// <param name="text">Text.</param>
	/// <param name="start">Start of the part.</param>
	/// <param name="end">End of the part (exclusive); matches have to end within the part.</param>
	/// <param name="replacement">Replacement, see <see cref="_GetReplacement"/>.</param>
	/// <returns>Returns the changed range of the text (from the start of the first match to the end of the last match), the text
	///          that replaces it, and the number of replaced matches; NULL if there is no match.</returns>
	/// <exception cref="RegexMatchTimeoutException">Thrown when the regular expression takes too long.</exception>
	internal (int Start, int End, string Text, int Count)? _ReplaceAll(string text, int start, int end, string replacement)
	{
		start = Math.Clamp(start, 0, text.Length);
		end = Math.Clamp(end, start, text.Length);

		StringBuilder rval = new();
		int first = -1, last = -1, count = 0;
		for(Match m = _Regex.Match(text, start); m.Success && ((m.Index + m.Length) <= end); m = m.NextMatch())
		{
			if(m.Length == 0) continue;

			if(first < 0)
			{
				first = m.Index;
			}
			else { rval.Append(text, last, (m.Index - last)); }

			rval.Append(_IsRegularExpression ? m.Result(replacement) : replacement);
			last = (m.Index + m.Length);
			count++;
		}
		return ((count == 0) ? null : (first, last, rval.ToString(), count));
	}


	/// <summary>Finds the next match in a list of targets.</summary>
	/// <param name="targets">Targets, in the order they are searched.</param>
	/// <param name="target">Index of the target the search starts in, at its current position; -1 to start at the beginning of
	///                      the first target (or, searching backwards, at the end of the last one).</param>
	/// <param name="backward">Determines if the targets are searched backwards.</param>
	/// <returns>Returns the match, NULL if the search text has not been found.</returns>
	/// <remarks>If the start target has no current position, the search starts at its beginning (or, searching backwards, at its
	///          end).</remarks>
	/// <exception cref="RegexMatchTimeoutException">Thrown when the regular expression takes too long.</exception>
	internal _SearchMatch? _Find(IReadOnlyList<_SearchTarget> targets, int target, bool backward)
	{
		List<(_SearchTarget Target, int Unit)> units = [];
		int first = 0;
		for(int i = 0; i < targets.Count; i++)
		{
			if(i == target) { first = units.Count; }
			for(int k = 0; k < targets[i]._Count; k++) { units.Add((targets[i], k)); }
		}

		int total = units.Count;
		if(total == 0) { return null; }

		if((target >= 0) && (target < targets.Count) && (targets[target]._Current is { } current))
		{
			int g = (first + current.Unit);
			string text = units[g].Target._GetUnitText(units[g].Unit);
			if(_FindIn(text, (backward ? current.Start : (current.Start + current.Length)), backward) is { } m)
			{
				return new _SearchMatch(units[g].Target, units[g].Unit, m.Index, m.Length, false);
			}

			for(int i = 1; i <= total; i++)
			{
				int index = (backward ? (g - i) : (g + i));
				if(_FindInUnit(units, index, backward) is _SearchMatch rval) { return rval; }
			}
			return null;
		}

		int startUnit;
		if((target < 0) || (target >= targets.Count))
		{
			startUnit = (backward ? (total - 1) : 0);
		}
		else { startUnit = (backward ? (first + targets[target]._Count - 1) : first); }

		for(int i = 0; i < total; i++)
		{
			int index = (backward ? (startUnit - i) : (startUnit + i));
			if(_FindInUnit(units, index, backward) is _SearchMatch rval) { return rval; }
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds the first (or, searching backwards, the last) match in a unit.</summary>
	/// <param name="units">Units of all targets.</param>
	/// <param name="index">Index of the unit; indexes beyond the units continue at the other end.</param>
	/// <param name="backward">Determines if the unit is searched backwards.</param>
	/// <returns>Returns the match, NULL if the unit does not contain the search text.</returns>
	/// <exception cref="RegexMatchTimeoutException">Thrown when the regular expression takes too long.</exception>
	private _SearchMatch? _FindInUnit(List<(_SearchTarget Target, int Unit)> units, int index, bool backward)
	{
		int total = units.Count;
		bool wrapped = ((index < 0) || (index >= total));
		index = (((index % total) + total) % total);

		string text = units[index].Target._GetUnitText(units[index].Unit);
		if(_FindIn(text, (backward ? int.MaxValue : 0), backward) is not { } m) { return null; }

		return new _SearchMatch(units[index].Target, units[index].Unit, m.Index, m.Length, wrapped);
	}
}
