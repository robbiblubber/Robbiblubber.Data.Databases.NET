namespace Robbiblubber.Data.Databases;



/// <summary>This class holds the tokens and statements of an SQL text that is edited, and updates them incrementally.</summary>
/// <remarks><para><see cref="Update"/> finds the changed part of a new text by comparing it with the previous text and tokenizes
///          only from shortly before the change until the tokens match the previous tokens again. Typing in a long script
///          therefore costs as much as the changed tokens, not as much as the script.</para>
///          <para><see cref="Statements"/> are determined on the first access after a change, so a caller that only needs the
///          tokens (for example syntax highlighting while typing) does not pay for them.</para>
///          <para>The class is not thread-safe; an editor uses it on the UI thread.</para></remarks>
/// <example><code>
/// SqlDocument doc = new(SqliteLanguage.Instance);
/// SqlDocumentChange? change = doc.Update(editor.Text);
/// if(change is not null) { Recolor(change.Start, change.End); }
/// </code></example>
public sealed class SqlDocument
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Length of the blocks that are compared at once to find the common suffix of two texts.</summary>
	private const int _SUFFIX_BLOCK = 256;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tokens.</summary>
	private readonly List<SqlToken> _Tokens = [];

	/// <summary>Statements, NULL if they have not been determined since the last change.</summary>
	private IReadOnlyList<SqlStatement>? _Statements = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="language">SQL language.</param>
	/// <param name="text">Initial text.</param>
	/// <exception cref="ArgumentNullException">Thrown when the language is NULL.</exception>
	public SqlDocument(ISqlLanguage language, string text = "")
	{
		ArgumentNullException.ThrowIfNull(language);
		ArgumentNullException.ThrowIfNull(text);

		Language = language;
		Text = text;
		_Tokens.AddRange(language.Tokenize(text));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the length of the common suffix of two texts.</summary>
	/// <param name="a">First text.</param>
	/// <param name="b">Second text.</param>
	/// <param name="max">Maximum length.</param>
	/// <returns>Returns the length of the common suffix, at most <paramref name="max"/>.</returns>
	private static int _GetCommonSuffixLength(string a, string b, int max)
	{
		int rval = 0;

		while((rval + _SUFFIX_BLOCK <= max) &&
			  a.AsSpan(a.Length - rval - _SUFFIX_BLOCK, _SUFFIX_BLOCK).SequenceEqual(b.AsSpan(b.Length - rval - _SUFFIX_BLOCK, _SUFFIX_BLOCK)))
		{
			rval += _SUFFIX_BLOCK;
		}
		while((rval < max) && (a[a.Length - 1 - rval] == b[b.Length - 1 - rval])) { rval++; }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the index of the first token that ends after a position in the token list.</summary>
	/// <param name="position">Position.</param>
	/// <returns>Returns the index, the number of tokens if no token ends after the position.</returns>
	private int _FindTokenEndingAfter(int position)
	{
		int lo = 0, hi = _Tokens.Count;

		while(lo < hi)
		{
			int mid = (lo + hi) >> 1;
			if(_Tokens[mid].End <= position) { lo = mid + 1; } else { hi = mid; }
		}
		return lo;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the SQL language.</summary>
	public ISqlLanguage Language
	{
		get;
	}


	/// <summary>Gets the text.</summary>
	public string Text
	{
		get; private set;
	}


	/// <summary>Gets the tokens of the text.</summary>
	/// <remarks>The tokens cover the text without gaps. The list is the internal list; it changes with the next
	///          <see cref="Update"/>.</remarks>
	public IReadOnlyList<SqlToken> Tokens
	{
		get { return _Tokens; }
	}


	/// <summary>Gets the statements of the text.</summary>
	/// <remarks>The statements are determined with <see cref="ISqlLanguage.Split"/> on the first access after a change.</remarks>
	public IReadOnlyList<SqlStatement> Statements
	{
		get { return (_Statements ??= Language.Split(Text)); }
	}


	/// <summary>Gets if the statements have been determined since the last change.</summary>
	public bool HasStatements
	{
		get { return (_Statements is not null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Updates the document to a new text.</summary>
	/// <param name="text">New text.</param>
	/// <returns>Returns the change, NULL if the text has not changed.</returns>
	/// <exception cref="ArgumentNullException">Thrown when the text is NULL.</exception>
	public SqlDocumentChange? Update(string text)
	{
		ArgumentNullException.ThrowIfNull(text);

		string old = Text;
		if(ReferenceEquals(old, text) || (old == text)) { return null; }

		int prefix = old.AsSpan().CommonPrefixLength(text);
		int suffix = _GetCommonSuffixLength(old, text, Math.Min(old.Length, text.Length) - prefix);

		int removed = (old.Length - prefix - suffix);
		int inserted = (text.Length - prefix - suffix);
		int delta = (inserted - removed);

		int from = Math.Max(0, prefix - SqlLanguageBase.TOKEN_LOOKAHEAD);
		int changeEnd = (prefix + inserted);
		if(Language is ISqlContextualTokenizer contextual)
		{
			(int s, int e) = contextual.GetContext(old, text, prefix, changeEnd);
			from = Math.Min(from, Math.Clamp(s, 0, prefix));
			changeEnd = Math.Clamp(e, changeEnd, text.Length);
		}

		int first = _FindTokenEndingAfter(from);
		int start = ((first < _Tokens.Count) ? _Tokens[first].Start : old.Length);
		if(start > prefix) { start = prefix; }

		int next = first;
		int end = text.Length;
		List<SqlToken> tokens = [];

		foreach(SqlToken i in Language.Tokenize(text, start))
		{
			if(i.Start >= changeEnd)
			{
				int oldStart = (i.Start - delta);
				while((next < _Tokens.Count) && (_Tokens[next].Start < oldStart)) { next++; }

				if((next < _Tokens.Count) && (_Tokens[next].Start == oldStart))
				{
					end = i.Start;
					break;
				}
			}
			tokens.Add(i);
		}
		if(end == text.Length) { next = _Tokens.Count; }

		for(int i = next; i < _Tokens.Count; i++)
		{
			SqlToken t = _Tokens[i];
			_Tokens[i] = new(t.Kind, t.Start + delta, t.Length);
		}
		_Tokens.RemoveRange(first, next - first);
		_Tokens.InsertRange(first, tokens);

		Text = text;
		_Statements = null;

		return new(prefix, removed, inserted, start, end);
	}


	/// <summary>Gets the index of the token at a position.</summary>
	/// <param name="position">Position.</param>
	/// <returns>Returns the index of the token that contains the position, the index of the last token if the position is at the
	///          end of the text, -1 if the text is empty.</returns>
	public int GetTokenIndexAt(int position)
	{
		if(_Tokens.Count == 0) { return -1; }

		return Math.Min(_FindTokenEndingAfter(position), _Tokens.Count - 1);
	}


	/// <summary>Gets the statement at a position.</summary>
	/// <remarks>Like <see cref="ISqlLanguage.GetStatementAt"/>, a position between two statements belongs to the preceding
	///          statement.</remarks>
	/// <param name="position">Position.</param>
	/// <returns>Returns the statement, NULL if there is no statement at the position.</returns>
	public SqlStatement? GetStatementAt(int position)
	{
		IReadOnlyList<SqlStatement> statements = Statements;
		int lo = 0, hi = statements.Count;

		while(lo < hi)
		{
			int mid = (lo + hi) >> 1;
			if(statements[mid].Start <= position) { lo = mid + 1; } else { hi = mid; }
		}
		return ((lo == 0) ? null : statements[lo - 1]);
	}
}
