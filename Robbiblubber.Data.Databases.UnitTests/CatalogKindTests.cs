namespace Robbiblubber.Data.Databases.UnitTests;



/// <summary>This class tests <see cref="CatalogKind"/>.</summary>
[TestFixture]
public class CatalogKindTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests keys, equality and locale symbols.</summary>
	[Test]
	public void KeysAndSymbols()
	{
		CatalogKind package = new("oracle.package", "Package");

		Assert.That(new CatalogKind("table"), Is.EqualTo(CatalogKind.Table));
		Assert.That(CatalogKind.Table.IsSpecific, Is.False);
		Assert.That(package.IsSpecific, Is.True);
		Assert.That(CatalogKind.Table.LocaleSymbol, Is.EqualTo("databases:kind.table"));
		Assert.That(package.LocaleSymbol, Is.EqualTo("oracle:kind.package"));
		Assert.That(default(CatalogKind).Key, Is.Empty);
	}


	/// <summary>Tests base kinds.</summary>
	[Test]
	public void BaseKind()
	{
		CatalogKind package = new("oracle.package", "Package", CatalogKind.Procedure);

		Assert.That(package.Base, Is.EqualTo(CatalogKind.Procedure));
		Assert.That(package.Base!.Value.Text, Is.EqualTo(CatalogKind.Procedure.Text));
		Assert.That(package, Is.Not.EqualTo(CatalogKind.Procedure));
		Assert.That(new CatalogKind("oracle.dblink").Base, Is.Null);
		Assert.That(CatalogKind.Table.Base, Is.Null);
	}


	/// <summary>Tests that invalid base kinds are rejected.</summary>
	[Test]
	public void BaseKind_Invalid()
	{
		CatalogKind package = new("oracle.package", "Package");

		Assert.Throws<ArgumentException>(() => _ = new CatalogKind("oracle.body", "Body", package));
		Assert.Throws<ArgumentException>(() => _ = new CatalogKind("table", "Table", CatalogKind.Table));
		Assert.Throws<ArgumentException>(() => _ = new CatalogKind(string.Empty));
	}
}
