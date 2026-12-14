namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of Oracle tablespaces (New › Tablespace… and Properties… of a tablespace).</summary>
/// <remarks><para>Pages: "General" with the name, the kind, the status and the logging; "Files" with the data or temporary files,
///          their sizes and their growth.</para>
///          <para>The kind and the file type (bigfile or smallfile) can only be chosen for a new tablespace. Files can be added,
///          resized and removed; existing files keep their names. <c>SYSTEM</c> and <c>SYSAUX</c> are shown read-only.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _TablespaceEditor: _DefinitionEditor<OracleTablespaceDefinition>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Contents in the order of the combo box.</summary>
	private static readonly string[] _Contents = [OracleTablespaceDefinition.PERMANENT, OracleTablespaceDefinition.TEMPORARY, OracleTablespaceDefinition.UNDO];

	/// <summary>States in the order of the combo box.</summary>
	private static readonly string[] _States = [OracleTablespaceDefinition.ONLINE, OracleTablespaceDefinition.OFFLINE, OracleTablespaceDefinition.READ_ONLY];

	/// <summary>File types in the order of the combo box: database default, bigfile, smallfile.</summary>
	private static readonly bool?[] _FileTypes = [null, true, false];

	/// <summary>Column of the file name.</summary>
	private const int _COL_FILE = 0;

	/// <summary>Column of the size.</summary>
	private const int _COL_SIZE = 1;

	/// <summary>Column of the automatic growth.</summary>
	private const int _COL_AUTOEXTEND = 2;

	/// <summary>Column of the growth step.</summary>
	private const int _COL_NEXT = 3;

	/// <summary>Column of the largest size.</summary>
	private const int _COL_MAX = 4;

	/// <summary>Size of a new file.</summary>
	private const long _NEW_SIZE = (100L * 1024L * 1024L);

	/// <summary>Growth step of a new file.</summary>
	private const long _NEW_NEXT = (10L * 1024L * 1024L);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name.</summary>
	private readonly TextBox _TextName = new();

	/// <summary>Contents.</summary>
	private readonly ComboBox _ComboContents = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>File type.</summary>
	private readonly ComboBox _ComboFileType = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>Status.</summary>
	private readonly ComboBox _ComboStatus = new() { DropDownStyle = ComboBoxStyle.DropDownList };

	/// <summary>"Logging" check box.</summary>
	private readonly CheckBox _CheckLogging = new() { AutoSize = true };

	/// <summary>Block size.</summary>
	private readonly TextBox _TextBlockSize = new() { ReadOnly = true };

	/// <summary>Grid of the files.</summary>
	private readonly DataGridView _GridFiles = _OracleEditors._CreateGrid();

	/// <summary>"Add" button of the files.</summary>
	private readonly Button _ButtonAdd = _OracleEditors._CreateButton("oracle:tablespace.file.add".LookUp("&Add"));

	/// <summary>"Remove" button of the files.</summary>
	private readonly Button _ButtonRemove = _OracleEditors._CreateButton("oracle:tablespace.file.remove".LookUp("&Remove"));

	/// <summary>Definition of a new tablespace, with the directory of the files.</summary>
	private readonly OracleTablespaceDefinition _Template;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="folder">Folder "Tablespaces", NULL if unknown.</param>
	/// <param name="template">Definition of a new tablespace (<see cref="OracleTablespaceDefinition.CreateAsync"/>), NULL for an
	///                        existing tablespace.</param>
	/// <param name="original">Definition of the existing tablespace, NULL for a new tablespace.</param>
	internal _TablespaceEditor(ICatalog catalog, CatalogFolder? folder, OracleTablespaceDefinition? template, OracleTablespaceDefinition? original):
							   base(catalog, folder, OracleKinds.Tablespace, original)
	{
		Title = ((original is null) ? "oracle:tablespace.title.new".LookUp("New Tablespace") :
									  "oracle:tablespace.title.properties".LookUp("Tablespace Properties: $name", ("name", original.Name)));

		_ComboContents.Items.AddRange(["oracle:tablespace.contents.permanent".LookUp("Permanent"), "oracle:tablespace.contents.temporary".LookUp("Temporary"),
									   "oracle:tablespace.contents.undo".LookUp("Undo")]);
		_ComboFileType.Items.AddRange(["oracle:tablespace.filetype.default".LookUp("Default of the database"), "oracle:tablespace.filetype.bigfile".LookUp("Bigfile (one large file)"),
									   "oracle:tablespace.filetype.smallfile".LookUp("Smallfile (up to 1022 files)")]);
		_ComboStatus.Items.AddRange(["oracle:tablespace.status.online".LookUp("Online"), "oracle:tablespace.status.offline".LookUp("Offline"),
									 "oracle:tablespace.status.readonly".LookUp("Read-only")]);

		CatalogEditorPage general = new("oracle:editor.page.general".LookUp("General"));
		general.AddField("oracle:editor.name".LookUp("&Name:"), _TextName);
		general.AddField("oracle:tablespace.contents".LookUp("&Contents:"), _ComboContents);
		general.AddField("oracle:tablespace.filetype".LookUp("&File type:"), _ComboFileType);
		general.AddField("oracle:tablespace.status".LookUp("&Status:"), _ComboStatus);
		_CheckLogging.Text = "oracle:tablespace.logging".LookUp("&Logging: changes are written to the redo log");
		general.AddField(string.Empty, _CheckLogging);
		if(original is not null) { general.AddField("oracle:tablespace.blocksize".LookUp("Block size:"), _TextBlockSize); }
		_OracleEditors._AddHint(general, "oracle:tablespace.hint".LookUp("The contents and the file type cannot be changed later. Only permanent tablespaces can be offline or read-only."));
		_OracleEditors._AddFooter(general, original?.ReadOnlyReason);

		_GridFiles.Columns.Add(_OracleEditors._TextColumn("oracle:tablespace.file.name".LookUp("File"), 46F));
		_GridFiles.Columns.Add(_OracleEditors._TextColumn("oracle:tablespace.file.size".LookUp("Size"), 13F));
		_GridFiles.Columns.Add(_OracleEditors._CheckColumn("oracle:tablespace.file.autoextend".LookUp("Grows"), 11F));
		_GridFiles.Columns.Add(_OracleEditors._TextColumn("oracle:tablespace.file.next".LookUp("Step"), 13F));
		_GridFiles.Columns.Add(_OracleEditors._TextColumn("oracle:tablespace.file.max".LookUp("Largest Size"), 17F));
		CatalogEditorPage files = new("oracle:tablespace.page.files".LookUp("Files"));
		files.AddFill(_OracleEditors._CreateGridPanel(_GridFiles, _ButtonAdd, _ButtonRemove));
		_OracleEditors._AddHint(files, "oracle:tablespace.filehint".LookUp("Sizes such as 100M or 2G; the largest size can be UNLIMITED. Files are named on the server; an empty name lets Oracle name it if DB_CREATE_FILE_DEST is set. Removing a file deletes it."));

		Pages = [general, files];

		_Template = (template ?? new OracleTablespaceDefinition(string.Empty));
		_Show(original ?? _Template);
		if(IsReadOnly)
		{
			_TextName.ReadOnly = true;
			_ComboContents.Enabled = _ComboFileType.Enabled = _ComboStatus.Enabled = _CheckLogging.Enabled = false;
			_GridFiles.ReadOnly = true;
			_ButtonAdd.Enabled = _ButtonRemove.Enabled = false;
		}

		_Watch(_TextName, _ComboContents, _ComboFileType, _ComboStatus, _CheckLogging);
		_OracleEditors._WatchGrid(_GridFiles, _OnInputChanged);
		_ButtonAdd.Click += _ButtonAdd_Click;
		_ButtonRemove.Click += (s, e) => { if(_GridFiles.SelectedRows.Count > 0) { _GridFiles.Rows.Remove(_GridFiles.SelectedRows[0]); } };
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
		CatalogFolder? folder = _SecurityLists._GetFolder(catalog, context.Item, OracleKinds.Tablespace);
		string name = _OracleEditors._GetNewName("NEW_TABLESPACE", await _OracleEditors._GetNamesAsync(folder, context.CancellationToken));
		OracleTablespaceDefinition template = await OracleTablespaceDefinition.CreateAsync(catalog, name, OracleTablespaceDefinition.PERMANENT, context.CancellationToken);

		using _TablespaceEditor editor = new(catalog, folder, template, null);
		return CatalogObjectDialog.Show(editor, context);
	}


	/// <summary>Shows the editor for a tablespace.</summary>
	/// <param name="tablespace">Tablespace.</param>
	/// <param name="context">Context of the command.</param>
	/// <returns>Returns the result of the dialog.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the tablespace no longer exists.</exception>
	internal static async Task<CatalogCommandResult> _EditAsync(ICatalogItem tablespace, CatalogCommandContext context)
	{
		OracleTablespaceDefinition original = (await OracleTablespaceDefinition.LoadAsync(tablespace.Catalog, tablespace.Name, context.CancellationToken) ??
											   throw new InvalidOperationException("oracle:editor.missing".LookUp("The object $name no longer exists.", ("name", tablespace.Name))));

		using _TablespaceEditor editor = new(tablespace.Catalog, (tablespace.Parent as CatalogFolder), null, original);
		return CatalogObjectDialog.Show(editor, context);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name field, for tests.</summary>
	internal TextBox _NameBox
	{
		get { return _TextName; }
	}


	/// <summary>Gets the box of the contents, for tests.</summary>
	internal ComboBox _ContentsBox
	{
		get { return _ComboContents; }
	}


	/// <summary>Gets the box of the status, for tests.</summary>
	internal ComboBox _StatusBox
	{
		get { return _ComboStatus; }
	}


	/// <summary>Gets the grid of the files, for tests.</summary>
	internal DataGridView _FilesGrid
	{
		get { return _GridFiles; }
	}


	/// <summary>Gets the "Add" button of the files, for tests.</summary>
	internal Button _AddButton
	{
		get { return _ButtonAdd; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a row for a file.</summary>
	/// <param name="grid">Grid.</param>
	/// <param name="file">File.</param>
	/// <returns>Returns the row.</returns>
	private static DataGridViewRow _AddRow(DataGridView grid, OracleDataFile file)
	{
		DataGridViewRow rval = grid.Rows[grid.Rows.Add(file.FileName ?? string.Empty, ((file.Size is long size) ? OracleSecurity.FormatSize(size) : string.Empty), file.AutoExtend,
													   ((file.Next is long next) ? OracleSecurity.FormatSize(next) : string.Empty),
													   ((file.MaxSize is long max) ? OracleSecurity.FormatSize(max) : OracleProfileLimit.UNLIMITED))];
		if(file.Exists)
		{
			rval.Tag = file;
			rval.Cells[_COL_FILE].ReadOnly = true;
		}
		return rval;
	}


	/// <summary>Reads a size from a cell.</summary>
	/// <param name="row">Row.</param>
	/// <param name="column">Column.</param>
	/// <param name="unlimited">Determines if <c>UNLIMITED</c> is allowed.</param>
	/// <param name="error">Error, set if the cell holds no size and no error has been found before.</param>
	/// <returns>Returns the size in bytes, NULL if the cell is empty or unlimited.</returns>
	private static long? _ReadSize(DataGridViewRow row, int column, bool unlimited, ref string? error)
	{
		string text = _OracleEditors._GetText(row, column);
		if((text.Length == 0) || (unlimited && text.Equals(OracleProfileLimit.UNLIMITED, StringComparison.OrdinalIgnoreCase))) { return null; }

		long? rval = OracleSecurity.ParseSize(text);
		if(rval is null) { error ??= "oracle:tablespace.error.sizetext".LookUp("$text is no size such as 100M or 2G.", ("text", text)); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _DefinitionEditor                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void _Fill(OracleTablespaceDefinition definition)
	{
		_TextName.Text = _OracleEditors._GetTypedName(definition.Name);
		_ComboContents.SelectedIndex = Math.Max(Array.IndexOf(_Contents, definition.Contents), 0);
		_ComboFileType.SelectedIndex = Math.Max(Array.IndexOf(_FileTypes, definition.Bigfile), 0);
		_ComboStatus.SelectedIndex = Math.Max(Array.IndexOf(_States, definition.Status), 0);
		_CheckLogging.Checked = definition.Logging;
		_TextBlockSize.Text = ((definition.BlockSize is long size) ? OracleSecurity.FormatSize(size) : string.Empty);

		_GridFiles.Rows.Clear();
		foreach(OracleDataFile i in definition.Files) { _AddRow(_GridFiles, i); }

		// an object that has just been created is locked like an existing one
		if(_Original is not null) { _ComboContents.Enabled = _ComboFileType.Enabled = false; }
	}


	/// <inheritdoc/>
	protected override OracleTablespaceDefinition _GetDefinition(out string? error)
	{
		error = null;
		OracleTablespaceDefinition rval = (_Original ?? _Template).Clone();
		rval.Name = _OracleEditors._GetStoredName(_TextName.Text);
		rval.Contents = _Contents[Math.Max(_ComboContents.SelectedIndex, 0)];
		rval.Bigfile = _FileTypes[Math.Max(_ComboFileType.SelectedIndex, 0)];
		rval.Status = _States[Math.Max(_ComboStatus.SelectedIndex, 0)];
		rval.Logging = _CheckLogging.Checked;

		rval.Files.Clear();
		foreach(DataGridViewRow i in _GridFiles.Rows)
		{
			OracleDataFile file = ((i.Tag as OracleDataFile)?.Clone() ?? new OracleDataFile(_OracleEditors._NullIfEmpty(_OracleEditors._GetText(i, _COL_FILE)), null));
			file.Size = _ReadSize(i, _COL_SIZE, false, ref error);
			file.AutoExtend = ((i.Cells[_COL_AUTOEXTEND].Value as bool?) ?? false);
			file.Next = _ReadSize(i, _COL_NEXT, false, ref error);
			file.MaxSize = _ReadSize(i, _COL_MAX, true, ref error);
			rval.Files.Add(file);
		}
		return rval;
	}


	/// <inheritdoc/>
	protected override string? _GetError(OracleTablespaceDefinition definition)
	{
		return definition.GetError(_Original);
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<string> _GetStatements(OracleTablespaceDefinition definition)
	{
		return definition.GetStatements(_Original);
	}


	/// <inheritdoc/>
	protected override Task<OracleTablespaceDefinition?> _LoadAsync(OracleTablespaceDefinition definition, CancellationToken cancellationToken)
	{
		return OracleTablespaceDefinition.LoadAsync(_Catalog, definition.Name, cancellationToken);
	}


	/// <inheritdoc/>
	protected override string _GetName(OracleTablespaceDefinition definition)
	{
		return definition.Name;
	}


	/// <inheritdoc/>
	protected override string? _GetReadOnlyReason(OracleTablespaceDefinition definition)
	{
		return definition.ReadOnlyReason;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a new file of 100M that grows by 10M without limit.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonAdd_Click(object? sender, EventArgs e)
	{
		OracleTablespaceDefinition definition = _GetDefinition(out _);
		if((definition.Bigfile == true) && (definition.Files.Count > 0)) { return; }

		DataGridViewRow row = _AddRow(_GridFiles, new OracleDataFile(definition.GetNewFileName(), _NEW_SIZE) { AutoExtend = true, Next = _NEW_NEXT });
		_OracleEditors._Edit(_GridFiles, row, _COL_FILE);
	}
}
