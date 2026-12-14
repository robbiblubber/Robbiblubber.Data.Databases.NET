namespace Robbiblubber.Data.Databases.Shell;

using System.Text;



/// <summary>This class collects input lines until they form complete statements.</summary>
/// <remarks><para>A script is complete when its last statement is terminated, which the language decides, so a semicolon in a
///          string, a comment or a trigger body does not end the input. A client command (a line that the language
///          splits into a client command, so a line starting with a comment is not one) is complete on its own line.</para>
///          <para>Completeness is tested by appending a statement: if it is swallowed by the collected text, for example by an
///          open string, comment or trigger body, or by a statement without terminator, the text is not complete. Input that
///          contains only a closed comment is complete and contains no statement.</para></remarks>
public sealed class StatementCollector
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Collected text.</summary>
	private readonly StringBuilder _Text = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="language">Language.</param>
	public StatementCollector(ISqlLanguage language)
	{
		ArgumentNullException.ThrowIfNull(language);
		Language = language;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the collected text is complete.</summary>
	/// <returns>Returns TRUE if the text is complete, otherwise returns FALSE.</returns>
	private bool _IsComplete()
	{
		string text = _Text.ToString();
		return (Language.Split(text + "\nSELECT 1").Count > Language.Split(text).Count);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the language.</summary>
	public ISqlLanguage Language
	{
		get;
	}


	/// <summary>Gets if no text has been collected.</summary>
	public bool IsEmpty
	{
		get { return (_Text.Length == 0); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a line.</summary>
	/// <param name="line">Line.</param>
	/// <returns>Returns TRUE if the collected text is complete and can be taken with <see cref="Take"/>, otherwise returns
	///          FALSE.</returns>
	public bool Add(string line)
	{
		ArgumentNullException.ThrowIfNull(line);

		if(IsEmpty)
		{
			if(string.IsNullOrWhiteSpace(line)) { return false; }

			IReadOnlyList<SqlStatement> statements = Language.Split(line);

			if((statements.Count > 0) && (statements[0].Kind == SqlStatementKind.CLIENT_COMMAND))
			{
				_Text.Append(line.Trim());
				return true;
			}
		}
		else { _Text.Append('\n'); }

		_Text.Append(line);
		return _IsComplete();
	}


	/// <summary>Takes the collected text and clears the collector.</summary>
	/// <returns>Returns the text.</returns>
	public string Take()
	{
		string rval = _Text.ToString();

		_Text.Clear();
		return rval;
	}


	/// <summary>Discards the collected text.</summary>
	public void Clear()
	{
		_Text.Clear();
	}
}
