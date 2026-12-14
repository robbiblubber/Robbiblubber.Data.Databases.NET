namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of PostgreSQL tablespaces (New › Tablespace… and Properties… of a tablespace in the
///          folder "Tablespaces").</summary>
/// <remarks><para>Pages: "General" with the name, the owner, the directory and the comment; "Options" with the page costs and the
///          I/O concurrency, which override the settings of the server for objects in the tablespace.</para>
///          <para>The directory must exist on the server; it cannot be changed later. <c>maintenance_io_concurrency</c> needs
///          PostgreSQL 13. <c>pg_default</c> and <c>pg_global</c> are shown read-only.</para>
///          <para><c>CREATE TABLESPACE</c> is executed on its own, outside of the transaction of the other statements.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TablespaceEditor: ICatalogObjectEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Folder that holds the tablespace, NULL if unknown.</summary>
	private readonly CatalogFolder? _Folder;

	/// <summary>Definition of the tablespace on the server, NULL for a new tablespace.</summary>
	private PostgreSqlTablespaceDefinition? _Original;

	/// <summary>Definition read again after the changes, NULL before.</summary>
	private PostgreSqlTablespaceDefinition? _Loaded = null;

	/// <summary>Version of the server.</summary>
	private readonly int _ServerVersion;

	/// <summary>"General" page.</summary>
	private readonly CatalogEditorPage _PageGeneral;

	/// <summary>"Options" page.</summary>
	private readonly CatalogEditorPage _PageOptions;

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Owner.</summary>
	private readonly ComboBox _ComboOwner = new() { DropDownStyle = ComboBoxStyle.DropDown };

	/// <summary>Directory.</summary>
	private readonly TextBox _TextLocation = new();

	/// <summary>Comment.</summary>
	private readonly TextBox _TextComment = new() { Multiline = true, ScrollBars = ScrollBars.Vertical, Height = 60, AcceptsReturn = true };

	/// <summary>seq_page_cost.</summary>
	private readonly TextBox _TextSeqCost = new();

	/// <summary>random_page_cost.</summary>
	private readonly TextBox _TextRandomCost = new();

	/// <summary>effective_io_concurrency.</summary>
	private readonly TextBox _TextEffective = new();

	/// <summary>maintenance_io_concurrency.</summary>
	private readonly TextBox _TextMaintenance = new();

	/// <summary>Determines if the controls are being filled, so changes are not reported.</summary>
	private bool _Filling = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the PostgreSQL connection.</param>
	/// <param name="folder">Folder that holds the tablespace, NULL if unknown.</param>
	/// <param name="roles">Names of the roles of the server.</param>
	/// <param name="tablespaces">Names of the tablespaces of the server.</param>
	/// <param name="serverVersion">Version of the server.</param>
	/// <param name="original">Definition of the existing tablespace, NULL for a new tablespace.</param>
	internal _TablespaceEditor(ICatalog catalog, CatalogFolder? folder, IReadOnlyList<string> roles, IReadOnlyList<string> tablespaces, int serverVersion,
							   PostgreSqlTablespaceDefinition? original)
	{
		_Catalog = catalog;
		_Folder = folder;
		_Original = original;
		_ServerVersion = serverVersion;

		Title = ((original is null) ? "postgresql:tablespace.title.new".LookUp("New Tablespace")
									: "postgresql:tablespace.title.properties".LookUp("Tablespace Properties: $name", ("name", original.Name)));

		_ComboOwner.Items.AddRange(roles.Where(m => !m.StartsWith("pg_", StringComparison.Ordinal)).ToArray<object>());

		_PageGeneral = new("postgresql:tablespace.page.general".LookUp("General"));
		_PageGeneral.AddField("postgresql:tablespace.name".LookUp("&Name:"), _TextName);
		_PageGeneral.AddField("postgresql:tablespace.owner".LookUp("&Owner:"), _ComboOwner);
		if(original is null) { _PageGeneral.AddField(string.Empty, new Label { AutoSize = true, Text = "postgresql:tablespace.ownerhint".LookUp("Leave it empty for the current user.") }); }
		_PageGeneral.AddField("postgresql:tablespace.location".LookUp("&Directory:"), _TextLocation);
		if(original is null)
		{
			_PageGeneral.AddField(string.Empty, new Label { AutoSize = true, MaximumSize = new Size(420, 0),
															Text = "postgresql:tablespace.locationhint".LookUp("An absolute path on the server, for example /var/lib/postgresql/tablespaces/data. " +
																												"The directory must exist, be empty and belong to the PostgreSQL user; it cannot be changed later.") });
		}
		_PageGeneral.AddField("postgresql:tablespace.comment".LookUp("C&omment:"), _TextComment);
		if(original?.ReadOnlyReason is string reason) { _PageGeneral.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4), Text = reason }); }

		_PageOptions = new("postgresql:tablespace.page.options".LookUp("Options"));
		_PageOptions.AddField("postgresql:tablespace.seqpagecost".LookUp("&Sequential page cost:"), _TextSeqCost);
		_PageOptions.AddField("postgresql:tablespace.randompagecost".LookUp("&Random page cost:"), _TextRandomCost);
		_PageOptions.AddField("postgresql:tablespace.effectiveio".LookUp("&Effective I/O concurrency:"), _TextEffective);
		_PageOptions.AddField("postgresql:tablespace.maintenanceio".LookUp("&Maintenance I/O concurrency:"), _TextMaintenance);
		_PageOptions.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 12, 0, 4), MaximumSize = new Size(420, 0),
										   Text = "postgresql:tablespace.optionshint".LookUp("Leave a field empty for the setting of the server (seq_page_cost, random_page_cost, " +
																							  "effective_io_concurrency, maintenance_io_concurrency).") });

		Pages = [_PageGeneral, _PageOptions];

		_Fill(original ?? new PostgreSqlTablespaceDefinition(_PostgreSqlEditors._GetNewName("new_tablespace", tablespaces)));
		_SetReadOnly();

		foreach(TextBox i in new[] { _TextName, _TextLocation, _TextComment, _TextSeqCost, _TextRandomCost, _TextEffective, _TextMaintenance }) { i.TextChanged += _Input_Changed; }
		_ComboOwner.TextChanged += _Input_Changed;
		_ComboOwner.SelectedIndexChanged += _Input_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the editor for a new tablespace.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	internal static async Task<CatalogCommandResult> _CreateAsync(ICatalog catalog, CatalogCommandContext context)
	{
		CatalogFolder? folder = _PostgreSqlEditors._GetServerFolder(catalog, PostgreSqlKinds.Tablespace);

		using _TablespaceEditor editor = await _CreateEditorAsync(catalog, folder, null, context.CancellationToken);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a tablespace.</summary>
	/// <param name="tablespace">Tablespace.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the tablespace no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(PostgreSqlTablespaceItem tablespace, CatalogCommandContext context)
	{
		PostgreSqlTablespaceDefinition original = (await tablespace.GetTablespaceDefinitionAsync(context.CancellationToken)
												   ?? throw new InvalidOperationException("postgresql:tablespace.missing".LookUp("The tablespace $name no longer exists.", ("name", tablespace.Name))));

		using _TablespaceEditor editor = await _CreateEditorAsync(tablespace.Catalog, (tablespace.Parent as CatalogFolder), original, context.CancellationToken);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Creates an editor with the roles and tablespaces of the server.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder that holds the tablespace, NULL if unknown.</param>
	/// <param name="original">Definition of the existing tablespace, NULL for a new tablespace.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the editor.</returns>
	internal static async Task<_TablespaceEditor> _CreateEditorAsync(ICatalog catalog, CatalogFolder? folder, PostgreSqlTablespaceDefinition? original, CancellationToken cancellationToken)
	{
		IReadOnlyList<string> roles = await PostgreSqlRoleDefinition.GetRoleNamesAsync(catalog, cancellationToken);
		IReadOnlyList<string> tablespaces = await PostgreSqlDatabaseDefinition.GetTablespaceNamesAsync(catalog, cancellationToken);
		int version = await PostgreSqlTablespaceDefinition.GetServerVersionAsync(catalog, cancellationToken);

		return new _TablespaceEditor(catalog, folder, roles, tablespaces, version, original);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a number as it is shown.</summary>
	/// <param name="value">Value, NULL for none.</param>
	/// <returns>Returns the text, empty for none.</returns>
	private static string _Text(double? value)
	{
		return (value?.ToString("R", CultureInfo.InvariantCulture) ?? string.Empty);
	}


	/// <summary>Reads a decimal number; a decimal comma is accepted as well.</summary>
	/// <param name="box">Field.</param>
	/// <param name="error">Error, set if the text is no number and no error has been set before.</param>
	/// <returns>Returns the number, NULL if the field is empty or holds no number.</returns>
	private static double? _ReadDouble(TextBox box, ref string? error)
	{
		string text = box.Text.Trim().Replace(',', '.');
		if(text.Length == 0) { return null; }
		if(double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double rval)) { return rval; }

		error ??= "postgresql:tablespace.error.number".LookUp("\"$text\" is no number.", ("text", box.Text.Trim()));
		return null;
	}


	/// <summary>Reads a whole number.</summary>
	/// <param name="box">Field.</param>
	/// <param name="error">Error, set if the text is no whole number and no error has been set before.</param>
	/// <returns>Returns the number, NULL if the field is empty or holds no whole number.</returns>
	private static int? _ReadInt(TextBox box, ref string? error)
	{
		string text = box.Text.Trim();
		if(text.Length == 0) { return null; }
		if(int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int rval)) { return rval; }

		error ??= "postgresql:tablespace.error.integer".LookUp("\"$text\" is no whole number.", ("text", text));
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a definition.</summary>
	/// <param name="definition">Definition.</param>
	private void _Fill(PostgreSqlTablespaceDefinition definition)
	{
		_Filling = true;
		try
		{
			_TextName.Text = definition.Name;
			_ComboOwner.Text = (definition.Owner ?? string.Empty);
			_TextLocation.Text = (definition.Location ?? string.Empty);
			_TextComment.Text = (definition.Comment?.ReplaceLineEndings(Environment.NewLine) ?? string.Empty);
			_TextSeqCost.Text = _Text(definition.SeqPageCost);
			_TextRandomCost.Text = _Text(definition.RandomPageCost);
			_TextEffective.Text = _Text(definition.EffectiveIoConcurrency);
			_TextMaintenance.Text = _Text(definition.MaintenanceIoConcurrency);
		}
		finally { _Filling = false; }
	}


	/// <summary>Makes the controls read-only that cannot be changed: the directory of existing tablespaces,
	///          <c>maintenance_io_concurrency</c> before PostgreSQL 13, and all for the tablespaces of the system.</summary>
	private void _SetReadOnly()
	{
		if(_ServerVersion < 130000) { _TextMaintenance.ReadOnly = true; }
		if(_Original is null) { return; }

		_TextLocation.ReadOnly = true;
		if(!IsReadOnly) { return; }

		foreach(TextBox i in new[] { _TextName, _TextComment, _TextSeqCost, _TextRandomCost, _TextEffective, _TextMaintenance }) { i.ReadOnly = true; }
		_PostgreSqlEditors._Lock(_ComboOwner, _Original.Owner);
	}


	/// <summary>Gets the definition of the input.</summary>
	/// <param name="error">Error of the input that the definition cannot hold, NULL if there is none.</param>
	/// <returns>Returns the definition.</returns>
	/// <remarks>The directory of an existing tablespace is taken from the original definition.</remarks>
	private PostgreSqlTablespaceDefinition _GetDefinition(out string? error)
	{
		error = null;
		PostgreSqlTablespaceDefinition rval = (_Original?.Clone() ?? new PostgreSqlTablespaceDefinition(string.Empty));
		rval.Name = _TextName.Text.Trim();
		rval.Owner = (_PostgreSqlEditors._NullIfEmpty(_ComboOwner.Text.Trim()) ?? _Original?.Owner);
		if(_Original is null) { rval.Location = _PostgreSqlEditors._NullIfEmpty(_TextLocation.Text.Trim()); }
		rval.Comment = _PostgreSqlEditors._NullIfEmpty(_TextComment.Text.ReplaceLineEndings("\n"));
		rval.SeqPageCost = _ReadDouble(_TextSeqCost, ref error);
		rval.RandomPageCost = _ReadDouble(_TextRandomCost, ref error);
		rval.EffectiveIoConcurrency = _ReadInt(_TextEffective, ref error);
		rval.MaintenanceIoConcurrency = _ReadInt(_TextMaintenance, ref error);
		return rval;
	}


	/// <summary>Raises the <see cref="InputChanged"/> event, unless the controls are being filled.</summary>
	private void _OnInputChanged()
	{
		if(!_Filling) { InputChanged?.Invoke(this, EventArgs.Empty); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the owner box, for tests.</summary>
	internal ComboBox _OwnerBox
	{
		get { return _ComboOwner; }
	}


	/// <summary>Gets the directory field, for tests.</summary>
	internal TextBox _LocationBox
	{
		get { return _TextLocation; }
	}


	/// <summary>Gets the comment field, for tests.</summary>
	internal TextBox _CommentBox
	{
		get { return _TextComment; }
	}


	/// <summary>Gets the field of the sequential page cost, for tests.</summary>
	internal TextBox _SeqCostBox
	{
		get { return _TextSeqCost; }
	}


	/// <summary>Gets the field of the random page cost, for tests.</summary>
	internal TextBox _RandomCostBox
	{
		get { return _TextRandomCost; }
	}


	/// <summary>Gets the field of the effective I/O concurrency, for tests.</summary>
	internal TextBox _EffectiveBox
	{
		get { return _TextEffective; }
	}


	/// <summary>Gets the field of the maintenance I/O concurrency, for tests.</summary>
	internal TextBox _MaintenanceBox
	{
		get { return _TextMaintenance; }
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
		get { return (_Original?.ReadOnlyReason is not null); }
	}


	/// <inheritdoc/>
	public string? Error
	{
		get
		{
			PostgreSqlTablespaceDefinition definition = _GetDefinition(out string? error);
			return (IsReadOnly ? null : (error ?? definition.GetError(_Original)));
		}
	}


	/// <inheritdoc/>
	public IReadOnlyList<string> GetStatements()
	{
		PostgreSqlTablespaceDefinition definition = _GetDefinition(out string? error);
		return ((IsReadOnly || (error is not null) || (definition.GetError(_Original) is not null)) ? [] : definition.GetStatements(_Original));
	}


	/// <inheritdoc/>
	/// <remarks>CREATE TABLESPACE is executed on its own, the other statements in one transaction; then the tablespace is read
	///          again.</remarks>
	public async Task ApplyAsync(IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		PostgreSqlTablespaceDefinition definition = _GetDefinition(out _);
		await ((CatalogBase) _Catalog).ExecuteScriptAsync(statements, cancellationToken);
		_Loaded = await PostgreSqlTablespaceDefinition.LoadAsync(_Catalog, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	/// <remarks>After a new tablespace has been created, the editor shows it like an existing tablespace.</remarks>
	public void Applied()
	{
		_Original = (_Loaded ?? _GetDefinition(out _));
		_Loaded = null;

		_Fill(_Original);
		_SetReadOnly();
		_OnInputChanged();
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return new(true, _Folder, PostgreSqlKinds.Tablespace, (_Original?.Name ?? _TextName.Text.Trim()));
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the changes of the input controls.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		_OnInputChanged();
	}
}
