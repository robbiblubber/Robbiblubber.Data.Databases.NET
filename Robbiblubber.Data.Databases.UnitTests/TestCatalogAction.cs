namespace Robbiblubber.Data.Databases.UnitTests;



/// <summary>This class implements a catalog action for tests that counts its executions and can fail.</summary>
public sealed class TestCatalogAction: ICatalogAction
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of executions.</summary>
	private int _Count = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Key.</param>
	/// <param name="options">Options.</param>
	public TestCatalogAction(string key, CatalogActionOption options)
	{
		Key = key;
		Options = options;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the number of executions.</summary>
	public int Count
	{
		get { return _Count; }
	}


	/// <summary>Gets or sets an exception the action throws, NULL to succeed.</summary>
	public Exception? Fail
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogAction                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get;
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "Test " + Key; }
	}


	/// <inheritdoc/>
	public CatalogActionOption Options
	{
		get;
	}


	/// <inheritdoc/>
	public string? GetSql(ICatalogItem item)
	{
		return "TEST " + Key.ToUpperInvariant() + " " + item.QualifiedName;
	}


	/// <inheritdoc/>
	public async ValueTask ExecuteAsync(ICatalogItem item, CancellationToken cancellationToken = default)
	{
		await Task.Yield();
		Interlocked.Increment(ref _Count);
		if(Fail is not null) { throw Fail; }
	}
}
