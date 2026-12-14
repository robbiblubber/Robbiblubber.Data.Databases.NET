namespace Robbiblubber.Data.Databases.UnitTests;



/// <summary>This class implements a catalog for tests whose items are built by the test.</summary>
public sealed class TestCatalog: CatalogBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="build">Function that creates the root items.</param>
	public TestCatalog(IDbProvider provider, Func<TestCatalog, IReadOnlyList<ICatalogItem>> build): base(provider)
	{
		Build = build;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the function that creates the root items.</summary>
	public Func<TestCatalog, IReadOnlyList<ICatalogItem>> Build
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogBase                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogItem> _CreateItems()
	{
		return Build(this);
	}
}
