namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the window "Privileges…" of PostgreSQL objects: the page "Privileges" on its own, for objects
///          without an editor (the database, schemas, functions, procedures, types and domains) and as a shortcut for the others.</summary>
[SupportedOSPlatform("windows")]
internal sealed class _PrivilegesEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Item.</summary>
	private readonly ICatalogItem _Item;

	/// <summary>Page.</summary>
	private readonly _PrivilegesPage _Page;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="item">Item.</param>
	/// <param name="page">Page with the privileges of the item.</param>
	internal _PrivilegesEditor(ICatalogItem item, _PrivilegesPage page)
	{
		_Item = item;
		_Page = page;
		Title = "postgresql:privileges.title".LookUp("Privileges: $name", ("name", (item is PostgreSqlColumnItem c) ? (c.Table.DisplayName + "." + c.DisplayName) : item.DisplayName));
		Pages = [page.Page];
		page.Changed += _Page_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the privileges of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the object no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(ICatalogItem item, CatalogCommandContext context)
	{
		_PrivilegesPage page = (await _PrivilegesPage._CreateAsync(item.Catalog, string.Empty, item, context.CancellationToken)
								?? throw new InvalidOperationException("postgresql:privileges.missing".LookUp("$name no longer exists.", ("name", item.QualifiedName))));

		using _PrivilegesEditor editor = new(item, page);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the page, for tests.</summary>
	internal _PrivilegesPage _PrivilegesPage
	{
		get { return _Page; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogObjectEditor                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? InputChanged;


	/// <inheritdoc/>
	public string Title
	{
		get;
	}


	/// <inheritdoc/>
	public IReadOnlyList<Control> Pages
	{
		get;
	}


	/// <inheritdoc/>
	public bool IsReadOnly
	{
		get { return false; }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get { return _Page.Error; }
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		return _Page.GetStatements(PostgreSqlPrivileges.GetSqlName(_Item));
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed in one transaction; then the privileges are read again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		await ((CatalogBase) _Item.Catalog).ExecuteScriptAsync(statements, cancellationToken);
		await _Page.ReloadAsync(_Item.Catalog, PostgreSqlPrivileges.GetSqlName(_Item), cancellationToken);
	}


	/// <inheritdoc/>
	public void Applied()
	{
		_Page.Applied();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <inheritdoc/>
	/// <remarks>The explorer does not change.</remarks>
	public CatalogCommandResult GetResult()
	{
		return new(false);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the Changed event of the page.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Page_Changed(object? sender, EventArgs e)
	{
		InputChanged?.Invoke(this, EventArgs.Empty);
	}
}
