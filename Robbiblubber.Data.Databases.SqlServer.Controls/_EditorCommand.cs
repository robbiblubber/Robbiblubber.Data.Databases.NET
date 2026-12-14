namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class is the base of the commands of SQL Server connections that open a window or an editor, such as Session
///          Activity… or Switch to Database….</summary>
[SupportedOSPlatform("windows")]
internal abstract class _EditorCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Symbol of the text.</summary>
	private readonly string _Symbol;

	/// <summary>Default text.</summary>
	private readonly string _DefaultText;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Key.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="symbol">Symbol of the text.</param>
	/// <param name="defaultText">Default text.</param>
	/// <param name="order">Order in the menu.</param>
	protected _EditorCommand(string key, CatalogCommandKind kind, string symbol, string defaultText, int order)
	{
		Key = key;
		Kind = kind;
		_Symbol = symbol;
		_DefaultText = defaultText;
		Order = order;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if an item is a schema of a user in a database that can be accessed: not one that SQL Server maintains, such
	///          as <c>sys</c>, <c>INFORMATION_SCHEMA</c> or the schemas of the fixed database roles.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE if the item is a schema of a user, otherwise returns FALSE.</returns>
	internal static bool _IsUserSchema(ICatalogItem? item)
	{
		return (item is SqlServerSchemaItem { IsSystemSchema: false, Database.IsAccessible: true });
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
		get { return _Symbol.LookUp(_DefaultText); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get;
	}


	/// <inheritdoc/>
	public abstract bool IsAvailable(ICatalogItem item);


	/// <inheritdoc/>
	public abstract Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context);
}
