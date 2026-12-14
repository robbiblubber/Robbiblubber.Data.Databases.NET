namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class is the base of the row commands that edit whole documents.</summary>
/// <remarks>The commands are shown for edited results of <c>find()</c> on a collection (<see cref="MongoDbDocumentTarget"/>).</remarks>
[SupportedOSPlatform("windows")]
internal abstract class _DocumentCommand: ISqlRowCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Locale symbol of the menu text.</summary>
	private readonly string _Symbol;

	/// <summary>Default menu text.</summary>
	private readonly string _DefaultText;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Key.</param>
	/// <param name="symbol">Locale symbol of the menu text.</param>
	/// <param name="defaultText">Default menu text.</param>
	/// <param name="order">Position in the menu.</param>
	protected _DocumentCommand(string key, string symbol, string defaultText, int order)
	{
		Key = key;
		_Symbol = symbol;
		_DefaultText = defaultText;
		Order = order;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor of a document.</summary>
	/// <param name="context">Context.</param>
	/// <param name="target">Document target.</param>
	/// <param name="original">Document as it was read, NULL for a new document.</param>
	/// <returns>Returns the result for the rows.</returns>
	protected static SqlRowCommandResult _Show(SqlRowCommandContext context, MongoDbDocumentTarget target, MongoDB.Bson.BsonDocument? original)
	{
		CatalogCommandContext c = context.CreateCatalogContext(target.Collection);
		using _DocumentEditor editor = new(target, context.Interpreter, original, c);
		CatalogObjectDialog.Show(editor, c);

		return editor._RowResult;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISqlRowCommand                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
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
	public bool IsAvailable(SqlRowCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		return (MongoDbDocumentTarget.FromTarget(context.Target) is not null);
	}


	/// <inheritdoc/>
	/// <remarks>Not while a script runs on the interpreter.</remarks>
	public virtual string? GetDisabledText(SqlRowCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		return (context.Interpreter.IsBusy ? "mongodb:document.disabled.busy".LookUp("Not while a script is running.") : null);
	}


	/// <inheritdoc/>
	public abstract Task<SqlRowCommandResult> ExecuteAsync(SqlRowCommandContext context);
}
