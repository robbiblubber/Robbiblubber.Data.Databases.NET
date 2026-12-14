namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the window "Partition from Existing Table…": a table of the schema becomes a partition of a
///          partitioned table (<c>ALTER TABLE … ATTACH PARTITION</c>).</summary>
/// <remarks>The table needs the columns of the partitioned table, with the same types; PostgreSQL checks that its rows fit the
///          bound.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _AttachPartitionEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Qualified name of the partitioned table.</summary>
	private readonly string _Parent;

	/// <summary>Folder "Partitions" of the partitioned table, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _Page;

	/// <summary>Tables that can be attached.</summary>
	private readonly ComboBox _ComboTable = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Bound.</summary>
	private readonly TextBox _TextBound = new();

	/// <summary>Names of the tables, unquoted, in the order of the box.</summary>
	private readonly string[] _Names;

	/// <summary>Name of the table that has been attached, NULL before.</summary>
	private string? _Attached = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Qualified name of the partitioned table.</param>
	/// <param name="strategy">Partitioning strategy of the partitioned table.</param>
	/// <param name="folder">Folder "Partitions" of the partitioned table, NULL if unknown.</param>
	/// <param name="tables">Tables that can be attached: the qualified name and the name.</param>
	internal _AttachPartitionEditor(ICatalog catalog, string parent, string? strategy, CatalogFolder? folder, IReadOnlyList<(string QualifiedName, string Name)> tables)
	{
		_Catalog = catalog;
		_Parent = parent;
		_Folder = folder;
		Title = "postgresql:attachpartition.title".LookUp("Partition from Existing Table: $name", ("name", parent));

		_ComboTable.Items.AddRange(tables.Select(m => (object) m.QualifiedName).ToArray());
		_Names = tables.Select(m => m.Name).ToArray();
		if(_ComboTable.Items.Count > 0) { _ComboTable.SelectedIndex = 0; }
		_TextBound.Text = PostgreSqlTableDefinition.GetBoundTemplate(strategy);

		_Page = new("postgresql:attachpartition.page".LookUp("General"));
		_Page.AddField("postgresql:attachpartition.table".LookUp("&Table:"), _ComboTable);
		_Page.AddField("postgresql:table.bound".LookUp("Partition &bound:"), _TextBound);
		_Page.AddField(string.Empty, new Label { AutoSize = true, Text = "postgresql:table.boundhint".LookUp("RANGE: FROM (…) TO (…), LIST: IN (…), HASH: WITH (MODULUS …, REMAINDER …), or DEFAULT.") });
		_Page.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 0),
								 Text = "postgresql:attachpartition.hint".LookUp("The table needs the columns of the partitioned table with the same types. PostgreSQL checks that its rows fit the bound.") });
		Pages = [_Page];

		_ComboTable.SelectedIndexChanged += _Input_Changed;
		_TextBound.TextChanged += _Input_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the window for a partitioned table.</summary>
	/// <param name="table">Partitioned table.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the table no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(PostgreSqlTableItem table, CatalogCommandContext context)
	{
		PostgreSqlTableDefinition parent = (await table.GetTableDefinitionAsync(context.CancellationToken)
											?? throw new InvalidOperationException("postgresql:table.missing".LookUp("The table $name no longer exists.", ("name", table.QualifiedName))));

		using _AttachPartitionEditor editor = new(table.Catalog, table.QualifiedName, parent.PartitionStrategy, await _PostgreSqlEditors._GetFolderAsync(table, CatalogKind.Table, context.CancellationToken),
												  await table.GetAttachableTablesAsync(context.CancellationToken));
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the box of the tables, for tests.</summary>
	internal ComboBox _TableBox
	{
		get { return _ComboTable; }
	}


	/// <summary>Gets the field of the bound, for tests.</summary>
	internal TextBox _BoundBox
	{
		get { return _TextBound; }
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
		get { return (_Attached is not null); }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get
		{
			if(_Attached is not null) { return null; }
			if(_ComboTable.SelectedItem is null) { return "postgresql:attachpartition.error.table".LookUp("Select the table that becomes the partition."); }
			if(PostgreSqlTableDefinition.GetSqlBound(_TextBound.Text).Length == 0) { return "postgresql:table.error.bound".LookUp("The partition needs a bound: FOR VALUES … or DEFAULT."); }
			return null;
		}
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		if((Error is not null) || (_Attached is not null)) { return []; }
		return ["ALTER TABLE " + _Parent + " ATTACH PARTITION " + (string) _ComboTable.SelectedItem! + " " + PostgreSqlTableDefinition.GetSqlBound(_TextBound.Text)];
	}


	/// <inheritdoc/>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);
	}


	/// <inheritdoc/>
	/// <remarks>The table is a partition now; the window can only be closed.</remarks>
	public void Applied()
	{
		_Attached = _Names[_ComboTable.SelectedIndex];
		_ComboTable.Enabled = false;
		_TextBound.ReadOnly = true;
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new((_Attached is not null), _Folder, CatalogKind.Table, _Attached);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the changes of the fields.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		InputChanged?.Invoke(this, EventArgs.Empty);
	}
}
