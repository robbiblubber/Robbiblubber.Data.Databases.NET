namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements an explorer command for tests that counts its executions and can fail.</summary>
[SupportedOSPlatform("windows")]
public sealed class TestCatalogCommand: ICatalogCommand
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
	/// <param name="kind">Kind.</param>
	/// <param name="order">Order within the kind.</param>
	/// <param name="available">Determines for which items the command is available, NULL for all items.</param>
	public TestCatalogCommand(string key, CatalogCommandKind kind, int order = 0, Func<ICatalogItem, bool>? available = null)
	{
		Key = key;
		Kind = kind;
		Order = order;
		Available = available;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the number of executions.</summary>
	public int Count
	{
		get { return _Count; }
	}


	/// <summary>Gets or sets the condition of <see cref="IsAvailable"/>, NULL for all items.</summary>
	public Func<ICatalogItem, bool>? Available
	{
		get; set;
	}


	/// <summary>Gets or sets the result of the command.</summary>
	public CatalogCommandResult Result
	{
		get; set;
	} = CatalogCommandResult.None;


	/// <summary>Gets or sets an exception the command throws, NULL to succeed.</summary>
	public Exception? Fail
	{
		get; set;
	}


	/// <summary>Gets the context of the last execution.</summary>
	public CatalogCommandContext? LastContext
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get;
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get;
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "Test " + Key; }
	}


	/// <inheritdoc/>
	public int Order
	{
		get;
	}


	/// <inheritdoc/>
	public bool IsAvailable(ICatalogItem item)
	{
		return (Available?.Invoke(item) ?? true);
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		await Task.Yield();
		Interlocked.Increment(ref _Count);
		LastContext = context;
		if(Fail is not null) { throw Fail; }

		return Result;
	}
}
