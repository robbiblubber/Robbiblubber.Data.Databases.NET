namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class is the base of the commands of MongoDB connections that open an editor, such as New ›
///          Collection… or Properties….</summary>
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
