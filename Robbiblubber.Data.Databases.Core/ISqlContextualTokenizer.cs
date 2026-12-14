namespace Robbiblubber.Data.Databases;



/// <summary>Languages whose tokens depend on the text around them implement this interface.</summary>
/// <remarks><para><see cref="SqlDocument"/> tokenizes a changed text again only until the tokens match the previous tokens
///          again. If a change can change the kind of tokens before or after it without changing their positions, for example
///          because a statement in another syntax begins (SQL in the shell syntax of MongoDB), the language names the part of the
///          text whose tokens must be read again at least.</para></remarks>
public interface ISqlContextualTokenizer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the part of a changed text whose tokens are read again.</summary>
	/// <param name="previous">Previous text.</param>
	/// <param name="text">New text.</param>
	/// <param name="start">Start of the changed part.</param>
	/// <param name="end">End of the changed part in the new text.</param>
	/// <returns>Returns the start, at most <paramref name="start"/> and a position where tokenizing the new text from its
	///          beginning starts a token or lies inside one, and the end, at least <paramref name="end"/>.</returns>
	public (int Start, int End) GetContext(string previous, string text, int start, int end);
}
