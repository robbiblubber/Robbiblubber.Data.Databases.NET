namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class provides the context of a row command (<see cref="ISqlRowCommand"/>).</summary>
/// <remarks>The result view creates the context; the application adds its services with
///          <see cref="SqlResultView.ConfigureRowCommand"/>, for example the editor settings.</remarks>
[SupportedOSPlatform("windows")]
public sealed class SqlRowCommandContext
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="interpreter">Interpreter the command writes with.</param>
	/// <param name="changes">Changes of the edited result.</param>
	/// <param name="row">Current row, NULL if there is none.</param>
	/// <param name="owner">Owner of the windows of the command, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	public SqlRowCommandContext(ISqlInterpreter interpreter, SqlTableChanges changes, SqlEditRow? row, IWin32Window? owner, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(interpreter);
		ArgumentNullException.ThrowIfNull(changes);

		Interpreter = interpreter;
		Changes = changes;
		Row = row;
		Owner = owner;
		CancellationToken = cancellationToken;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the interpreter: commands run their statements on it, so they belong to its session and transaction.</summary>
	public ISqlInterpreter Interpreter
	{
		get;
	}


	/// <summary>Gets the changes of the edited result.</summary>
	public SqlTableChanges Changes
	{
		get;
	}


	/// <summary>Gets the edit target of the result.</summary>
	public SqlEditTarget Target
	{
		get { return Changes.Target; }
	}


	/// <summary>Gets the current row, NULL if there is none.</summary>
	public SqlEditRow? Row
	{
		get;
	}


	/// <summary>Gets the owner of the windows of the command, NULL for none.</summary>
	public IWin32Window? Owner
	{
		get;
	}


	/// <summary>Gets the cancellation token.</summary>
	public CancellationToken CancellationToken
	{
		get;
	}


	/// <summary>Gets the language of the interpreter.</summary>
	public ISqlLanguage Language
	{
		get { return Interpreter.Language; }
	}


	/// <summary>Gets or sets the function that applies the settings of the application to an SQL editor, NULL for none.</summary>
	public Action<SqlEditor>? ConfigureEditor
	{
		get; set;
	}


	/// <summary>Gets or sets the function that applies the settings of the application to a window of a command, NULL for none.</summary>
	public Action<Form>? ConfigureDialog
	{
		get; set;
	}


	/// <summary>Gets or sets the function that inserts a script into the editor of the application, NULL if there is none.</summary>
	public Action<string>? CopyToEditor
	{
		get; set;
	}


	/// <summary>Gets or sets the catalog cache for the autocompletion of SQL editors, NULL for none.</summary>
	public SqlCatalogCache? CatalogCache
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the context of an explorer command for a catalog item with the services of this context, so that a row
	///          command can show its window with <see cref="CatalogObjectDialog"/>.</summary>
	/// <param name="item">Catalog item.</param>
	/// <returns>Returns the context.</returns>
	public CatalogCommandContext CreateCatalogContext(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		return new CatalogCommandContext(item, Owner, CancellationToken) { ConfigureEditor = ConfigureEditor, ConfigureDialog = ConfigureDialog, CopyToEditor = CopyToEditor,
																		   CatalogCache = CatalogCache };
	}
}
