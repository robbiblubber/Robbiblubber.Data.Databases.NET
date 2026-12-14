namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;



/// <summary>This class holds the data of the assistant for a connection (see <see cref="_ConnectionStore"/>): the chats, the
///          memory, the notes of the user and whether the structure of the database may be sent.</summary>
/// <remarks>There is always a current chat; <see cref="_Messages"/> and <see cref="_Summary"/> are those of the current chat.</remarks>
internal sealed class _ConnectionData
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Current chat.</summary>
	private _Chat _CurrentChat;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class with an empty chat.</summary>
	internal _ConnectionData()
	{
		_CurrentChat = new();
		_Chats.Add(_CurrentChat);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the chats, the most recently changed first as far as <see cref="_Touch"/> keeps them in order.</summary>
	internal List<_Chat> _Chats
	{
		get;
	} = [];


	/// <summary>Gets the current chat.</summary>
	internal _Chat _Current
	{
		get { return _CurrentChat; }
	}


	/// <summary>Gets the messages of the current chat, the oldest first.</summary>
	internal List<_ChatEntry> _Messages
	{
		get { return _CurrentChat._Messages; }
	}


	/// <summary>Gets or sets the summary of the messages of the current chat that are no longer sent
	///          (<see cref="_ChatEntry._Summarized"/>), empty if there is none.</summary>
	internal string _Summary
	{
		get { return _CurrentChat._Summary; }
		set { _CurrentChat._Summary = value; }
	}


	/// <summary>Gets what Joey remembers for every chat of the connection, the oldest first.</summary>
	internal List<_MemoryEntry> _Memory
	{
		get;
	} = [];


	/// <summary>Gets or sets the notes of the user, which are sent with every question.</summary>
	internal string _Notes
	{
		get; set;
	} = string.Empty;


	/// <summary>Gets or sets if the structure of the database may always be sent for the connection.</summary>
	internal bool _SchemaAllowed
	{
		get; set;
	}


	/// <summary>Gets the sources of the connection: files and folders that Joey can list, search and read.</summary>
	internal List<_Source> _Sources
	{
		get;
	} = [];


	/// <summary>Gets or sets if Joey may read the sources without asking.</summary>
	internal bool _SourcesAllowed
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Starts a new chat; the current chat is kept. If the current chat is empty, it stays the current chat.</summary>
	/// <returns>Returns the new current chat.</returns>
	internal _Chat _NewChat()
	{
		if(_CurrentChat._Messages.Count == 0) { return _CurrentChat; }

		_CurrentChat = new();
		_Chats.Insert(0, _CurrentChat);
		return _CurrentChat;
	}


	/// <summary>Makes a chat the current chat; an empty current chat is dropped.</summary>
	/// <param name="chat">Chat.</param>
	/// <exception cref="ArgumentException">The chat does not belong to the connection.</exception>
	internal void _Select(_Chat chat)
	{
		if(!_Chats.Contains(chat)) { throw new ArgumentException("The chat does not belong to the connection.", nameof(chat)); }
		if(chat == _CurrentChat) return;

		if(_CurrentChat._Messages.Count == 0) { _Chats.Remove(_CurrentChat); }
		_CurrentChat = chat;
	}


	/// <summary>Removes a chat. If it is the current chat, the most recently changed other chat becomes the current chat, or a new
	///          empty chat if there is none.</summary>
	/// <param name="chat">Chat.</param>
	/// <returns>Returns TRUE if the chat has been removed, FALSE if it does not belong to the connection.</returns>
	internal bool _Remove(_Chat chat)
	{
		if(!_Chats.Remove(chat)) { return false; }
		if(chat != _CurrentChat) { return true; }

		_CurrentChat = (_Chats.OrderByDescending(m => m._Changed).FirstOrDefault() ?? new());
		if(!_Chats.Contains(_CurrentChat)) { _Chats.Insert(0, _CurrentChat); }
		return true;
	}


	/// <summary>Marks the current chat as changed now and moves it to the front.</summary>
	internal void _Touch()
	{
		_CurrentChat._Changed = DateTime.Now;
		_Chats.Remove(_CurrentChat);
		_Chats.Insert(0, _CurrentChat);
	}


	/// <summary>Gets the memory entries taken from a chat.</summary>
	/// <param name="chat">Chat.</param>
	/// <returns>Returns the entries.</returns>
	internal List<_MemoryEntry> _GetMemory(_Chat chat)
	{
		return _Memory.Where(m => m._ChatId == chat._Id).ToList();
	}


	/// <summary>Adds memory entries taken from a chat; empty points are left out.</summary>
	/// <param name="chat">Chat.</param>
	/// <param name="points">Points.</param>
	/// <returns>Returns the number of entries added.</returns>
	internal int _AddMemory(_Chat chat, IEnumerable<string> points)
	{
		int rval = 0;
		foreach(string i in points.Select(m => m.Trim()).Where(m => m.Length > 0))
		{
			_Memory.Add(new _MemoryEntry(i, chat._DisplayTitle, chat._Id));
			rval++;
		}
		return rval;
	}


	/// <summary>Replaces the memory entries taken from a chat; entries with an unchanged text keep their date.</summary>
	/// <param name="chat">Chat.</param>
	/// <param name="points">New points; empty points are left out.</param>
	/// <returns>Returns the number of entries the chat has now.</returns>
	/// <remarks>The new entries take the place of the first old one, or are appended if there was none.</remarks>
	internal int _SetMemory(_Chat chat, IEnumerable<string> points)
	{
		Dictionary<string, DateTime> created = [];
		foreach(_MemoryEntry i in _GetMemory(chat)) { created.TryAdd(i._Text, i._Created); }

		int position = _Memory.FindIndex(m => m._ChatId == chat._Id);
		_Forget(chat);
		if(position < 0) { position = _Memory.Count; }

		List<_MemoryEntry> entries = [];
		foreach(string i in points.Select(m => m.Trim()).Where(m => m.Length > 0).Distinct())
		{
			_MemoryEntry entry = new(i, chat._DisplayTitle, chat._Id);
			if(created.TryGetValue(i, out DateTime date)) { entry._Created = date; }
			entries.Add(entry);
		}
		_Memory.InsertRange(position, entries);
		return entries.Count;
	}


	/// <summary>Removes the memory entries taken from a chat.</summary>
	/// <param name="chat">Chat.</param>
	/// <returns>Returns the number of entries removed.</returns>
	internal int _Forget(_Chat chat)
	{
		return _Memory.RemoveAll(m => m._ChatId == chat._Id);
	}


	/// <summary>Gets the title of the chat a memory entry has been taken from: the current title if the chat still exists.</summary>
	/// <param name="entry">Entry.</param>
	/// <returns>Returns the title, empty if the user has written the entry.</returns>
	internal string _GetSource(_MemoryEntry entry)
	{
		if(entry._ChatId.Length == 0) { return entry._Source; }
		return (_Chats.FirstOrDefault(m => m._Id == entry._ChatId)?._DisplayTitle ?? entry._Source);
	}


	/// <summary>Gets the memory as it is sent to the model: one entry per line.</summary>
	/// <returns>Returns the text, empty if there is no memory.</returns>
	internal string _GetMemoryText()
	{
		return string.Join("\n", _Memory.Select(m => m._Text.Replace("\r\n", "\n").Trim()).Where(m => m.Length > 0).Select(m => "- " + m.Replace("\n", " ")));
	}
}
