namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;



/// <summary>This class selects the messages of a chat that are sent to the model with a question.</summary>
/// <remarks>Messages that have been summarized (<see cref="_ChatEntry._Summarized"/>) are not sent; the summary takes their place
///          (<see cref="_ConnectionData._Summary"/>). When the other messages get too long, the oldest of them are summarized.</remarks>
internal static class _History
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Gets the messages that have not been summarized, without the question.</summary>
	/// <param name="messages">Messages of the chat.</param>
	/// <param name="question">Question being asked, NULL for none.</param>
	/// <returns>Returns the messages, the oldest first.</returns>
	internal static List<_ChatEntry> _GetOpen(IEnumerable<_ChatEntry> messages, _ChatEntry? question)
	{
		return messages.Where(m => (m != question) && (!m._Summarized) && (m._Text.Length > 0)).ToList();
	}


	/// <summary>Gets the first of the messages that fit into a length and a count, so that the messages from there on are sent.</summary>
	/// <param name="messages">Messages, the oldest first.</param>
	/// <param name="maxLength">Maximum length of the text sent (<see cref="_ChatEntry._SentText"/>).</param>
	/// <param name="maxCount">Maximum number of messages.</param>
	/// <returns>Returns the index of the first message; the messages sent start with a question of the user. Returns 0 if all
	///          messages fit, the number of messages if none fits.</returns>
	internal static int _GetStart(IReadOnlyList<_ChatEntry> messages, int maxLength, int maxCount)
	{
		int rval = messages.Count;
		int length = 0;
		for(int i = (messages.Count - 1); i >= 0; i--)
		{
			length += messages[i]._SentText.Length;
			if((length > maxLength) || ((messages.Count - i) > maxCount)) break;
			rval = i;
		}
		while((rval < messages.Count) && (!messages[rval]._IsUser)) { rval++; }
		return rval;
	}
}
