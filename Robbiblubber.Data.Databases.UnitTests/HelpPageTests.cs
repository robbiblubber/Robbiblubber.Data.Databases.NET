namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Client;
using Robbiblubber.Data.Databases.MariaDb;
using Robbiblubber.Data.Databases.MongoDb;
using Robbiblubber.Data.Databases.MySql;
using Robbiblubber.Data.Databases.Odbc;
using Robbiblubber.Data.Databases.Oracle;
using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Data.Databases.PostgreSql;
using Robbiblubber.Data.Databases.SharepointTables;
using Robbiblubber.Data.Databases.Sqlite;
using Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class tests the pages of providers and plug-ins in the help of rqoon (<see cref="DbProviderAttribute.HelpPage"/>,
///          <see cref="PlugInAttribute.HelpPage"/>) and how the client finds and opens them.</summary>
[TestFixture]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class HelpPageTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// nested classes                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a plug-in with a page in the help.</summary>
	[PlugIn("Page Test", "robbiblubber.org", HelpPage = "plugins#csv")]
	private sealed class _PagePlugIn: IPlugIn
	{
		/// <inheritdoc/>
		public void Initialize(IPlugInHost host)
		{}
	}


	/// <summary>This class implements a plug-in with an invalid page name.</summary>
	[PlugIn("Bad Page Test", "robbiblubber.org", HelpPage = "..\\plugins")]
	private sealed class _BadPagePlugIn: IPlugIn
	{
		/// <inheritdoc/>
		public void Initialize(IPlugInHost host)
		{}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Temporary help folder of a test.</summary>
	private string _Folder = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a temporary help folder with the page <c>en\plugins.html</c>.</summary>
	[SetUp]
	public void SetUp()
	{
		_Folder = Path.Combine(Path.GetTempPath(), "rqoon-help-" + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(Path.Combine(_Folder, "en"));
		File.WriteAllText(Path.Combine(_Folder, "en", "plugins.html"), "<html></html>");
	}


	/// <summary>Deletes the temporary help folder.</summary>
	[TearDown]
	public void TearDown()
	{
		try { Directory.Delete(_Folder, true); } catch(Exception) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests which page names are valid.</summary>
	[Test]
	public void IsHelpPage()
	{
		Assert.That(DbProviderDescriptor.IsHelpPage("provider-oracle"), Is.True);
		Assert.That(DbProviderDescriptor.IsHelpPage("plugins#csv"), Is.True);
		Assert.That(DbProviderDescriptor.IsHelpPage("my_page2"), Is.True);

		Assert.That(DbProviderDescriptor.IsHelpPage(null), Is.False);
		Assert.That(DbProviderDescriptor.IsHelpPage(string.Empty), Is.False);
		Assert.That(DbProviderDescriptor.IsHelpPage("..\\x"), Is.False);
		Assert.That(DbProviderDescriptor.IsHelpPage("a/b"), Is.False);
		Assert.That(DbProviderDescriptor.IsHelpPage("a b"), Is.False);
		Assert.That(DbProviderDescriptor.IsHelpPage("a.html"), Is.False);
		Assert.That(DbProviderDescriptor.IsHelpPage("a#b#c"), Is.False);
		Assert.That(DbProviderDescriptor.IsHelpPage("a#"), Is.False);
		Assert.That(DbProviderDescriptor.IsHelpPage("a\n"), Is.False);
	}


	/// <summary>Tests the help pages of the providers that come with rqoon: each is <c>provider-</c> and its key.</summary>
	[Test]
	public void Providers()
	{
		DbProviderDescriptor[] descriptors = [new SqliteProviderDescriptor(), new PostgreSqlProviderDescriptor(), new SqlServerProviderDescriptor(),
											  new MySqlProviderDescriptor(), new MariaDbProviderDescriptor(), new OracleProviderDescriptor(),
											  new MongoDbProviderDescriptor(), new OdbcProviderDescriptor(), new SharepointProviderDescriptor()];
		foreach(DbProviderDescriptor i in descriptors)
		{
			Assert.That(i.HelpPage, Is.EqualTo("provider-" + i.Key), i.DisplayName);
			Assert.That(i.HelpUrl, Is.Not.Null, i.DisplayName);
		}
		Assert.That(new TestProviderDescriptor().HelpPage, Is.Null);
	}


	/// <summary>Tests the help page of plug-ins.</summary>
	[Test]
	public void PlugIns()
	{
		Assert.That(_Help._GetHelpPage(new _PagePlugIn()), Is.EqualTo("plugins#csv"));
		Assert.That(_Help._GetHelpPage(new _BadPagePlugIn()), Is.Null);
	}


	/// <summary>Tests how a page is found: with and without anchor, in English when the language has no page, and not at all for
	///          missing pages and invalid names.</summary>
	[Test]
	public void FindPage()
	{
		string file = Path.Combine(_Folder, "en", "plugins.html");

		Assert.That(_Help._FindPage("plugins", _Folder), Is.EqualTo((file, (string?) null)));
		Assert.That(_Help._FindPage("plugins#csv", _Folder), Is.EqualTo((file, "csv")));
		Assert.That(_Help._FindPage("provider-oracle", _Folder), Is.Null);
		Assert.That(_Help._FindPage("..\\en\\plugins", _Folder), Is.Null);
		Assert.That(_Help._FindPage(null, _Folder), Is.Null);
	}


	/// <summary>Tests the redirect page for a page with an anchor.</summary>
	[Test]
	public void Redirect()
	{
		string file = Path.Combine(_Folder, "en", "plugins.html");
		string redirect = _Help._WriteRedirect(file, "csv", _Folder);

		Assert.That(redirect, Is.EqualTo(Path.Combine(_Folder, _Help._REDIRECT_FILE)));
		string text = File.ReadAllText(redirect);
		Assert.That(text, Does.Contain("http-equiv=\"refresh\""));
		Assert.That(text, Does.Contain(new Uri(file).AbsoluteUri + "#csv"));
	}
}
