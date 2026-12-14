namespace Robbiblubber.Data.Databases.UnitTests;

using System.Net;
using System.Net.Http;
using System.Runtime.Versioning;
using System.Text.Json;

using Robbiblubber.Data.Databases.Client;
using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests the feedback window (Help &gt; Give Feedback), the star rating, Help &gt; Help On and the text that
///          Copy Name copies for a folder of columns.</summary>
/// <remarks>The feedback is not sent over the network: the tests answer the requests with a handler of their own.</remarks>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class FeedbackTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// nested classes                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class answers HTTP requests for the tests.</summary>
	private sealed class _Handler: HttpMessageHandler
	{
		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="status">Status of the answers.</param>
		/// <param name="wait">Determines if the handler waits until the request is cancelled.</param>
		public _Handler(HttpStatusCode status, bool wait = false)
		{
			Status = status;
			Wait = wait;
		}


		/// <summary>Gets the status of the answers.</summary>
		public HttpStatusCode Status
		{
			get;
		}


		/// <summary>Gets if the handler waits until the request is cancelled.</summary>
		public bool Wait
		{
			get;
		}


		/// <summary>Gets the requests: address, content type and content.</summary>
		public List<(string Url, string? ContentType, string Content)> Requests
		{
			get;
		} = new();


		/// <inheritdoc/>
		protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
		{
			Requests.Add((request.RequestUri!.AbsoluteUri, request.Content?.Headers.ContentType?.MediaType, await request.Content!.ReadAsStringAsync(cancellationToken)));
			if(Wait) { await Task.Delay(Timeout.Infinite, cancellationToken); }
			return new HttpResponseMessage(Status) { ReasonPhrase = Status.ToString() };
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Synchronization context before the test.</summary>
	private SynchronizationContext? _Context = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the synchronization context of Windows Forms.</summary>
	[SetUp]
	public void SetupTest()
	{
		_Context = SynchronizationContext.Current;
		SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
	}


	/// <summary>Removes the handler and restores the synchronization context.</summary>
	[TearDown]
	public void TearDownTest()
	{
		_FeedbackWindow._CreateHandler = null;
		SynchronizationContext.SetSynchronizationContext(_Context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Waits for a task and processes the messages meanwhile.</summary>
	/// <typeparam name="T">Type of the result.</typeparam>
	/// <param name="task">Task.</param>
	/// <returns>Returns the result.</returns>
	private static T _Wait<T>(Task<T> task)
	{
		DateTime end = DateTime.Now.AddSeconds(10);
		while((!task.IsCompleted) && (DateTime.Now < end))
		{
			Application.DoEvents();
			Thread.Sleep(5);
		}
		Assert.That(task.IsCompleted, Is.True, "The task has not completed.");
		return task.GetAwaiter().GetResult();
	}


	/// <summary>Creates a window that shows no messages.</summary>
	/// <returns>Returns the window.</returns>
	private static _FeedbackWindow _CreateWindow()
	{
		_FeedbackWindow rval = new() { _ShowMessages = false, StartPosition = FormStartPosition.Manual, Location = new(-20000, -20000) };
		rval.Show();
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the JSON of the feedback.</summary>
	[Test]
	public void Json()
	{
		string json = _FeedbackWindow._CreateJson("b", "4.0.1", "  me@example.org ", "It \"crashes\"\nsometimes. ", null, 7);
		Assert.That(json, Is.EqualTo("{\"type\":\"b\",\"appkey\":\"rqoon\",\"appv\":\"4.0.1\",\"contact\":\"me@example.org\",\"text\":\"It \\u0022crashes\\u0022\\nsometimes.\",\"sysinfo\":null,\"stars\":5}"));

		using JsonDocument doc = JsonDocument.Parse(_FeedbackWindow._CreateJson("f", "4.0", string.Empty, "Ä", "OS: x", -1));
		Assert.That(doc.RootElement.GetProperty("text").GetString(), Is.EqualTo("Ä"));
		Assert.That(doc.RootElement.GetProperty("stars").GetInt32(), Is.Zero);
		Assert.That(doc.RootElement.GetProperty("sysinfo").GetString(), Is.EqualTo("OS: x"));
		Assert.That(_FeedbackWindow._Types.Select(m => m.Code), Is.EqualTo(new[] { "f", "b", "p", "s" }));
	}


	/// <summary>Tests the input: Send needs a text, the kind and the rating.</summary>
	[Test]
	public void Input()
	{
		using _FeedbackWindow w = _CreateWindow();
		Assert.That(w._Type, Is.EqualTo("f"));
		Assert.That(w._Rating, Is.Zero);
		Assert.That(w._Send.Enabled, Is.False);

		w._Text = "   ";
		Assert.That(w._Send.Enabled, Is.False);
		w._Text = "Nice";
		Assert.That(w._Send.Enabled, Is.True);

		w._Type = "s";
		Assert.That(w._Type, Is.EqualTo("s"));
		Assert.Throws<ArgumentException>(() => w._Type = "x");

		w._Rating = 9;
		Assert.That(w._Rating, Is.EqualTo(5));
	}


	/// <summary>Tests sending: the request, success and errors.</summary>
	[Test]
	public void Send()
	{
		_Handler ok = new(HttpStatusCode.Created);
		_FeedbackWindow._CreateHandler = () => ok;

		using(_FeedbackWindow w = _CreateWindow())
		{
			w._Type = "p";
			w._Contact = "me";
			w._Text = "More stars";
			w._Rating = 4;
			Assert.That(_Wait(w._SendFeedbackAsync()), Is.True);
			Assert.That(w.DialogResult, Is.EqualTo(DialogResult.OK));
			Assert.That(w._LastError, Is.Null);
		}

		(string url, string? type, string content) = ok.Requests.Single();
		Assert.That(url, Is.EqualTo(_FeedbackWindow._URL));
		Assert.That(type, Is.EqualTo("application/json"));
		using JsonDocument doc = JsonDocument.Parse(content);
		Assert.That(doc.RootElement.GetProperty("type").GetString(), Is.EqualTo("p"));
		Assert.That(doc.RootElement.GetProperty("appkey").GetString(), Is.EqualTo("rqoon"));
		Assert.That(doc.RootElement.GetProperty("appv").GetString(), Is.Not.Empty);
		Assert.That(doc.RootElement.GetProperty("contact").GetString(), Is.EqualTo("me"));
		Assert.That(doc.RootElement.GetProperty("text").GetString(), Is.EqualTo("More stars"));
		Assert.That(doc.RootElement.GetProperty("stars").GetInt32(), Is.EqualTo(4));
		Assert.That(doc.RootElement.GetProperty("sysinfo").GetString(), Does.StartWith("rqoon: ").And.Contains("\nOS: ").And.Contains("\n.NET: "));

		_FeedbackWindow._CreateHandler = () => new _Handler(HttpStatusCode.InternalServerError);
		using(_FeedbackWindow w = _CreateWindow())
		{
			w._Text = "Broken";
			w._SendSystemInfo = false;
			Assert.That(_Wait(w._SendFeedbackAsync()), Is.False);
			Assert.That(w._LastError, Does.Contain("500"));
			Assert.That(w.DialogResult, Is.EqualTo(DialogResult.None));
			Assert.That(w._Send.Enabled, Is.True);
			Assert.That(w._Text, Is.EqualTo("Broken"));
		}
		Assert.That(_FeedbackWindow._GetSystemInfo().Split('\n').Select(m => m.Split(':')[0]), Is.EqualTo(new[] { "rqoon", "OS", ".NET", "Language", "Providers", "Plug-ins" }));
	}


	/// <summary>Tests cancelling while the feedback is being sent.</summary>
	[Test]
	public void Send_Cancel()
	{
		_FeedbackWindow._CreateHandler = () => new _Handler(HttpStatusCode.OK, true);

		using _FeedbackWindow w = _CreateWindow();
		w._Text = "Slow";
		Task<bool> sending = w._SendFeedbackAsync();
		for(int i = 0; i < 10; i++) { Application.DoEvents(); }
		Assert.That(w._Send.Enabled, Is.False);

		w.CancelButton!.PerformClick();
		Assert.That(_Wait(sending), Is.False);
		Assert.That(w._LastError, Is.Null);
	}


	/// <summary>Tests the keyboard of the star rating.</summary>
	[Test]
	public void Stars()
	{
		using _StarRating stars = new();
		int changed = 0;
		stars._ValueChanged += (s, e) => changed++;

		Assert.That(stars._ProcessKey(Keys.Right), Is.True);
		stars._ProcessKey(Keys.Right);
		stars._ProcessKey(Keys.Up);
		Assert.That(stars._Rating, Is.EqualTo(3));
		stars._ProcessKey(Keys.Left);
		Assert.That(stars._Rating, Is.EqualTo(2));
		stars._ProcessKey(Keys.D5);
		Assert.That(stars._Rating, Is.EqualTo(5));
		stars._ProcessKey(Keys.Right);
		Assert.That(stars._Rating, Is.EqualTo(5));
		stars._ProcessKey(Keys.NumPad1);
		Assert.That(stars._Rating, Is.EqualTo(1));
		stars._ProcessKey(Keys.Delete);
		Assert.That(stars._Rating, Is.Zero);
		stars._ProcessKey(Keys.End);
		Assert.That(stars._Rating, Is.EqualTo(5));
		Assert.That(stars._ProcessKey(Keys.A), Is.False);
		Assert.That(stars._ProcessKey(Keys.Control | Keys.Right), Is.False);
		Assert.That(changed, Is.EqualTo(8));
	}


	/// <summary>Tests Help On: it lists the providers that have help.</summary>
	[Test]
	public void HelpOn()
	{
		DbProviders.Register(new TestProviderDescriptor());
		DbProviders.Register(new SqliteProviderDescriptor());

		using Form form = new();
		using ToolStripMenuItem menu = new("Help On");
		_Help._FillHelpOn(menu, form);

		string[] names = menu.DropDownItems.OfType<ToolStripMenuItem>().Select(m => m.Text!).ToArray();
		// the menu items open a window, so their texts end with an ellipsis
		Assert.That(names, Does.Contain("SQLite…"));
		Assert.That(names, Does.Not.Contain(new TestProviderDescriptor().DisplayName + "…"));
		Assert.That(menu.Enabled, Is.True);

		_Help._FillHelpOn(menu, form);
		Assert.That(menu.DropDownItems.OfType<ToolStripMenuItem>().Count(), Is.EqualTo(names.Length));
		Assert.That(_Help._GetHelpTopics().Select(m => m.Name + "…"), Is.EqualTo(names));
	}


	/// <summary>Tests the text of Copy Name and Copy Qualified Name for a folder of columns, other folders and other items.</summary>
	[Test]
	public void CopyText()
	{
		CatalogFolder? columns = null, indexes = null;
		TestProvider provider = new()
		{
			CatalogFactory = m => new TestCatalog(m, c =>
				[new TestCatalogItem(c, null, "main", CatalogKind.Schema, s =>
					[new TestCatalogItem(c, s, "t", CatalogKind.Table, t =>
						[columns = new CatalogFolder(c, t, "databases:folder.columns", "Columns",
													 (f, n) => Task.FromResult<IReadOnlyList<ICatalogItem>>([new TestColumnItem(c, f, "a", "INTEGER"), new TestColumnItem(c, f, "b", "TEXT")]),
													 contentKind: CatalogKind.Column),
						 indexes = new CatalogFolder(c, t, "databases:folder.indexes", "Indexes", (f, n) => Task.FromResult<IReadOnlyList<ICatalogItem>>([]))])])])
		};
		ICatalogItem table = _Wait(provider.Catalog.Items[0].GetChildrenAsync().AsTask())[0];
		_Wait(table.GetChildrenAsync().AsTask());

		Assert.That(_Wait(CatalogTreeView.GetCopyTextAsync(columns!, false)), Is.EqualTo("a, b"));
		Assert.That(_Wait(CatalogTreeView.GetCopyTextAsync(columns!, true)), Is.EqualTo("main.t.a, main.t.b"));
		Assert.That(_Wait(CatalogTreeView.GetCopyTextAsync(indexes!, false)), Is.Null);
		Assert.That(_Wait(CatalogTreeView.GetCopyTextAsync(table, false)), Is.EqualTo("t"));
		Assert.That(_Wait(CatalogTreeView.GetCopyTextAsync(table, true)), Is.EqualTo("main.t"));
	}
}
