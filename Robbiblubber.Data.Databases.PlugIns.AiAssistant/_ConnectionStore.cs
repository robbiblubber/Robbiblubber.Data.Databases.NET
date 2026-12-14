namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Globalization;
using System.Text;

using Robbiblubber.Spellbook;



/// <summary>This class keeps the data of the assistant per connection: the chats, the memory, the sources, the notes of the user
///          and whether the structure of the database and the sources may be used without asking.</summary>
/// <remarks><para>Every connection has a file <c>&lt;key&gt;.chat</c> in the directory, named by the identifier of the
///          connection (<see cref="IPlugInWindow.ConnectionKey"/>); it holds no connection settings. Every chat keeps its
///          last <see cref="_MAX_MESSAGES"/> messages.</para>
///          <para>Methods can be called from any thread; errors when reading or writing are ignored, the data is then
///          missing.</para></remarks>
internal sealed class _ConnectionStore
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal constants                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of messages kept per chat.</summary>
	internal const int _MAX_MESSAGES = 200;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for the files.</summary>
	private readonly object _Lock = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="directory">Directory of the files; it is created when the first file is written.</param>
	internal _ConnectionStore(string directory)
	{
		_Directory = directory;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the directory of the files.</summary>
	internal string _Directory
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads a time written with <see cref="_Save"/>.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the time, <see cref="DateTime.MinValue"/> if it cannot be read.</returns>
	private static DateTime _ParseTime(string text)
	{
		return (DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime rval) ? rval : DateTime.MinValue);
	}


	/// <summary>Reads the messages of a chat.</summary>
	/// <param name="element">Element that contains the messages.</param>
	/// <param name="messages">List the messages are added to.</param>
	private static void _LoadMessages(DdnElement element, List<_ChatEntry> messages)
	{
		foreach(DdnElement i in element["messages"].Sections)
		{
			string role = i.Get("role", string.Empty);
			string text = _Normalize(i.Get("text", string.Empty));
			if((role is _ChatEntry._USER or _ChatEntry._ASSISTANT) && (text.Length > 0))
			{
				messages.Add(new _ChatEntry(role, text) { _Context = _Normalize(i.Get("context", string.Empty)), _Document = i.Get("document", string.Empty),
														  _Summarized = i.Get("summarized", false) });
			}
		}
	}


	/// <summary>Writes the last <see cref="_MAX_MESSAGES"/> messages of a chat.</summary>
	/// <param name="element">Element the messages are written to.</param>
	/// <param name="messages">Messages.</param>
	private static void _SaveMessages(DdnElement element, List<_ChatEntry> messages)
	{
		int n = 0;
		foreach(_ChatEntry i in messages.TakeLast(_MAX_MESSAGES))
		{
			DdnElement m = element["messages"].Element("m" + (n++).ToString("D4"));
			m.Set("role", i._Role);
			m.Set("text", i._Text);
			if(i._Context.Length > 0) { m.Set("context", i._Context); }
			if(i._IsDocument) { m.Set("document", i._Document); }
			if(i._Summarized) { m.Set("summarized", true); }
		}
	}


	/// <summary>Gives a text read from a file line breaks of one character, as the chat has them; the file may have stored them
	///          as CR LF.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the text.</returns>
	private static string _Normalize(string text)
	{
		return text.Replace("\r\n", "\n");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the file name of a connection.</summary>
	/// <param name="key">Key of the connection.</param>
	/// <returns>Returns the full file name.</returns>
	/// <remarks>Keys with other characters than letters, digits, <c>-</c> and <c>_</c> get them replaced and a hash of the key
	///          appended, so that the name is valid on every system and different keys have different files.</remarks>
	internal string _GetFileName(string key)
	{
		string name = new(key.Select(m => (char.IsAsciiLetterOrDigit(m) || (m == '-') || (m == '_')) ? m : '_').ToArray());
		if((name != key) || (name.Length == 0))
		{
			name += "-" + Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..12].ToLowerInvariant();
		}
		return Path.Combine(_Directory, name + ".chat");
	}


	/// <summary>Loads the data of a connection.</summary>
	/// <param name="key">Key of the connection.</param>
	/// <returns>Returns the data; empty if there is none.</returns>
	/// <remarks>Files written before there were several chats have their messages directly in the file; they become one chat.</remarks>
	internal _ConnectionData _Load(string key)
	{
		_ConnectionData rval = new();
		lock(_Lock)
		{
			try
			{
				string file = _GetFileName(key);
				if(!File.Exists(file)) { return rval; }

				DdnElement cfg = Ddn.Open(file);
				rval._Notes = _Normalize(cfg.Get("notes", string.Empty));
				rval._SchemaAllowed = cfg.Get("schema", false);
				rval._SourcesAllowed = cfg.Get("sourcesallowed", false);
				foreach(DdnElement i in cfg["sources"].Sections)
				{
					string path = i.Get("path", string.Empty).Trim();
					if(path.Length > 0) { rval._Sources.Add(new _Source(path, i.Get("filter", string.Empty), _Normalize(i.Get("description", string.Empty)))); }
				}

				List<_Chat> chats = [];
				foreach(DdnElement i in cfg["chats"].Sections)
				{
					_Chat chat = new(i.Get("id", string.Empty))
					{
						_Title = i.Get("title", string.Empty),
						_Created = _ParseTime(i.Get("created", string.Empty)),
						_Changed = _ParseTime(i.Get("changed", string.Empty)),
						_Summary = _Normalize(i.Get("summary", string.Empty))
					};
					_LoadMessages(i, chat._Messages);
					chats.Add(chat);
				}
				if(chats.Count == 0)
				{
					_Chat chat = new() { _Summary = _Normalize(cfg.Get("summary", string.Empty)) };
					_LoadMessages(cfg, chat._Messages);
					chats.Add(chat);
				}

				rval._Chats.Clear();
				rval._Chats.AddRange(chats.OrderByDescending(m => m._Changed));
				string current = cfg.Get("current", string.Empty);
				_Chat selected = (rval._Chats.FirstOrDefault(m => m._Id == current) ?? rval._Chats[0]);
				rval._Select(selected);

				foreach(DdnElement i in cfg["memory"].Sections)
				{
					string text = _Normalize(i.Get("text", string.Empty)).Trim();
					if(text.Length > 0)
					{
						rval._Memory.Add(new _MemoryEntry(text, i.Get("source", string.Empty), i.Get("chat", string.Empty)) { _Created = _ParseTime(i.Get("created", string.Empty)) });
					}
				}
			}
			catch(Exception) {}
		}
		return rval;
	}


	/// <summary>Saves the data of a connection: all chats except empty ones that are not the current chat, each with its last
	///          <see cref="_MAX_MESSAGES"/> messages, and the memory.</summary>
	/// <param name="key">Key of the connection.</param>
	/// <param name="data">Data.</param>
	internal void _Save(string key, _ConnectionData data)
	{
		lock(_Lock)
		{
			try
			{
				Directory.CreateDirectory(_Directory);

				DdnElement cfg = Ddn.Create();
				cfg.Set("notes", data._Notes);
				cfg.Set("schema", data._SchemaAllowed);
				cfg.Set("current", data._Current._Id);
				cfg.Set("sourcesallowed", data._SourcesAllowed);

				int k = 0;
				foreach(_Source i in data._Sources)
				{
					DdnElement s = cfg["sources"].Element("s" + (k++).ToString("D4"));
					s.Set("path", i._Path);
					if(i._Filter.Trim().Length > 0) { s.Set("filter", i._Filter.Trim()); }
					if(i._Description.Trim().Length > 0) { s.Set("description", i._Description.Trim()); }
				}

				int n = 0;
				foreach(_Chat i in data._Chats.Where(m => (m._Messages.Count > 0) || (m == data._Current)))
				{
					DdnElement c = cfg["chats"].Element("c" + (n++).ToString("D4"));
					c.Set("id", i._Id);
					if(i._Title.Length > 0) { c.Set("title", i._Title); }
					c.Set("created", i._Created.ToString("o", CultureInfo.InvariantCulture));
					c.Set("changed", i._Changed.ToString("o", CultureInfo.InvariantCulture));
					if(i._Summary.Length > 0) { c.Set("summary", i._Summary); }
					_SaveMessages(c, i._Messages);
				}

				n = 0;
				foreach(_MemoryEntry i in data._Memory)
				{
					DdnElement m = cfg["memory"].Element("e" + (n++).ToString("D4"));
					m.Set("text", i._Text);
					if(i._Source.Length > 0) { m.Set("source", i._Source); }
					if(i._ChatId.Length > 0) { m.Set("chat", i._ChatId); }
					m.Set("created", i._Created.ToString("o", CultureInfo.InvariantCulture));
				}
				cfg.Save(_GetFileName(key));
			}
			catch(Exception) {}
		}
	}


	/// <summary>Deletes the data of a connection.</summary>
	/// <param name="key">Key of the connection.</param>
	internal void _Delete(string key)
	{
		lock(_Lock)
		{
			try
			{
				File.Delete(_GetFileName(key));
			}
			catch(Exception) {}
		}
	}
}
