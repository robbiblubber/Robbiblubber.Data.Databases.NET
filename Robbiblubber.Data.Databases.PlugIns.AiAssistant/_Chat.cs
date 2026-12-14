namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using Robbiblubber.Localization;



/// <summary>This class represents a chat of a connection: its messages and the summary of the messages that are no longer sent.</summary>
internal sealed class _Chat
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum length of a title taken from the first question.</summary>
	internal const int _MAX_TITLE_LENGTH = 60;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="id">Identifier, NULL for a new one.</param>
	internal _Chat(string? id = null)
	{
		_Id = (string.IsNullOrWhiteSpace(id) ? Guid.NewGuid().ToString("N") : id);
		_Created = _Changed = DateTime.Now;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a title from the first question of a chat: its first line, shortened to <see cref="_MAX_TITLE_LENGTH"/>.</summary>
	/// <param name="messages">Messages.</param>
	/// <returns>Returns the title, empty if the chat has no question.</returns>
	internal static string _DeriveTitle(IEnumerable<_ChatEntry> messages)
	{
		string text = (messages.FirstOrDefault(m => m._IsUser && (m._Text.Trim().Length > 0))?._Text ?? string.Empty);
		string rval = (text.Replace("\r\n", "\n").Split('\n').Select(m => m.Trim()).FirstOrDefault(m => m.Length > 0) ?? string.Empty);
		rval = string.Join(' ', rval.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries));
		return ((rval.Length > _MAX_TITLE_LENGTH) ? (rval[..(_MAX_TITLE_LENGTH - 1)].TrimEnd() + "…") : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the identifier.</summary>
	internal string _Id
	{
		get;
	}


	/// <summary>Gets or sets the title the user has given, empty for the title taken from the first question.</summary>
	internal string _Title
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets when the chat has been created.</summary>
	internal DateTime _Created
	{
		get; set;
	}


	/// <summary>Gets or sets when the chat has been changed last.</summary>
	internal DateTime _Changed
	{
		get; set;
	}


	/// <summary>Gets the messages, the oldest first.</summary>
	internal List<_ChatEntry> _Messages
	{
		get;
	} = [];


	/// <summary>Gets or sets the summary of the messages that are no longer sent (<see cref="_ChatEntry._Summarized"/>), empty if
	///          there is none.</summary>
	internal string _Summary
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets the title shown: the title the user has given, otherwise the first question.</summary>
	internal string _DisplayTitle
	{
		get
		{
			if(_Title.Trim().Length > 0) { return _Title.Trim(); }
			string rval = _DeriveTitle(_Messages);
			return ((rval.Length > 0) ? rval : "dbai:chats.untitled".LookUp("New chat"));
		}
	}
}
