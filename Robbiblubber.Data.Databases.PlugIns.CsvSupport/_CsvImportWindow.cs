#if WINDOWS
namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport;

using System.ComponentModel;
using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window Data &gt; Import &gt; CSV...: it imports a CSV file into a table.</summary>
/// <remarks><para>The window shows the file (with "..." to choose it), the delimiter and the encoding (detected unless they are
///          chosen), if the first row has the column names and if numbers are read in the format of the current language, a
///          preview of the first rows and which column of the file is imported into which column of the table. The columns are
///          assigned by name if the file has column names, otherwise by position; columns of the table without a column of the
///          file get their default values.</para>
///          <para>"Import" inserts the rows with a connection of its own while the window shows the progress: in one transaction, or
///          committed every so many rows ("Commit Every"). Cancel stops the import and rolls back what has not been committed. If a
///          row fails, the error names the line.</para>
///          <para>"Assign Columns" assigns the columns of a file with column names by position instead of by name. With
///          "Explicit Commit", the transaction stays open after the last row: the window shows how many rows have been imported and
///          the user commits or rolls back; closing the window asks.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _CsvImportWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Delimiters in the order of the list, <c>\0</c> to detect it.</summary>
	private static readonly char[] _DELIMITERS = ['\0', ',', ';', '\t'];

	/// <summary>Encodings in the order of the list, NULL to detect it.</summary>
	private static readonly _CsvEncoding?[] _ENCODINGS = [null, _CsvEncoding.UTF8, _CsvEncoding.ANSI];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Settings.</summary>
	private readonly _CsvSettings _Settings;

	/// <summary>Table.</summary>
	private readonly ICatalogItem _Item;

	/// <summary>Columns of the table.</summary>
	private readonly IReadOnlyList<(string Name, Type Type)> _TableColumns;

	/// <summary>Context.</summary>
	private readonly IPlugInContext _Context;

	/// <summary>Preview of the file, NULL if it cannot be read.</summary>
	private _CsvPreview? _PreviewValue = null;

	/// <summary>File name of the preview.</summary>
	private string _PreviewFile = string.Empty;

	/// <summary>Cancellation of the running import, NULL if no import is running.</summary>
	private CancellationTokenSource? _Running = null;

	/// <summary>Determines if the window closes when the running import has stopped.</summary>
	private bool _CloseWhenDone = false;

	/// <summary>Bulk insert of an import with explicit commit whose transaction is open, NULL if there is none.</summary>
	private ISqlBulkInsert? _Pending = null;

	/// <summary>Number of rows of the pending import.</summary>
	private int _PendingCount = 0;

	/// <summary>Determines if the preview is being updated; changes of the inputs are ignored meanwhile.</summary>
	private bool _Updating = false;

	/// <summary>File label.</summary>
	private readonly Label _LabelFile = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 6) };

	/// <summary>File.</summary>
	private readonly TextBox _TextFile = new() { Width = 520, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 6, 6) };

	/// <summary>Browse button.</summary>
	private readonly Button _ButtonBrowse = new() { Text = "...", Size = new Size(32, 25), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Delimiter label.</summary>
	private readonly Label _LabelDelimiter = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 6) };

	/// <summary>Delimiter.</summary>
	private readonly ComboBox _ComboDelimiter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Encoding label.</summary>
	private readonly Label _LabelEncoding = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 6) };

	/// <summary>Encoding.</summary>
	private readonly ComboBox _ComboEncoding = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 8) };

	/// <summary>Column names.</summary>
	private readonly CheckBox _CheckColumnNames = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 4) };

	/// <summary>Regional number format.</summary>
	private readonly CheckBox _CheckRegional = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 4) };

	/// <summary>Commit interval on or off.</summary>
	private readonly CheckBox _CheckCommit = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 2, 6, 0) };

	/// <summary>Commit interval.</summary>
	private readonly NumericUpDown _NumericCommit = new() { Minimum = 1, Maximum = 100000000, Increment = 1000, Value = 10000, ThousandsSeparator = true,
															 Width = 100, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 6, 0) };

	/// <summary>Rows label of the commit interval.</summary>
	private readonly Label _LabelCommitRows = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 4, 0, 0) };

	/// <summary>Explicit commit.</summary>
	private readonly CheckBox _CheckExplicit = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 8) };

	/// <summary>Assignment label.</summary>
	private readonly Label _LabelAssign = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 6) };

	/// <summary>Assignment of the columns: by name or by position.</summary>
	private readonly ComboBox _ComboAssign = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Preview label.</summary>
	private readonly Label _LabelPreview = new() { AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Top, Margin = new Padding(0, 3, 8, 6) };

	/// <summary>Preview.</summary>
	private readonly DataGridView _GridPreview = new()
	{
		Size = new Size(560, 150), ReadOnly = true, AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false,
		RowHeadersVisible = false, SelectionMode = DataGridViewSelectionMode.CellSelect, Margin = new Padding(0, 0, 0, 6)
	};

	/// <summary>Mapping label.</summary>
	private readonly Label _LabelMapping = new() { AutoSize = true, Anchor = AnchorStyles.Left | AnchorStyles.Top, Margin = new Padding(0, 3, 8, 6) };

	/// <summary>Mapping of the columns.</summary>
	private readonly DataGridView _GridMapping = new()
	{
		Size = new Size(560, 150), AllowUserToAddRows = false, AllowUserToDeleteRows = false, AllowUserToResizeRows = false, RowHeadersVisible = false,
		EditMode = DataGridViewEditMode.EditOnEnter, Margin = new Padding(0, 0, 0, 6)
	};

	/// <summary>Column of the table in the mapping.</summary>
	private readonly DataGridViewTextBoxColumn _ColumnTable = new() { ReadOnly = true, AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill };

	/// <summary>Column of the file in the mapping.</summary>
	private readonly DataGridViewComboBoxColumn _ColumnFile = new() { AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill, FlatStyle = FlatStyle.Flat };

	/// <summary>Information and progress.</summary>
	private readonly Label _LabelInfo = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 12) };

	/// <summary>Import button.</summary>
	private readonly Button _ButtonImport = new() { Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 6, 0) };

	/// <summary>Commit button, shown while the rows of an import with explicit commit wait for the decision.</summary>
	private readonly Button _ButtonCommit = new() { Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 6, 0), Visible = false };

	/// <summary>Rollback button, shown while the rows of an import with explicit commit wait for the decision.</summary>
	private readonly Button _ButtonRollback = new() { Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 6, 0), Visible = false };

	/// <summary>Cancel button.</summary>
	private readonly Button _ButtonCancel = new() { DialogResult = DialogResult.Cancel, Size = new Size(100, 27), UseVisualStyleBackColor = true,
													Margin = new Padding(0) };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="item">Table.</param>
	/// <param name="columns">Columns of the table.</param>
	/// <param name="context">Context.</param>
	internal _CsvImportWindow(_CsvSettings settings, ICatalogItem item, IReadOnlyList<(string Name, Type Type)> columns, IPlugInContext context): base()
	{
		_Settings = settings;
		_Item = item;
		_TableColumns = columns;
		_Context = context;

		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		AutoSize = true;
		AutoSizeMode = AutoSizeMode.GrowAndShrink;
		FormBorderStyle = FormBorderStyle.FixedDialog;
		MaximizeBox = false;
		MinimizeBox = false;
		ShowIcon = false;
		ShowInTaskbar = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);

		Text = "dbcsv:import.title".LookUp("Import CSV into $NAME", ("NAME", item.Name));
		_LabelFile.Text = "dbcsv:window.file".LookUp("&File:");
		_LabelDelimiter.Text = "dbcsv:window.delimiter".LookUp("&Delimiter:");
		_ComboDelimiter.Items.AddRange([ "dbcsv:import.automatic".LookUp("Automatic"), "dbcsv:delimiter.comma".LookUp("Comma (,)"),
										 "dbcsv:delimiter.semicolon".LookUp("Semicolon (;)"), "dbcsv:delimiter.tab".LookUp("Tab") ]);
		_LabelEncoding.Text = "dbcsv:window.encoding".LookUp("E&ncoding:");
		_ComboEncoding.Items.AddRange([ "dbcsv:import.automatic".LookUp("Automatic"), "dbcsv:import.utf8".LookUp("UTF-8"),
										"dbcsv:encoding.ansi".LookUp("ANSI ($CODEPAGE)", ("CODEPAGE", "Windows-" + _CsvOptions._GetAnsiCodePage().ToString(CultureInfo.InvariantCulture))) ]);
		_CheckColumnNames.Text = "dbcsv:window.columnnames".LookUp("&Column Names in First Row");
		_CheckRegional.Text = "dbcsv:window.regional".LookUp("&Regional Number Format");
		_CheckCommit.Text = "dbcsv:import.commit".LookUp("C&ommit Every");
		_LabelCommitRows.Text = "dbcsv:import.commitrows".LookUp("Rows");
		_CheckExplicit.Text = "dbcsv:import.explicit".LookUp("E&xplicit Commit");
		_LabelAssign.Text = "dbcsv:import.assign".LookUp("&Assign Columns:");
		_ComboAssign.Items.AddRange([ "dbcsv:import.byname".LookUp("By Name"), "dbcsv:import.byposition".LookUp("By Position") ]);
		_ButtonCommit.Text = "dbcsv:import.docommit".LookUp("Comm&it");
		_ButtonRollback.Text = "dbcsv:import.dorollback".LookUp("Roll&back");
		_LabelPreview.Text = "dbcsv:import.preview".LookUp("&Preview:");
		_LabelMapping.Text = "dbcsv:import.mapping".LookUp("Colu&mns:");
		_ColumnTable.HeaderText = "dbcsv:import.tablecolumn".LookUp("Table Column");
		_ColumnFile.HeaderText = "dbcsv:import.filecolumn".LookUp("File Column");
		_ButtonImport.Text = "dbcsv:import.import".LookUp("&Import");
		_ButtonCancel.Text = "dbcsv:window.cancel".LookUp("Cancel");

		_GridMapping.Columns.AddRange([_ColumnTable, _ColumnFile]);
		foreach((string Name, Type Type) i in columns) { _GridMapping.Rows.Add(i.Name, _NoneText); }

		FlowLayoutPanel buttons = new() { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Anchor = AnchorStyles.Right,
										  Margin = new Padding(0) };
		buttons.Controls.AddRange([_ButtonImport, _ButtonCommit, _ButtonRollback, _ButtonCancel]);

		FlowLayoutPanel commit = new() { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Margin = new Padding(0, 0, 0, 4) };
		commit.Controls.AddRange([_CheckCommit, _NumericCommit, _LabelCommitRows]);

		TableLayoutPanel layout = new() { AutoSize = true, ColumnCount = 3, RowCount = 12, Dock = DockStyle.Fill, Margin = new Padding(0) };
		layout.Controls.Add(_LabelFile, 0, 0);
		layout.Controls.Add(_TextFile, 1, 0);
		layout.Controls.Add(_ButtonBrowse, 2, 0);
		layout.Controls.Add(_LabelDelimiter, 0, 1);
		layout.Controls.Add(_ComboDelimiter, 1, 1);
		layout.Controls.Add(_LabelEncoding, 0, 2);
		layout.Controls.Add(_ComboEncoding, 1, 2);
		layout.Controls.Add(_CheckColumnNames, 1, 3);
		layout.Controls.Add(_LabelAssign, 0, 4);
		layout.Controls.Add(_ComboAssign, 1, 4);
		layout.Controls.Add(_CheckRegional, 1, 5);
		layout.Controls.Add(commit, 1, 6);
		layout.SetColumnSpan(commit, 2);
		layout.Controls.Add(_CheckExplicit, 1, 7);
		layout.SetColumnSpan(_CheckExplicit, 2);
		layout.Controls.Add(_LabelPreview, 0, 8);
		layout.Controls.Add(_GridPreview, 1, 8);
		layout.SetColumnSpan(_GridPreview, 2);
		layout.Controls.Add(_LabelMapping, 0, 9);
		layout.Controls.Add(_GridMapping, 1, 9);
		layout.SetColumnSpan(_GridMapping, 2);
		layout.Controls.Add(_LabelInfo, 1, 10);
		layout.SetColumnSpan(_LabelInfo, 2);
		layout.Controls.Add(buttons, 0, 11);
		layout.SetColumnSpan(buttons, 3);
		Controls.Add(layout);

		AcceptButton = _ButtonImport;
		CancelButton = _ButtonCancel;

		_Updating = true;
		_ComboDelimiter.SelectedIndex = Math.Max(0, Array.IndexOf(_DELIMITERS, _Settings._Import._Delimiter));
		_ComboEncoding.SelectedIndex = Math.Max(0, Array.IndexOf(_ENCODINGS, (_Settings._Import._Encoding == _CsvEncoding.UTF8_BOM) ? _CsvEncoding.UTF8 : _Settings._Import._Encoding));
		_CheckColumnNames.Checked = _Settings._Import._ColumnNames;
		_CheckRegional.Checked = _Settings._Import._RegionalFormat;
		_CommitInterval = _Settings._Import._CommitInterval;
		_ComboAssign.SelectedIndex = (_Settings._Import._ByPosition ? 1 : 0);
		_CheckExplicit.Checked = _Settings._Import._ExplicitCommit;
		_UpdateEnabled();
		_Updating = false;
		_RefreshPreview();

		_ButtonBrowse.Click += _ButtonBrowse_Click;
		_ButtonImport.Click += _ButtonImport_Click;
		_TextFile.Leave += _Input_Changed;
		_ComboDelimiter.SelectedIndexChanged += _Input_Changed;
		_ComboEncoding.SelectedIndexChanged += _Input_Changed;
		_CheckColumnNames.CheckedChanged += _Input_Changed;
		_CheckColumnNames.CheckedChanged += _Option_Changed;
		_CheckCommit.CheckedChanged += _Option_Changed;
		_CheckExplicit.CheckedChanged += _Option_Changed;
		_ComboAssign.SelectedIndexChanged += _Input_Changed;
		_ButtonCommit.Click += _ButtonCommit_Click;
		_ButtonRollback.Click += _ButtonRollback_Click;
		_GridMapping.DataError += (s, e) => { e.ThrowException = false; };
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the file name; setting it updates the preview.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string _FileName
	{
		get { return _TextFile.Text.Trim(); }
		set
		{
			_TextFile.Text = value;
			_RefreshPreview();
		}
	}


	/// <summary>Gets or sets the delimiter, <c>\0</c> to detect it.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal char _Delimiter
	{
		get { return _DELIMITERS[Math.Max(0, _ComboDelimiter.SelectedIndex)]; }
		set { _ComboDelimiter.SelectedIndex = Math.Max(0, Array.IndexOf(_DELIMITERS, value)); }
	}


	/// <summary>Gets or sets the encoding, NULL to detect it.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal _CsvEncoding? _Encoding
	{
		get { return _ENCODINGS[Math.Max(0, _ComboEncoding.SelectedIndex)]; }
		set { _ComboEncoding.SelectedIndex = Math.Max(0, Array.IndexOf(_ENCODINGS, (value == _CsvEncoding.UTF8_BOM) ? _CsvEncoding.UTF8 : value)); }
	}


	/// <summary>Gets or sets if the first row has the column names.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _ColumnNames
	{
		get { return _CheckColumnNames.Checked; }
		set { _CheckColumnNames.Checked = value; }
	}


	/// <summary>Gets or sets if numbers are read in the format of the current language.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _RegionalFormat
	{
		get { return _CheckRegional.Checked; }
		set { _CheckRegional.Checked = value; }
	}


	/// <summary>Gets or sets the number of rows after which the import commits, 0 to import all rows in one transaction.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal int _CommitInterval
	{
		get { return (_CheckCommit.Checked ? (int) _NumericCommit.Value : 0); }
		set
		{
			_CheckCommit.Checked = (value > 0);
			if(value > 0) { _NumericCommit.Value = Math.Clamp(value, (int) _NumericCommit.Minimum, (int) _NumericCommit.Maximum); }
			_NumericCommit.Enabled = _CheckCommit.Checked;
		}
	}


	/// <summary>Gets or sets if the columns of a file with column names are assigned by position instead of by name.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _ByPosition
	{
		get { return (_ComboAssign.SelectedIndex == 1); }
		set { _ComboAssign.SelectedIndex = (value ? 1 : 0); }
	}


	/// <summary>Gets or sets if the import leaves its transaction open for the user to commit or roll back.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _ExplicitCommit
	{
		get { return _CheckExplicit.Checked; }
		set { _CheckExplicit.Checked = value; }
	}


	/// <summary>Gets if the rows of an import with explicit commit wait for commit or rollback; for tests.</summary>
	internal bool _IsPending
	{
		get { return (_Pending is not null); }
	}


	/// <summary>Gets the preview of the file, NULL if it cannot be read; for tests.</summary>
	internal _CsvPreview? _Preview
	{
		get { return _PreviewValue; }
	}


	/// <summary>Gets or sets the index of the column of the file for every column of the table, -1 for none.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal int[] _Mapping
	{
		get
		{
			int[] rval = new int[_GridMapping.Rows.Count];
			for(int i = 0; i < rval.Length; i++)
			{
				rval[i] = ((_GridMapping.Rows[i].Cells[1].Value is string name) ? _FileColumns.IndexOf(name) : -1);
			}
			return rval;
		}
		set
		{
			for(int i = 0; i < _GridMapping.Rows.Count; i++)
			{
				int n = (((value is not null) && (i < value.Length)) ? value[i] : -1);
				_GridMapping.Rows[i].Cells[1].Value = (((n >= 0) && (n < _FileColumns.Count)) ? _FileColumns[n] : _NoneText);
			}
		}
	}


	/// <summary>Gets the text of the information and progress; for tests.</summary>
	internal string _InfoText
	{
		get { return _LabelInfo.Text; }
	}


	/// <summary>Gets if an import is running; for tests.</summary>
	internal bool _IsRunning
	{
		get { return (_Running is not null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text for no column of the file.</summary>
	private static string _NoneText
	{
		get { return "dbcsv:import.none".LookUp("(None)"); }
	}


	/// <summary>Gets the names of the columns of the file as they are shown in the mapping.</summary>
	private List<string> _FileColumns
	{
		get { return (_PreviewValue?._Columns.Select((m, i) => (i + 1).ToString(CultureInfo.CurrentCulture) + ": " + m).ToList() ?? []); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the beginning of the file again and assigns the columns again.</summary>
	internal void _RefreshPreview()
	{
		if(_Updating) return;

		_PreviewValue = null;
		string file = _FileName;
		_PreviewFile = file;
		string info = string.Empty;
		if(file.Length > 0)
		{
			try
			{
				_PreviewValue = _CsvImporter._Preview(file, _GetOptions(), 10);
				string delimiter = _PreviewValue._Delimiter switch
				{
					';' => "dbcsv:delimiter.semicolon".LookUp("Semicolon (;)"),
					'\t' => "dbcsv:delimiter.tab".LookUp("Tab"),
					_ => "dbcsv:delimiter.comma".LookUp("Comma (,)")
				};
				string encoding = ((_PreviewValue._Encoding == _CsvEncoding.ANSI) ? "ANSI" : "UTF-8");
				info = "dbcsv:import.info".LookUp("$COLUMNS columns, delimiter $DELIMITER, encoding $ENCODING",
												   ("COLUMNS", _PreviewValue._Columns.Count.ToString(CultureInfo.CurrentCulture)), ("DELIMITER", delimiter), ("ENCODING", encoding));
			}
			catch(Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
			{
				info = "dbcsv:import.unreadable".LookUp("The file cannot be read: $MESSAGE", ("MESSAGE", ex.Message));
			}
		}
		_LabelInfo.Text = info;

		_GridPreview.Columns.Clear();
		_GridPreview.Rows.Clear();
		if(_PreviewValue is not null)
		{
			foreach(string i in _PreviewValue._Columns)
			{
				_GridPreview.Columns.Add(new DataGridViewTextBoxColumn() { HeaderText = i, SortMode = DataGridViewColumnSortMode.NotSortable, Width = 100 });
			}
			foreach(string?[] i in _PreviewValue._Rows)
			{
				object[] values = new object[_PreviewValue._Columns.Count];
				for(int j = 0; j < values.Length; j++) { values[j] = (((j < i.Length) ? i[j] : null) ?? string.Empty); }
				_GridPreview.Rows.Add(values);
			}
		}

		List<string> files = _FileColumns;
		_ColumnFile.Items.Clear();
		_ColumnFile.Items.Add(_NoneText);
		foreach(string i in files) { _ColumnFile.Items.Add(i); }
		_Mapping = ((_PreviewValue is null) ? [] : _CsvImporter._Map(_TableColumns.Select(m => m.Name).ToArray(), _PreviewValue, (_ColumnNames && (!_ByPosition))));
		_ButtonImport.Enabled = (_PreviewValue is not null);
	}


	/// <summary>Imports the file, saves the choices and closes the window.</summary>
	/// <returns>Returns TRUE if the file has been imported, FALSE if it cannot be read, no column is assigned, a row has failed or
	///          the import has been cancelled; errors have been shown.</returns>
	internal async Task<bool> _ImportAsync()
	{
		if(_Running is not null) { return false; }

		if(_FileName != _PreviewFile) { _RefreshPreview(); }
		if(_PreviewValue is null)
		{
			_Context.ShowError("dbcsv:import.nofile".LookUp("Please choose a CSV file that can be read."));
			return false;
		}

		int[] mapping = _Mapping;
		(string Column, int Index)[] map = _TableColumns.Select((m, i) => (m.Name, mapping[i])).Where(m => m.Item2 >= 0).ToArray();
		if(map.Length == 0)
		{
			_Context.ShowError("dbcsv:import.nocolumn".LookUp("Please assign a column of the file to at least one column of the table."));
			return false;
		}

		_CsvImportOptions options = _GetOptions();
		options._Delimiter = _PreviewValue._Delimiter;
		options._Encoding = _PreviewValue._Encoding;
		string file = Path.GetFullPath(_FileName);

		string info = _LabelInfo.Text;
		using CancellationTokenSource cts = new();
		_CsvProgress progress = new();
		_CsvImportResult result = new();
		using System.Windows.Forms.Timer timer = new() { Interval = 250 };
		timer.Tick += (s, e) =>
		{
			int rows = progress._Value;
			if((rows > 0) && (!IsDisposed)) { _LabelInfo.Text = "dbcsv:import.progress".LookUp("$ROWS rows imported…", ("ROWS", rows.ToString("N0", CultureInfo.CurrentCulture))); }
		};

		_Running = cts;
		_SetInputEnabled(false);
		_SetSizeFixed(true);
		_LabelInfo.Text = "dbcsv:import.importing".LookUp("Importing…");
		timer.Start();
		int count;
		try
		{
			ICatalogItem item = _Item;
			IPlugInContext context = _Context;
			count = await Task.Run(() => _CsvImporter._ImportAsync(file, context, item, options, map, progress, result, cts.Token), cts.Token);
			_Pending = result._Pending;
			_PendingCount = count;
		}
		catch(OperationCanceledException)
		{
			string committed = result._Committed.ToString("N0", CultureInfo.CurrentCulture);
			_Context.ShowMessage((result._Committed > 0) ? "dbcsv:import.cancelledcommitted".LookUp("The import has been cancelled; $ROWS rows had been committed before.", ("ROWS", committed))
														 : "dbcsv:import.cancelled".LookUp("The import has been cancelled; no rows have been imported."));
			return false;
		}
		catch(_CsvImportException ex)
		{
			string committed = result._Committed.ToString("N0", CultureInfo.CurrentCulture);
			_Context.ShowError(ex.Message + "\n\n" +
							   ((result._Committed > 0) ? "dbcsv:import.committed".LookUp("$ROWS rows had been committed before and stay imported.", ("ROWS", committed))
														: "dbcsv:import.rolledback".LookUp("No rows have been imported.")));
			return false;
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or
								  System.Data.Common.DbException or InvalidOperationException)
		{
			_Context.ShowError("dbcsv:import.error".LookUp("The file could not be imported: $MESSAGE", ("MESSAGE", ex.Message)));
			return false;
		}
		finally
		{
			timer.Stop();
			_Running = null;
			if(!IsDisposed)
			{
				_LabelInfo.Text = info;
				_SetSizeFixed(false);
				_SetInputEnabled(true);
				if(_CloseWhenDone) { Close(); }
			}
		}

		_GetOptions()._CopyTo(_Settings._Import);
		_Settings._Directory = Path.GetDirectoryName(file);
		_Settings._Save();

		if(_Pending is not null)
		{
			if(IsDisposed) { return true; }
			_SetInputEnabled(false);
			_SetPending(true);
			_LabelInfo.Text = "dbcsv:import.pending".LookUp("$ROWS rows have been imported but not committed yet.", ("ROWS", count.ToString("N0", CultureInfo.CurrentCulture)));
			_ButtonCommit.Focus();
			return true;
		}

		_Context.ShowMessage("dbcsv:import.done".LookUp("$ROWS rows have been imported into $NAME.", ("ROWS", count.ToString("N0", CultureInfo.CurrentCulture)), ("NAME", _Item.Name)));
		DialogResult = DialogResult.OK;
		Close();
		return true;
	}


	/// <summary>Commits the rows of an import with explicit commit and closes the window.</summary>
	/// <returns>Returns TRUE if the rows have been committed, FALSE if there are none waiting or the commit has failed; the error has
	///          been shown and the rows have been rolled back.</returns>
	/// <remarks>The window is closed in any case, also when the commit has failed for an unexpected reason.</remarks>
	internal async Task<bool> _CommitAsync()
	{
		ISqlBulkInsert? bulk = _Pending;
		if(bulk is null) { return false; }

		_Pending = null;
		_ButtonCommit.Enabled = _ButtonRollback.Enabled = _ButtonCancel.Enabled = false;
		bool rval = false;
		try
		{
			await Task.Run(() => bulk.CompleteAsync());
			rval = true;
		}
		catch(Exception ex)
		{
			if(ex is not (System.Data.Common.DbException or InvalidOperationException)) { ErrorLog.Write(ex, "CSV import: commit"); }
			_Context.ShowError("dbcsv:import.commitfailed".LookUp("The rows could not be committed: $MESSAGE", ("MESSAGE", ex.Message)));
		}
		finally { await _DisposeAsync(bulk); }

		if(rval)
		{
			_Context.ShowMessage("dbcsv:import.done".LookUp("$ROWS rows have been imported into $NAME.", ("ROWS", _PendingCount.ToString("N0", CultureInfo.CurrentCulture)), ("NAME", _Item.Name)));
			DialogResult = DialogResult.OK;
		}
		if(!IsDisposed) { Close(); }
		return rval;
	}


	/// <summary>Rolls back the rows of an import with explicit commit and closes the window.</summary>
	/// <returns>Returns a task that completes when the rows have been rolled back.</returns>
	/// <remarks>If the rollback fails, the error is shown and the window is closed as well.</remarks>
	internal async Task _RollbackAsync()
	{
		ISqlBulkInsert? bulk = _Pending;
		if(bulk is null) return;

		_Pending = null;
		_ButtonCommit.Enabled = _ButtonRollback.Enabled = _ButtonCancel.Enabled = false;
		if(await _DisposeAsync(bulk) is Exception error)
		{
			_Context.ShowError("dbcsv:import.rollbackfailed".LookUp("The import into $NAME could not be rolled back: $MESSAGE", ("NAME", _Item.Name), ("MESSAGE", error.Message)));
		}
		else { _Context.ShowMessage("dbcsv:import.rolledbackexplicit".LookUp("The import into $NAME has been rolled back.", ("NAME", _Item.Name))); }
		if(!IsDisposed) { Close(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the window for the table of a context.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="context">Context.</param>
	/// <returns>Returns a task that completes when the window has been closed.</returns>
	internal static async Task _ShowAsync(_CsvSettings settings, IPlugInContext context)
	{
		if(CsvSupportPlugIn._GetTable(context) is not ICatalogItem item) return;

		IReadOnlyList<(string Name, Type Type)> columns;
		try
		{
			columns = await _CsvImporter._GetColumnsAsync(context, item);
		}
		catch(Exception ex) when (ex is System.Data.Common.DbException or InvalidOperationException)
		{
			context.ShowError("dbcsv:import.error".LookUp("The file could not be imported: $MESSAGE", ("MESSAGE", ex.Message)));
			return;
		}

		using _CsvImportWindow window = new(settings, item, columns, context);
		window.ShowDialog(context.Owner as IWin32Window);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Disposes a bulk insert, which rolls back the rows that have not been committed.</summary>
	/// <param name="bulk">Bulk insert.</param>
	/// <returns>Returns NULL if it has been disposed, otherwise returns the error; the error has been written to the log.</returns>
	private static async Task<Exception?> _DisposeAsync(ISqlBulkInsert bulk)
	{
		try
		{
			await bulk.DisposeAsync();
			return null;
		}
		catch(Exception ex)
		{
			ErrorLog.Write(ex, "CSV import: rollback");
			return ex;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the options of the inputs.</summary>
	/// <returns>Returns the options.</returns>
	private _CsvImportOptions _GetOptions()
	{
		return new() { _Delimiter = _Delimiter, _Encoding = _Encoding, _ColumnNames = _ColumnNames, _RegionalFormat = _RegionalFormat,
					   _CommitInterval = _CommitInterval, _ByPosition = _ByPosition, _ExplicitCommit = _ExplicitCommit };
	}


	/// <summary>Enables or disables the inputs while an import is running; Cancel stays enabled.</summary>
	/// <param name="enabled">Determines if the inputs are enabled.</param>
	private void _SetInputEnabled(bool enabled)
	{
		foreach(Control i in new Control[] { _TextFile, _ButtonBrowse, _ComboDelimiter, _ComboEncoding, _CheckColumnNames, _CheckRegional, _CheckCommit,
											 _CheckExplicit, _GridMapping, _ButtonImport })
		{
			i.Enabled = enabled;
		}
		_UpdateEnabled();
	}


	/// <summary>Enables the inputs that depend on other inputs: the assignment on column names, the commit interval on its box
	///          and on explicit commit.</summary>
	private void _UpdateEnabled()
	{
		bool enabled = _CheckColumnNames.Enabled;
		_ComboAssign.Enabled = (enabled && _CheckColumnNames.Checked);
		_CheckCommit.Enabled = (enabled && (!_CheckExplicit.Checked));
		_NumericCommit.Enabled = (_CheckCommit.Enabled && _CheckCommit.Checked);
	}


	/// <summary>Shows the commit and rollback buttons instead of the import button, or hides them.</summary>
	/// <param name="pending">Determines if the rows wait for commit or rollback.</param>
	private void _SetPending(bool pending)
	{
		_ButtonImport.Visible = (!pending);
		_ButtonCommit.Visible = pending;
		_ButtonRollback.Visible = pending;
		AcceptButton = (pending ? _ButtonCommit : _ButtonImport);
	}


	/// <summary>Fixes the size of the info text, so that the window keeps its size, or lets it adapt to its text again.</summary>
	/// <param name="value">Determines if the size is fixed.</param>
	private void _SetSizeFixed(bool value)
	{
		Size size = (value ? _LabelInfo.Size : Size.Empty);
		_LabelInfo.MinimumSize = size;
		_LabelInfo.MaximumSize = size;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnHandleCreated(EventArgs e)
	{
		base.OnHandleCreated(e);
		ThemeManager.Apply(this);
	}


	/// <inheritdoc/>
	/// <remarks>While an import is running, closing the window cancels it; the window closes when it has stopped. While the rows
	///          of an import with explicit commit wait, the user is asked whether to commit them.</remarks>
	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		if(_Running is not null)
		{
			e.Cancel = true;
			_CloseWhenDone = true;
			_Running.Cancel();
			return;
		}
		if(_Pending is not null)
		{
			e.Cancel = true;
			DialogResult answer = ThemedMessageBox.Show(this, "dbcsv:import.askcommit".LookUp("The imported rows have not been committed yet. Do you want to commit them?"), Text,
														MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
			if(answer == DialogResult.Yes) { _CommitAsync().Forget("CSV import: commit"); }
			else if(answer == DialogResult.No) { _RollbackAsync().Forget("CSV import: rollback"); }
			return;
		}
		base.OnFormClosing(e);
	}


	/// <inheritdoc/>
	/// <remarks>Rows of an import with explicit commit that still wait are rolled back.</remarks>
	protected override void Dispose(bool disposing)
	{
		if(disposing)
		{
			ISqlBulkInsert? bulk = _Pending;
			_Pending = null;
			if(bulk is not null)
			{
				try
				{
					Task.Run(() => bulk.DisposeAsync().AsTask()).GetAwaiter().GetResult();
				}
				catch(Exception ex) { ErrorLog.Write(ex, "CSV import: rollback"); }
			}
		}
		base.Dispose(disposing);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>"..." clicked: chooses the file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		using OpenFileDialog dlg = new()
		{
			Filter = "dbcsv:window.filter".LookUp("CSV Files (*.csv)|*.csv|Text Files (*.txt)|*.txt|All Files (*.*)|*.*"),
			CheckFileExists = true
		};
		try
		{
			string? dir = ((_FileName.Length > 0) ? Path.GetDirectoryName(Path.GetFullPath(_FileName)) : _Settings._Directory);
			if(!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) { dlg.InitialDirectory = dir; }
		}
		catch(Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException) {}

		if(dlg.ShowDialog(this) == DialogResult.OK) { _FileName = dlg.FileName; }
	}


	/// <summary>File or options changed: updates the preview; leaving the file updates it only if the file has changed, so that
	///          the assigned columns are kept.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		if((sender == _TextFile) && (_FileName == _PreviewFile)) return;
		_RefreshPreview();
	}


	/// <summary>Commit interval or explicit commit switched on or off.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Option_Changed(object? sender, EventArgs e)
	{
		_UpdateEnabled();
	}


	/// <summary>Commit clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonCommit_Click(object? sender, EventArgs e)
	{
		await Task.Yield();
		if(!IsDisposed) { await _CommitAsync(); }
	}


	/// <summary>Rollback clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonRollback_Click(object? sender, EventArgs e)
	{
		await Task.Yield();
		if(!IsDisposed) { await _RollbackAsync(); }
	}


	/// <summary>Import clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The import starts after the pending messages, like the export.</remarks>
	private async void _ButtonImport_Click(object? sender, EventArgs e)
	{
		await Task.Yield();
		if(!IsDisposed) { await _ImportAsync(); }
	}
}
#endif
