namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Data.Databases.PlugIns.AiAssistant;
using Robbiblubber.Spellbook;



/// <summary>This class tests Joey's chats and memory: several chats per connection, storage, the old file format, the memory
///          sent to the model and the window that manages them.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class JoeyChatsTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the temporary directory.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), $"rqoon-joey-{Guid.NewGuid():N}");
	}


	/// <summary>Deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		try { Directory.Delete(_Dir, true); }
		catch(Exception) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates data with a chat with one question and one answer.</summary>
	/// <param name="question">Question.</param>
	/// <returns>Returns the data.</returns>
	private static _ConnectionData _Create(string question)
	{
		_ConnectionData rval = new();
		rval._Messages.Add(new _ChatEntry(_ChatEntry._USER, question));
		rval._Messages.Add(new _ChatEntry(_ChatEntry._ASSISTANT, "Answer to " + question));
		rval._Touch();
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>A new chat keeps the old one; an empty chat is not duplicated and is dropped when another chat is selected.</summary>
	[Test]
	public void Data_NewSelectRemove()
	{
		_ConnectionData data = _Create("First");
		_Chat first = data._Current;

		_Chat second = data._NewChat();
		Assert.That(second, Is.Not.SameAs(first));
		Assert.That(data._NewChat(), Is.SameAs(second));
		Assert.That(data._Chats, Has.Count.EqualTo(2));
		Assert.That(data._Messages, Is.Empty);

		data._Select(first);
		Assert.That(data._Current, Is.SameAs(first));
		Assert.That(data._Chats, Is.EqualTo(new[] { first }));
		Assert.That(data._Messages, Has.Count.EqualTo(2));

		data._NewChat();
		data._Messages.Add(new _ChatEntry(_ChatEntry._USER, "Second"));
		_Chat third = data._Current;
		Assert.That(data._Remove(third), Is.True);
		Assert.That(data._Current, Is.SameAs(first));
		Assert.That(data._Remove(first), Is.True);
		Assert.That(data._Chats, Has.Count.EqualTo(1));
		Assert.That(data._Messages, Is.Empty);
		Assert.That(() => data._Select(first), Throws.ArgumentException);
	}


	/// <summary>The title comes from the first line of the first question, shortened; a title given by the user wins.</summary>
	[Test]
	public void Chat_Title()
	{
		_Chat chat = new();
		Assert.That(_Chat._DeriveTitle(chat._Messages), Is.Empty);

		chat._Messages.Add(new _ChatEntry(_ChatEntry._ASSISTANT, "Hello"));
		chat._Messages.Add(new _ChatEntry(_ChatEntry._USER, "\n  Which   orders\nare open?"));
		Assert.That(chat._DisplayTitle, Is.EqualTo("Which orders"));

		chat._Messages[1]._Text = new string('x', 100);
		Assert.That(_Chat._DeriveTitle(chat._Messages), Has.Length.EqualTo(_Chat._MAX_TITLE_LENGTH).And.EndsWith("…"));

		chat._Title = "Reports";
		Assert.That(chat._DisplayTitle, Is.EqualTo("Reports"));
	}


	/// <summary>Chats, the current chat and the memory are stored; empty chats other than the current one are not.</summary>
	[Test]
	public void Store_Chats()
	{
		_ConnectionStore store = new(_Dir);
		_ConnectionData data = _Create("First");
		data._Summary = "Summary of the first chat";
		data._Current._Title = "Mine";
		_Chat first = data._Current;
		data._NewChat();
		data._Messages.Add(new _ChatEntry(_ChatEntry._USER, "Second"));
		data._Touch();
		data._Memory.Add(new _MemoryEntry("Amounts are in cents", "Mine"));
		data._Memory.Add(new _MemoryEntry("Line 1\nline 2"));
		data._Select(first);
		store._Save("k", data);

		_ConnectionData read = store._Load("k");
		Assert.That(read._Chats, Has.Count.EqualTo(2));
		Assert.That(read._Current._Id, Is.EqualTo(first._Id));
		Assert.That(read._Current._Title, Is.EqualTo("Mine"));
		Assert.That(read._Summary, Is.EqualTo("Summary of the first chat"));
		Assert.That(read._Messages.Select(m => m._Text), Is.EqualTo(new[] { "First", "Answer to First" }));
		Assert.That(read._Chats.Single(m => m != read._Current)._Messages.Single()._Text, Is.EqualTo("Second"));
		Assert.That(read._Chats.Select(m => m._Changed), Is.Ordered.Descending);
		Assert.That(read._Memory.Select(m => (m._Text, m._Source)), Is.EqualTo(new[] { ("Amounts are in cents", "Mine"), ("Line 1\nline 2", "") }));
		Assert.That(read._Memory[0]._Created, Is.EqualTo(data._Memory[0]._Created).Within(TimeSpan.FromSeconds(1)));

		read._NewChat();
		store._Save("k", read);
		Assert.That(store._Load("k")._Messages, Is.Empty);
		Assert.That(store._Load("k")._Chats, Has.Count.EqualTo(3));
	}


	/// <summary>A file of the old format, with the messages directly in it, becomes one chat.</summary>
	[Test]
	public void Store_OldFormat()
	{
		_ConnectionStore store = new(_Dir);
		Directory.CreateDirectory(_Dir);
		DdnElement cfg = Ddn.Create();
		cfg.Set("notes", "Old notes");
		cfg.Set("summary", "Old summary");
		DdnElement m = cfg["messages"].Element("m0000");
		m.Set("role", _ChatEntry._USER);
		m.Set("text", "Old question");
		cfg.Save(store._GetFileName("old"));

		_ConnectionData read = store._Load("old");
		Assert.That(read._Notes, Is.EqualTo("Old notes"));
		Assert.That(read._Chats, Has.Count.EqualTo(1));
		Assert.That(read._Summary, Is.EqualTo("Old summary"));
		Assert.That(read._Messages.Single()._Text, Is.EqualTo("Old question"));
	}


	/// <summary>The memory is added to the instructions as a list; the answer of the model is split into points.</summary>
	[Test]
	public void Prompts_Memory()
	{
		_ConnectionData data = new();
		Assert.That(_Prompts._AddMemory("Rules.", data._GetMemoryText()), Is.EqualTo("Rules."));

		data._Memory.Add(new _MemoryEntry("Amounts are in cents"));
		data._Memory.Add(new _MemoryEntry("Two\nlines"));
		data._Memory.Add(new _MemoryEntry("  "));
		Assert.That(data._GetMemoryText(), Is.EqualTo("- Amounts are in cents\n- Two lines"));
		string instructions = _Prompts._AddMemory("Rules.", data._GetMemoryText());
		Assert.That(instructions, Does.StartWith("Rules.\n\n").And.Contain("- Amounts are in cents\n- Two lines"));

		Assert.That(_Prompts._ParseMemory("- a\n\n* b\r\n• c\n```\nd"), Is.EqualTo(new[] { "a", "b", "c", "d" }));
		Assert.That(_Prompts._ParseMemory("   "), Is.Empty);
	}


	/// <summary>The window lists the chats, renames, deletes and opens them, and manages the memory.</summary>
	[Test]
	public void ManagerWindow()
	{
		_ConnectionData data = _Create("First");
		_Chat first = data._Current;
		data._NewChat();
		data._Messages.Add(new _ChatEntry(_ChatEntry._USER, "Second"));
		data._Touch();
		_Chat second = data._Current;

		using _ChatManagerWindow w = new(data, "Test");
		Assert.That(w._ListedChats, Is.EqualTo(new[] { second, first }));
		Assert.That(w._Changed, Is.False);

		w._Rename(first, "  Renamed ");
		Assert.That(first._DisplayTitle, Is.EqualTo("Renamed"));
		w._Rename(first, "First");
		Assert.That(first._Title, Is.Empty);
		Assert.That(w._Changed, Is.True);

		w._ConfirmForTest = m => false;
		w._SelectItems(true, second);
		Assert.That(w._DeleteChats(), Is.False);
		w._ConfirmForTest = m => true;
		Assert.That(w._DeleteChats(), Is.True);
		Assert.That(data._Current, Is.SameAs(first));
		Assert.That(w._ListedChats, Is.EqualTo(new[] { first }));

		w._EditForTest = m => "Amounts are in cents";
		Assert.That(w._AddMemory(), Is.True);
		Assert.That(data._Memory.Single()._Text, Is.EqualTo("Amounts are in cents"));
		w._EditForTest = m => m + " (EUR)";
		Assert.That(w._EditMemory(), Is.True);
		Assert.That(data._Memory.Single()._Text, Is.EqualTo("Amounts are in cents (EUR)"));
		w._EditForTest = m => null;
		Assert.That(w._EditMemory(), Is.False);
		Assert.That(w._DeleteMemory(), Is.True);
		Assert.That(data._Memory, Is.Empty);
	}


	/// <summary>Memory entries are linked to their chat; the link is stored, and forgetting a chat removes only its points.</summary>
	[Test]
	public void Memory_ChatLink()
	{
		_ConnectionStore store = new(_Dir);
		_ConnectionData data = _Create("First");
		_Chat first = data._Current;
		first._Title = "Orders";
		data._NewChat();
		data._Messages.Add(new _ChatEntry(_ChatEntry._USER, "Second"));
		data._Touch();
		_Chat second = data._Current;

		Assert.That(data._AddMemory(first, ["  Amounts are in cents ", "", "Status 3 is closed"]), Is.EqualTo(2));
		Assert.That(data._AddMemory(second, ["Customers have numbers"]), Is.EqualTo(1));
		data._Memory.Add(new _MemoryEntry("Manual point", "Old source"));
		Assert.That(data._GetMemory(first).Select(m => m._Text), Is.EqualTo(new[] { "Amounts are in cents", "Status 3 is closed" }));

		first._Title = "Open orders";
		Assert.That(data._GetSource(data._Memory[0]), Is.EqualTo("Open orders"));
		Assert.That(data._GetSource(data._Memory[3]), Is.EqualTo("Old source"));

		store._Save("k", data);
		_ConnectionData read = store._Load("k");
		_Chat readFirst = read._Chats.Single(m => m._Id == first._Id);
		Assert.That(read._GetMemory(readFirst), Has.Count.EqualTo(2));
		Assert.That(read._Memory[3]._ChatId, Is.Empty);

		Assert.That(read._Forget(readFirst), Is.EqualTo(2));
		Assert.That(read._Memory.Select(m => m._Text), Is.EqualTo(new[] { "Customers have numbers", "Manual point" }));

		_Chat readSecond = read._Chats.Single(m => m._Id == second._Id);
		read._Remove(readSecond);
		Assert.That(read._GetSource(read._Memory[0]), Is.EqualTo(second._DisplayTitle));
	}


	/// <summary>The window shows which chats are remembered; checking a chat lets Joey pick points, unchecking forgets them.</summary>
	[Test]
	public void ManagerWindow_Remember()
	{
		_ConnectionData data = _Create("First");
		_Chat first = data._Current;
		data._NewChat();
		data._Messages.Add(new _ChatEntry(_ChatEntry._USER, "Second"));
		data._Touch();
		_Chat second = data._Current;
		data._AddMemory(second, ["Customers have numbers"]);

		using _ChatManagerWindow w = new(data, "Test");
		Assert.That(w._RememberedChats, Is.EqualTo(new[] { second }));

		Assert.That(w._RememberChatAsync(first).GetAwaiter().GetResult(), Is.False, "no picker");

		int calls = 0;
		w._Picker = (chat, token) => { calls++; return Task.FromResult<List<string>?>(chat._Messages.Select(m => "About " + m._Text).ToList()); };
		w._ReviewForTest = m => null;
		Assert.That(w._RememberChatAsync(first).GetAwaiter().GetResult(), Is.False, "review cancelled");
		Assert.That(data._GetMemory(first), Is.Empty);

		w._ReviewForTest = m => m.Take(1).ToList();
		Assert.That(w._RememberChatAsync(first).GetAwaiter().GetResult(), Is.True);
		Assert.That(calls, Is.EqualTo(2));
		Assert.That(data._GetMemory(first).Single()._Text, Is.EqualTo("About First"));
		Assert.That(w._RememberedChats, Is.EquivalentTo(new[] { first, second }));
		Assert.That(w._StatusText, Is.Not.Empty);
		Assert.That(w._Changed, Is.True);

		w._Picker = (chat, token) => Task.FromResult<List<string>?>([]);
		Assert.That(w._RememberChatAsync(second).GetAwaiter().GetResult(), Is.False, "nothing found");

		w._Picker = (chat, token) => Task.FromResult<List<string>?>(["About First", "About the answer", "About First"]);
		w._ReviewForTest = m => m;
		Assert.That(w._RememberChatAsync(first).GetAwaiter().GetResult(), Is.True, "replaces");
		Assert.That(data._GetMemory(first).Select(m => m._Text), Is.EqualTo(new[] { "About First", "About the answer" }));
		Assert.That(w._StatusText, Is.EqualTo(_ChatManagerWindow._GetRememberedText(1, 2)));
		w._Picker = (chat, token) => Task.FromResult<List<string>?>(["About First"]);
		Assert.That(w._RememberChatAsync(first).GetAwaiter().GetResult(), Is.True);

		w._ConfirmForTest = m => false;
		Assert.That(w._ForgetChat(first), Is.False);
		Assert.That(data._GetMemory(first), Has.Count.EqualTo(1));
		w._ConfirmForTest = m => true;
		Assert.That(w._ForgetChat(first), Is.True);
		Assert.That(w._ForgetChat(first), Is.False, "nothing left");
		Assert.That(w._RememberedChats, Is.EqualTo(new[] { second }));
		Assert.That(data._Memory.Single()._Text, Is.EqualTo("Customers have numbers"));
	}


	/// <summary>Showing the window does not change the memory: the list view raises ItemCheck for checked items when its handle
	///          is created.</summary>
	[Test]
	public void ManagerWindow_ShowKeepsMemory()
	{
		_ConnectionData data = _Create("First");
		_Chat first = data._Current;
		data._AddMemory(first, ["Amounts are in cents"]);
		data._NewChat();
		data._Messages.Add(new _ChatEntry(_ChatEntry._USER, "Second"));
		data._Touch();

		using _ChatManagerWindow w = new(data, "Test") { StartPosition = FormStartPosition.Manual, Location = new Point(-20000, -20000) };
		int calls = 0;
		w._Picker = (chat, token) => { calls++; return Task.FromResult<List<string>?>(["Picked"]); };
		w._ReviewForTest = m => m;
		w._ConfirmForTest = m => true;
		w.Show();
		for(int k = 0; k < 10; k++) { Application.DoEvents(); }

		Assert.That(calls, Is.Zero);
		Assert.That(data._Memory.Select(m => m._Text), Is.EqualTo(new[] { "Amounts are in cents" }));
		Assert.That(w._RememberedChats, Is.EqualTo(new[] { first }));
		Assert.That(w._Changed, Is.False);
		w.Close();
	}


	/// <summary>Explain, Improve, Complete and Plan need a selection or a statement at the cursor.</summary>
	[Test]
	public void ChatPanel_HasStatement()
	{
		Assert.That(_ChatPanel._HasStatementAt(null), Is.False);
		Assert.That(_ChatPanel._HasStatementAt(new _Editor { Text = "  \n" }), Is.False);
		Assert.That(_ChatPanel._HasStatementAt(new _Editor { Text = "SELECT 1", SelectionStart = 0, SelectionLength = 6 }), Is.True);
		Assert.That(_ChatPanel._HasStatementAt(new _Editor { Text = "SELECT 1", CurrentStatement = new SqlStatement("SELECT 1", 0, 8, SqlStatementKind.QUERY, "SELECT") }), Is.True);
		Assert.That(_ChatPanel._HasStatementAt(new _Editor { Text = "SELECT 1", CurrentStatement = new SqlStatement("SELECT 1", 4, 8, SqlStatementKind.QUERY, "SELECT") }), Is.False, "outside the text");
	}


	/// <summary>Remembering a chat again replaces its points: the order stays, unchanged points keep their date, duplicates
	///          are left out; the request sends the points of the chat and of the other chats.</summary>
	[Test]
	public void Memory_Replace()
	{
		_ConnectionData data = _Create("First");
		_Chat first = data._Current;
		data._NewChat();
		data._Messages.Add(new _ChatEntry(_ChatEntry._USER, "Second"));
		data._Touch();
		_Chat second = data._Current;

		data._AddMemory(first, ["Amounts are in cents", "Status 3 is closed"]);
		data._AddMemory(second, ["Customers have numbers"]);
		DateTime created = new(2026, 1, 2, 3, 4, 5);
		data._GetMemory(first)[0]._Created = created;

		string request = _Prompts._GetMemoryRequest(first._Messages, data._GetMemory(first).Select(m => m._Text),
													data._Memory.Where(m => m._ChatId != first._Id).Select(m => m._Text));
		Assert.That(request, Does.StartWith("Already remembered from other conversations (do not repeat these):\n- Customers have numbers\n\n"));
		Assert.That(request, Does.Contain("(your answer replaces these):\n- Amounts are in cents\n- Status 3 is closed\n\nConversation:\n\nUser: First"));
		Assert.That(_Prompts._GetMemoryRequest(first._Messages, [], []), Does.StartWith("Conversation:"));
		Assert.That(_Prompts._MEMORY_INSTRUCTIONS, Does.Contain("replaces them"));

		Assert.That(data._SetMemory(first, ["Amounts are in cents", " Status 4 is closed ", "", "Amounts are in cents"]), Is.EqualTo(2));
		Assert.That(data._Memory.Select(m => m._Text), Is.EqualTo(new[] { "Amounts are in cents", "Status 4 is closed", "Customers have numbers" }));
		Assert.That(data._Memory[0]._Created, Is.EqualTo(created));
		Assert.That(data._Memory[1]._Created, Is.Not.EqualTo(created));
		Assert.That(data._Memory[1]._ChatId, Is.EqualTo(first._Id));

		Assert.That(data._SetMemory(first, []), Is.Zero);
		Assert.That(data._Memory.Single()._Text, Is.EqualTo("Customers have numbers"));
		Assert.That(data._SetMemory(first, ["New"]), Is.EqualTo(1));
		Assert.That(data._Memory.Last()._Text, Is.EqualTo("New"));

		Assert.That(_ChatManagerWindow._GetRememberedText(0, 3), Does.Contain("3"));
		Assert.That(_ChatManagerWindow._GetRememberedText(2, 0), Is.Not.EqualTo(_ChatManagerWindow._GetRememberedText(2, 1)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Editor                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements an editor for the tests.</summary>
	private sealed class _Editor: IPlugInEditor
	{
		/// <inheritdoc/>
		public string Text
		{
			get; init;
		} = string.Empty;


		/// <inheritdoc/>
		public string SelectedText
		{
			get { return Text.Substring(SelectionStart, SelectionLength); }
		}


		/// <inheritdoc/>
		public bool IsReadOnly
		{
			get { return false; }
		}


		/// <inheritdoc/>
		public int SelectionStart
		{
			get; init;
		}


		/// <inheritdoc/>
		public int SelectionLength
		{
			get; init;
		}


		/// <inheritdoc/>
		public SqlStatement? CurrentStatement
		{
			get; init;
		}


		/// <inheritdoc/>
		public void Insert(string text) {}


		/// <inheritdoc/>
		public void Replace(int start, int length, string text) {}


		/// <inheritdoc/>
		public void Select(int start, int length) {}


		/// <inheritdoc/>
		public string GetExecutionText(out int offset)
		{
			offset = 0;
			return Text;
		}
	}
}
