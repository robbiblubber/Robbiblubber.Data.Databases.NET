namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class tests the column list of folders (<see cref="CatalogFolder.GetColumnListAsync"/>) and if providers and
///          plug-ins have help (<see cref="DbProviderDescriptor.ProvidesHelp"/>, <see cref="IPlugIn.ProvidesHelp"/>).</summary>
[TestFixture]
public class CatalogFolderTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// nested classes                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a plug-in with a help page.</summary>
	[PlugIn("Help Test", "robbiblubber.org", HelpUrl = "https://robbiblubber.org/help")]
	private sealed class _HelpPlugIn: IPlugIn
	{
		/// <inheritdoc/>
		public void Initialize(IPlugInHost host)
		{}
	}


	/// <summary>This class implements a plug-in without help.</summary>
	[PlugIn("No Help Test", "robbiblubber.org", HelpUrl = "not a url")]
	private sealed class _NoHelpPlugIn: IPlugIn
	{
		/// <inheritdoc/>
		public void Initialize(IPlugInHost host)
		{}
	}


	/// <summary>This class implements a plug-in that shows its own help.</summary>
	[PlugIn("Own Help Test", "robbiblubber.org")]
	private sealed class _OwnHelpPlugIn: IPlugIn
	{
		/// <inheritdoc/>
		public bool ProvidesHelp
		{
			get { return true; }
		}


		/// <inheritdoc/>
		public void Initialize(IPlugInHost host)
		{}


		/// <inheritdoc/>
		public bool ShowHelp()
		{
			return true;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a table with a folder of columns, an empty folder of columns and a folder of indexes.</summary>
	/// <returns>Returns the folders.</returns>
	private static (CatalogFolder Columns, CatalogFolder Empty, CatalogFolder Indexes) _CreateFolders()
	{
		CatalogFolder? columns = null, empty = null, indexes = null;
		TestProvider provider = new()
		{
			CatalogFactory = m => new TestCatalog(m, c =>
				[new TestCatalogItem(c, null, "public", CatalogKind.Schema, s =>
					[new TestCatalogItem(c, s, "customers", CatalogKind.Table, t =>
						[columns = new CatalogFolder(c, t, "databases:folder.columns", "Columns",
													 (f, n) => Task.FromResult<IReadOnlyList<ICatalogItem>>(
														 [new TestColumnItem(c, f, "id", "INTEGER"), new TestColumnItem(c, f, "first name", "TEXT"),
														  new TestCatalogItem(c, f, "not a column", CatalogKind.Index)]),
													 contentKind: CatalogKind.Column),
						 empty = new CatalogFolder(c, t, "databases:folder.columns", "Columns", (f, n) => Task.FromResult<IReadOnlyList<ICatalogItem>>([]),
												   contentKind: CatalogKind.Column),
						 indexes = new CatalogFolder(c, t, "databases:folder.indexes", "Indexes",
													 (f, n) => Task.FromResult<IReadOnlyList<ICatalogItem>>([new TestCatalogItem(c, f, "ix", CatalogKind.Index)]),
													 contentKind: CatalogKind.Index)])])])
		};

		ICatalogItem table = provider.Catalog.Items[0].GetChildrenAsync().AsTask().GetAwaiter().GetResult()[0];
		table.GetChildrenAsync().AsTask().GetAwaiter().GetResult();
		return (columns!, empty!, indexes!);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the names and the qualified names of the columns of a folder.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task ColumnList()
	{
		(CatalogFolder columns, CatalogFolder empty, CatalogFolder indexes) = _CreateFolders();

		Assert.That(columns.ChildrenLoaded, Is.False);
		Assert.That(await columns.GetColumnListAsync(false), Is.EqualTo("id, first name"));
		Assert.That(columns.ChildrenLoaded, Is.True);
		Assert.That(await columns.GetColumnListAsync(true), Is.EqualTo("public.customers.id, public.customers.first name"));
		Assert.That(await empty.GetColumnListAsync(false), Is.Empty);
		Assert.That(await indexes.GetColumnListAsync(false), Is.Null);
	}


	/// <summary>Tests if providers have help.</summary>
	[Test]
	public void ProvidesHelp_Providers()
	{
		Assert.That(new SqliteProviderDescriptor().ProvidesHelp, Is.True);
		Assert.That(new TestProviderDescriptor().ProvidesHelp, Is.False);
	}


	/// <summary>Tests if plug-ins have help.</summary>
	[Test]
	public void ProvidesHelp_PlugIns()
	{
		Assert.That(((IPlugIn) new _HelpPlugIn()).ProvidesHelp, Is.True);
		Assert.That(((IPlugIn) new _NoHelpPlugIn()).ProvidesHelp, Is.False);
		Assert.That(((IPlugIn) new _OwnHelpPlugIn()).ProvidesHelp, Is.True);
		Assert.That(((IPlugIn) new _NoHelpPlugIn()).ShowHelp(), Is.False);
	}
}
