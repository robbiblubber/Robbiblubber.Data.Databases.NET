namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class provides a base implementation for the command "Process List…" of the providers of the MySQL family: it
///          opens the window with the connections of the server, their transactions and lock waits.</summary>
/// <remarks>Derived classes are marked with <see cref="CatalogCommandAttribute"/> for their provider.</remarks>
[SupportedOSPlatform("windows")]
public abstract class MySqlBaseProcessListCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	protected MySqlBaseProcessListCommand()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "processes"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.MONITOR; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "mysqlbase:command.processes".LookUp("&Process List…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for the server and the databases; for a database, the window can show its connections alone.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is MySqlBaseServerItem) || (item is MySqlBaseDatabaseItem));
	}


	/// <inheritdoc/>
	/// <remarks>The window is not modal; the command returns when it is shown.</remarks>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		_ProcessListWindow._Show(context.Item, context);
		return Task.FromResult(CatalogCommandResult.None);
	}
}
