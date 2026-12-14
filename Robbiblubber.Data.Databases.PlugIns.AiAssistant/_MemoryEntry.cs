namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;



/// <summary>This class represents something Joey remembers for every chat of a connection.</summary>
internal sealed class _MemoryEntry
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="text">Text.</param>
	/// <param name="source">Title of the chat it has been taken from, empty if the user has written it.</param>
	/// <param name="chatId">Identifier of the chat it has been taken from, empty if the user has written it.</param>
	internal _MemoryEntry(string text, string source = "", string chatId = "")
	{
		_Text = text;
		_Source = source;
		_ChatId = chatId;
		_Created = DateTime.Now;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the text.</summary>
	internal string _Text
	{
		get; set;
	}


	/// <summary>Gets or sets the title of the chat the entry has been taken from, empty if the user has written it.</summary>
	internal string _Source
	{
		get; set;
	}


	/// <summary>Gets or sets the identifier of the chat the entry has been taken from (<see cref="_Chat._Id"/>), empty if the user
	///          has written it.</summary>
	internal string _ChatId
	{
		get; set;
	}


	/// <summary>Gets or sets when the entry has been created.</summary>
	internal DateTime _Created
	{
		get; set;
	}
}
