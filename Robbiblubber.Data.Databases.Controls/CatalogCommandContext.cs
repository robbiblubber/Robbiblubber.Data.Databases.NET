namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class provides the context of an explorer command (<see cref="ICatalogCommand.ExecuteAsync"/>).</summary>
/// <remarks>The explorer creates the context; the application adds its services in
///          <see cref="CatalogTreeView.CommandExecuting"/>, for example the editor settings.</remarks>
[SupportedOSPlatform("windows")]
public sealed class CatalogCommandContext
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="item">Catalog item the command is executed for.</param>
	/// <param name="owner">Owner of the windows of the command, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token; it is cancelled when the explorer shows another catalog.</param>
	public CatalogCommandContext(ICatalogItem item, IWin32Window? owner, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(item);

		Item = item;
		Owner = owner;
		CancellationToken = cancellationToken;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog item the command is executed for.</summary>
	public ICatalogItem Item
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


	/// <summary>Gets the language of the connection.</summary>
	public ISqlLanguage Language
	{
		get { return Item.Catalog.Provider.Language; }
	}


	/// <summary>Gets or sets the function that applies the settings of the application to an SQL editor, NULL for none.</summary>
	/// <remarks>Windows of commands call it for their editors, so they look like the editors of the application.</remarks>
	public Action<SqlEditor>? ConfigureEditor
	{
		get; set;
	}


	/// <summary>Gets or sets the function that applies the settings of the application to a window of a command, NULL for none.</summary>
	/// <remarks><see cref="CatalogObjectDialog"/> calls it in its constructor, for example so the application saves and restores the
	///          size and position of the window; <see cref="Control.Name"/> of the window tells the kinds of windows apart.</remarks>
	public Action<Form>? ConfigureDialog
	{
		get; set;
	}


	/// <summary>Gets or sets the function that inserts a script into the editor of the application, NULL if there is none.</summary>
	/// <remarks>Windows of commands offer "Copy to Editor" only if it is set.</remarks>
	public Action<string>? CopyToEditor
	{
		get; set;
	}


	/// <summary>Gets or sets the function that opens a script in a new tab of the application, NULL if there is none.</summary>
	/// <remarks>Commands that create scripts, for example an export, offer a new tab as target only if it is set.</remarks>
	public Action<string>? OpenScript
	{
		get; set;
	}


	/// <summary>Gets or sets the catalog cache for the autocompletion of SQL editors, NULL for none.</summary>
	public SqlCatalogCache? CatalogCache
	{
		get; set;
	}


	/// <summary>Gets or sets the function that changes all connections of the application that belong to the explorer, NULL if
	///          there is none.</summary>
	/// <remarks><para>The function gets the change and if it is saved in the connection. The application applies the change to the
	///          connection of the explorer at once (errors are thrown), to its other open connections when they are idle, and to
	///          connections it opens later; with save, it also applies it to the saved connection and saves that.</para>
	///          <para>Without the function, commands apply the change to the provider of the catalog
	///          (<see cref="ApplyToConnectionsAsync"/>).</para></remarks>
	public Func<Func<IDbProvider, CancellationToken, Task>, bool, CancellationToken, Task>? ConfigureConnections
	{
		get; set;
	}


	/// <summary>Gets or sets if the application can save a change of the connection (<see cref="ConfigureConnections"/>).</summary>
	public bool CanSaveConnection
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Applies a change to the connections of the application (<see cref="ConfigureConnections"/>), or to the provider of
	///          the catalog if the application does not provide the function.</summary>
	/// <param name="change">Change.</param>
	/// <param name="save">Determines if the change is saved in the connection; ignored if <see cref="CanSaveConnection"/> is
	///                    FALSE.</param>
	/// <returns>Returns a task that completes when the change has been applied to the connection of the explorer.</returns>
	public Task ApplyToConnectionsAsync(Func<IDbProvider, CancellationToken, Task> change, bool save = false)
	{
		ArgumentNullException.ThrowIfNull(change);

		if(ConfigureConnections is not null) { return ConfigureConnections(change, (save && CanSaveConnection), CancellationToken); }
		return change(Item.Catalog.Provider, CancellationToken);
	}


	/// <summary>Applies the settings of the application and the catalog cache to an SQL editor.</summary>
	/// <param name="editor">Editor.</param>
	public void Configure(SqlEditor editor)
	{
		ArgumentNullException.ThrowIfNull(editor);

		editor.Language = Language;
		editor.CatalogCache = CatalogCache;
		ConfigureEditor?.Invoke(editor);
	}
}
