namespace Robbiblubber.Data.Databases.History;



/// <summary>This class finds favorites and statements of the history that match what has been typed, for a list that recalls
///          them in an editor.</summary>
/// <remarks><para>Matching is fuzzy: the characters of the pattern must occur in the text in their order, ignoring case;
///          whitespace in the pattern is ignored. Matches at the start of the text and of words and consecutive characters
///          score higher, gaps and longer texts score lower (<see cref="Score"/>).</para>
///          <para><see cref="Find"/> lists the matching favorites and statements of the history together, better matches first.
///          Favorites score <see cref="_FAVORITE_BONUS"/> more, so they come first among similar matches, but a clearly better
///          statement of the history comes before a weak favorite. With the same score favorites come first, by name, then the
///          statements of the history, newest first. A statement that occurs several times in the history is listed once, with
///          its newest execution; a statement that is a favorite is listed as the favorite. A favorite matches by its name or
///          its statement, whichever scores higher.</para></remarks>
public static class SqlRecall
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default maximum number of entries found.</summary>
	public const int DEFAULT_MAX_COUNT = 50;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Score of each matched character.</summary>
	private const int _MATCH = 16;

	/// <summary>Bonus for a character that directly follows the previous matched character.</summary>
	private const int _CONSECUTIVE = 24;

	/// <summary>Bonus for a character at the start of a word.</summary>
	private const int _WORD_START = 20;

	/// <summary>Bonus for a match at the start of the text.</summary>
	private const int _TEXT_START = 32;

	/// <summary>Penalty for each skipped character, up to <see cref="_MAX_GAP_PENALTY"/> per gap.</summary>
	private const int _GAP = 1;

	/// <summary>Maximum penalty of one gap.</summary>
	private const int _MAX_GAP_PENALTY = 12;

	/// <summary>Number of characters of the text beyond the pattern that cost one point, so that shorter texts come first among
	///          equal matches.</summary>
	private const int _LENGTH_STEP = 8;

	/// <summary>Maximum penalty for the length of the text.</summary>
	private const int _MAX_LENGTH_PENALTY = 12;

	/// <summary>Bonus of a favorite over a statement of the history.</summary>
	private const int _FAVORITE_BONUS = 24;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a character starts a word.</summary>
	/// <param name="text">Text.</param>
	/// <param name="index">Index of the character.</param>
	/// <returns>Returns TRUE if the character is a letter or digit at the start of the text or after another character.</returns>
	private static bool _IsWordStart(string text, int index)
	{
		if(!char.IsLetterOrDigit(text[index])) { return false; }
		if(index == 0) { return true; }

		char p = text[index - 1];
		return ((!char.IsLetterOrDigit(p)) && (p != '_')) || (char.IsLower(p) && char.IsUpper(text[index]));
	}


	/// <summary>Removes whitespace from a pattern.</summary>
	/// <param name="pattern">Pattern.</param>
	/// <returns>Returns the pattern without whitespace.</returns>
	private static string _Compact(string? pattern)
	{
		return (string.IsNullOrEmpty(pattern) ? string.Empty : string.Concat(pattern.Where(m => !char.IsWhiteSpace(m))));
	}


	/// <summary>Scores a compacted pattern against a text.</summary>
	/// <param name="pattern">Pattern without whitespace.</param>
	/// <param name="text">Text.</param>
	/// <returns>Returns the score, NULL if the text does not match.</returns>
	private static int? _Score(string pattern, string text)
	{
		if(pattern.Length == 0) { return 0; }
		if(pattern.Length > text.Length) { return null; }

		// prev[i] / cur[i]: best score with the pattern matched up to the current character, which is at text[i - 1]
		const int NONE = int.MinValue / 2;
		int n = text.Length;
		string upper = text.ToUpperInvariant();
		int[] bonus = new int[n + 1];
		int[] prev = new int[n + 1];
		int[] cur = new int[n + 1];
		for(int i = 1; i <= n; i++) { bonus[i] = _MATCH + (_IsWordStart(text, i - 1) ? _WORD_START : 0); }

		for(int j = 0; j < pattern.Length; j++)
		{
			char c = char.ToUpperInvariant(pattern[j]);
			int far = NONE;                                                     // best prev[k] with a gap of at least _MAX_GAP_PENALTY

			for(int i = 0; i <= n; i++) { cur[i] = NONE; }
			for(int i = 1; i <= n; i++)
			{
				if(j > 0)
				{
					int k = (i - 1 - (_MAX_GAP_PENALTY / _GAP));
					if((k >= 1) && (prev[k] > far)) { far = prev[k]; }
				}
				if(upper[i - 1] != c) { continue; }

				if(j == 0)
				{
					cur[i] = bonus[i] + ((i == 1) ? _TEXT_START : -Math.Min(_MAX_GAP_PENALTY, _GAP * (i - 1)));
					continue;
				}

				int best = ((far > NONE) ? (far - _MAX_GAP_PENALTY) : NONE);
				if((i >= 2) && (prev[i - 1] > NONE)) { best = Math.Max(best, prev[i - 1] + _CONSECUTIVE); }
				for(int k = Math.Max(1, i - (_MAX_GAP_PENALTY / _GAP)); k < (i - 1); k++)
				{
					if(prev[k] > NONE) { best = Math.Max(best, prev[k] - (_GAP * (i - 1 - k))); }
				}
				if(best > NONE) { cur[i] = best + bonus[i]; }
			}

			(prev, cur) = (cur, prev);
		}

		int rval = NONE;
		for(int i = 1; i <= n; i++) { rval = Math.Max(rval, prev[i]); }
		return ((rval > NONE) ? (rval - Math.Min(_MAX_LENGTH_PENALTY, (n - pattern.Length) / _LENGTH_STEP)) : null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Scores a pattern against a text.</summary>
	/// <param name="pattern">Pattern; whitespace is ignored. NULL or empty matches every text with a score of 0.</param>
	/// <param name="text">Text.</param>
	/// <returns>Returns the score, higher is better; NULL if the text does not match.</returns>
	public static int? Score(string? pattern, string text)
	{
		ArgumentNullException.ThrowIfNull(text);
		return _Score(_Compact(pattern), text);
	}


	/// <summary>Finds the favorites and the statements of the history that match a pattern.</summary>
	/// <param name="pattern">Pattern, usually the current statement up to the cursor; NULL or empty finds all entries.</param>
	/// <param name="favorites">Favorites.</param>
	/// <param name="history">Statements of the history, in any order.</param>
	/// <param name="maxCount">Maximum number of entries.</param>
	/// <returns>Returns the entries, better matches first.</returns>
	public static IReadOnlyList<SqlRecallEntry> Find(string? pattern, IEnumerable<SqlFavorite> favorites, IEnumerable<SqlHistoryEntry> history, int maxCount = DEFAULT_MAX_COUNT)
	{
		ArgumentNullException.ThrowIfNull(favorites);
		ArgumentNullException.ThrowIfNull(history);
		if(maxCount <= 0) { return []; }

		string p = _Compact(pattern);
		List<SqlRecallEntry> rval = new();

		IReadOnlyCollection<SqlFavorite> favs = favorites.ToList();
		foreach(SqlFavorite i in favs)
		{
			int? text = _Score(p, i.Text);
			int? name = ((i.Name is null) ? null : _Score(p, i.Name));
			int? score = ((text is null) ? name : ((name is null) ? text : Math.Max(text.Value, name.Value)));
			if(score is null) { continue; }

			rval.Add(new SqlRecallEntry(SqlRecallKind.FAVORITE, i.Text, i.Name, i.Time, null, score.Value + _FAVORITE_BONUS));
		}

		HashSet<string> favorite = favs.Select(m => m.Text.Trim()).ToHashSet();
		Dictionary<string, SqlHistoryEntry> newest = new();
		foreach(SqlHistoryEntry i in history)
		{
			string key = i.Text.Trim();
			if(favorite.Contains(key)) { continue; }
			if((!newest.TryGetValue(key, out SqlHistoryEntry? e)) || (i.Time > e.Time)) { newest[key] = i; }
		}
		foreach(SqlHistoryEntry i in newest.Values)
		{
			int? score = _Score(p, i.Text);
			if(score is null) { continue; }

			rval.Add(new SqlRecallEntry(SqlRecallKind.HISTORY, i.Text.Trim(), null, i.Time, i.Error, score.Value));
		}

		StringComparer names = StringComparer.CurrentCultureIgnoreCase;
		rval.Sort((a, b) =>
		{
			int c = b.Score.CompareTo(a.Score);
			if(c == 0) { c = a.Kind.CompareTo(b.Kind); }
			if(c == 0) { c = ((a.Kind == SqlRecallKind.FAVORITE) ? names.Compare(a.Name ?? a.Text, b.Name ?? b.Text) : b.Time.CompareTo(a.Time)); }
			return c;
		});
		if(rval.Count > maxCount) { rval.RemoveRange(maxCount, rval.Count - maxCount); }

		return rval;
	}
}
