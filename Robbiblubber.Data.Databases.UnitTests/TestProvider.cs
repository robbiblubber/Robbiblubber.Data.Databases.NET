namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;

using Microsoft.Data.Sqlite;

using Robbiblubber.Spellbook;



/// <summary>This class implements a provider for tests on an SQLite database.</summary>
public sealed class TestProvider: DbProviderBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the data source.</summary>
	public string DataSource
	{
		get; set;
	} = ":memory:";


	/// <summary>Gets or sets a timeout.</summary>
	public int Timeout
	{
		get; set;
	} = 30;


	/// <summary>Gets or sets the function that creates the catalog, NULL if the provider has no catalog.</summary>
	[Ddn.Ignore]
	public Func<TestProvider, ICatalog>? CatalogFactory
	{
		get; set;
	}


	/// <summary>Gets or sets a password.</summary>
	[DbSecret]
	public string Password
	{
		get; set;
	} = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderBase                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _BuildConnectionString()
	{
		return new SqliteConnectionStringBuilder() { DataSource = DataSource }.ConnectionString;
	}


	/// <inheritdoc/>
	protected override DbConnection _CreateConnection(string connectionString)
	{
		return new SqliteConnection(connectionString);
	}


	/// <inheritdoc/>
	/// <remarks>Uses <see cref="CatalogFactory"/>; throws a <see cref="NotSupportedException"/> if none is set.</remarks>
	protected override ICatalog _CreateCatalog()
	{
		if(CatalogFactory is null) { throw new NotSupportedException(); }
		return CatalogFactory(this);
	}
}
