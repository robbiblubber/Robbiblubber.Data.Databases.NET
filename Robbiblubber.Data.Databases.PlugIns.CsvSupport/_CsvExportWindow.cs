#if WINDOWS
namespace Robbiblubber.Data.Databases.PlugIns.CsvSupport;

using System.ComponentModel;
using System.Globalization;
using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook.Controls;
using Robbiblubber.Spellbook.Controls.Themes;



/// <summary>This class implements the window Data &gt; Export &gt; CSV...: it exports a result table or all rows of a table or view
///          to a CSV file.</summary>
/// <remarks><para>The window shows the file (with "..." to choose it), the delimiter, which values are quoted, the encoding, if the
///          first row has the column names and if numbers are formatted for the current language, and the size of the table; if the table has more rows than have been
///          read, only the rows read are exported. "Export" writes the file (an existing file is replaced after asking), saves
///          the choices, shows a message in the status bar and closes the window; errors are shown and the window stays open.</para>
///          <para>A table or view of the explorer is read with a connection of its own while the window shows the progress;
///          Cancel stops the export and deletes the incomplete file.</para>
///          <para>The title names what is exported. The file name is proposed from the directory of the last export and the name
///          of the table.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _CsvExportWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Delimiters in the order of the list.</summary>
	private static readonly char[] _DELIMITERS = [',', ';', '\t'];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Settings.</summary>
	private readonly _CsvSettings _Settings;

	/// <summary>Result table, NULL if a catalog item is exported.</summary>
	private readonly SqlTable? _Table;

	/// <summary>Table or view, NULL if a result table is exported.</summary>
	private readonly ICatalogItem? _Item;

	/// <summary>Cancellation of the running export, NULL if no export is running.</summary>
	private CancellationTokenSource? _Running = null;

	/// <summary>Determines if the window closes when the running export has stopped.</summary>
	private bool _CloseWhenDone = false;

	/// <summary>Context.</summary>
	private readonly IPlugInContext _Context;

	/// <summary>File label.</summary>
	private readonly Label _LabelFile = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 6) };

	/// <summary>File.</summary>
	private readonly TextBox _TextFile = new() { Width = 420, Anchor = AnchorStyles.Left | AnchorStyles.Right, Margin = new Padding(0, 0, 6, 6) };

	/// <summary>Browse button.</summary>
	private readonly Button _ButtonBrowse = new() { Text = "...", Size = new Size(32, 25), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Delimiter label.</summary>
	private readonly Label _LabelDelimiter = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 6) };

	/// <summary>Delimiter.</summary>
	private readonly ComboBox _ComboDelimiter = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Quoting label.</summary>
	private readonly Label _LabelQuoting = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 6) };

	/// <summary>Quoting.</summary>
	private readonly ComboBox _ComboQuoting = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Encoding label.</summary>
	private readonly Label _LabelEncoding = new() { AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 6) };

	/// <summary>Encoding.</summary>
	private readonly ComboBox _ComboEncoding = new() { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160, Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 0, 8) };

	/// <summary>Column names.</summary>
	private readonly CheckBox _CheckColumnNames = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 4) };

	/// <summary>Regional number format.</summary>
	private readonly CheckBox _CheckRegional = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 8) };

	/// <summary>Size of the table.</summary>
	private readonly Label _LabelInfo = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 12) };

	/// <summary>Export button.</summary>
	private readonly Button _ButtonExport = new() { Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 6, 0) };

	/// <summary>Cancel button.</summary>
	private readonly Button _ButtonCancel = new() { DialogResult = DialogResult.Cancel, Size = new Size(100, 27), UseVisualStyleBackColor = true,
													Margin = new Padding(0) };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class for a result table.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="table">Table.</param>
	/// <param name="context">Context.</param>
	internal _CsvExportWindow(_CsvSettings settings, SqlTable table, IPlugInContext context): this(settings, table, null, context)
	{}


	/// <summary>Creates a new instance of this class for a table or view of the explorer.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="item">Table or view.</param>
	/// <param name="context">Context.</param>
	internal _CsvExportWindow(_CsvSettings settings, ICatalogItem item, IPlugInContext context): this(settings, null, item, context)
	{}


	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="table">Result table, NULL for a catalog item.</param>
	/// <param name="item">Table or view, NULL for a result table.</param>
	/// <param name="context">Context.</param>
	private _CsvExportWindow(_CsvSettings settings, SqlTable? table, ICatalogItem? item, IPlugInContext context): base()
	{
		_Settings = settings;
		_Table = table;
		_Item = item;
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

		Text = ((item is null) ? "dbcsv:window.title".LookUp("Export Result to CSV")
							   : "dbcsv:window.titleitem".LookUp("Export $NAME to CSV", ("NAME", item.Name)));
		_LabelFile.Text = "dbcsv:window.file".LookUp("&File:");
		_LabelDelimiter.Text = "dbcsv:window.delimiter".LookUp("&Delimiter:");
		_ComboDelimiter.Items.AddRange([ "dbcsv:delimiter.comma".LookUp("Comma (,)"), "dbcsv:delimiter.semicolon".LookUp("Semicolon (;)"),
										 "dbcsv:delimiter.tab".LookUp("Tab") ]);
		_LabelQuoting.Text = "dbcsv:window.quoting".LookUp("&Quotes:");
		_ComboQuoting.Items.AddRange([ "dbcsv:quoting.asneeded".LookUp("As Needed"), "dbcsv:quoting.texts".LookUp("All Texts"),
									   "dbcsv:quoting.all".LookUp("All Values") ]);
		_LabelEncoding.Text = "dbcsv:window.encoding".LookUp("E&ncoding:");
		_ComboEncoding.Items.AddRange([ "dbcsv:encoding.utf8bom".LookUp("UTF-8 with BOM"), "dbcsv:encoding.utf8".LookUp("UTF-8 without BOM"),
										"dbcsv:encoding.ansi".LookUp("ANSI ($CODEPAGE)", ("CODEPAGE", "Windows-" + _CsvOptions._GetAnsiCodePage().ToString(CultureInfo.InvariantCulture))) ]);
		_CheckColumnNames.Text = "dbcsv:window.columnnames".LookUp("&Column Names in First Row");
		_CheckRegional.Text = "dbcsv:window.regional".LookUp("&Regional Number Format");
		_ButtonExport.Text = "dbcsv:window.export".LookUp("&Export");
		_ButtonCancel.Text = "dbcsv:window.cancel".LookUp("Cancel");

		if(table is not null)
		{
			string info = "dbcsv:window.info".LookUp("$ROWS rows, $COLUMNS columns", ("ROWS", table.Rows.Count.ToString("N0", CultureInfo.CurrentCulture)),
													 ("COLUMNS", table.Columns.Count.ToString(CultureInfo.CurrentCulture)));
			if(table.HasMoreRows) { info += "\n" + "dbcsv:window.morerows".LookUp("The query has more rows; only the rows that have been read are exported."); }
			_LabelInfo.Text = info;
		}
		else { _LabelInfo.Text = "dbcsv:window.infoall".LookUp("All rows of $NAME are read from the database.", ("NAME", item?.Name ?? string.Empty)); }

		FlowLayoutPanel buttons = new() { AutoSize = true, FlowDirection = FlowDirection.LeftToRight, WrapContents = false, Anchor = AnchorStyles.Right,
										  Margin = new Padding(0) };
		buttons.Controls.AddRange([_ButtonExport, _ButtonCancel]);

		TableLayoutPanel layout = new() { AutoSize = true, ColumnCount = 3, RowCount = 8, Dock = DockStyle.Fill, Margin = new Padding(0) };
		layout.Controls.Add(_LabelFile, 0, 0);
		layout.Controls.Add(_TextFile, 1, 0);
		layout.Controls.Add(_ButtonBrowse, 2, 0);
		layout.Controls.Add(_LabelDelimiter, 0, 1);
		layout.Controls.Add(_ComboDelimiter, 1, 1);
		layout.Controls.Add(_LabelQuoting, 0, 2);
		layout.Controls.Add(_ComboQuoting, 1, 2);
		layout.Controls.Add(_LabelEncoding, 0, 3);
		layout.Controls.Add(_ComboEncoding, 1, 3);
		layout.Controls.Add(_CheckColumnNames, 1, 4);
		layout.Controls.Add(_CheckRegional, 1, 5);
		layout.Controls.Add(_LabelInfo, 1, 6);
		layout.SetColumnSpan(_LabelInfo, 2);
		layout.Controls.Add(buttons, 0, 7);
		layout.SetColumnSpan(buttons, 3);
		Controls.Add(layout);

		AcceptButton = _ButtonExport;
		CancelButton = _ButtonCancel;

		_TextFile.Text = _ProposeFileName();
		_ComboDelimiter.SelectedIndex = Math.Max(0, Array.IndexOf(_DELIMITERS, _Settings._Delimiter));
		_ComboQuoting.SelectedIndex = (int) _Settings._Quoting;
		_ComboEncoding.SelectedIndex = (int) _Settings._Encoding;
		_CheckColumnNames.Checked = _Settings._ColumnNames;
		_CheckRegional.Checked = _Settings._RegionalFormat;

		_ButtonBrowse.Click += _ButtonBrowse_Click;
		_ButtonExport.Click += _ButtonExport_Click;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the file name.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal string _FileName
	{
		get { return _TextFile.Text.Trim(); }
		set { _TextFile.Text = value; }
	}


	/// <summary>Gets or sets the delimiter.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal char _Delimiter
	{
		get { return _DELIMITERS[Math.Max(0, _ComboDelimiter.SelectedIndex)]; }
		set { _ComboDelimiter.SelectedIndex = Math.Max(0, Array.IndexOf(_DELIMITERS, value)); }
	}


	/// <summary>Gets or sets which values are quoted.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal _CsvQuoting _Quoting
	{
		get { return (_CsvQuoting) Math.Max(0, _ComboQuoting.SelectedIndex); }
		set { _ComboQuoting.SelectedIndex = (int) value; }
	}


	/// <summary>Gets or sets the encoding.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal _CsvEncoding _Encoding
	{
		get { return (_CsvEncoding) Math.Max(0, _ComboEncoding.SelectedIndex); }
		set { _ComboEncoding.SelectedIndex = (int) value; }
	}


	/// <summary>Gets or sets if the first row has the column names.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _ColumnNames
	{
		get { return _CheckColumnNames.Checked; }
		set { _CheckColumnNames.Checked = value; }
	}


	/// <summary>Gets or sets if numbers are formatted for the current language.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal bool _RegionalFormat
	{
		get { return _CheckRegional.Checked; }
		set { _CheckRegional.Checked = value; }
	}


	/// <summary>Gets or sets a function that answers the question if an existing file is replaced, NULL to ask the user; for
	///          tests.</summary>
	[Browsable(false), DesignerSerializationVisibility(DesignerSerializationVisibility.Hidden)]
	internal Func<string, bool>? _ReplaceForTest
	{
		get; set;
	}


	/// <summary>Gets the text with the size of the table; for tests.</summary>
	internal string _InfoText
	{
		get { return _LabelInfo.Text; }
	}


	/// <summary>Gets if an export is running; for tests.</summary>
	internal bool _IsRunning
	{
		get { return (_Running is not null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Exports the table, saves the choices and closes the window.</summary>
	/// <returns>Returns TRUE if the table has been exported, FALSE if there is no file name, the user does not want to replace an
	///          existing file, writing has failed or the export has been cancelled; errors have been shown.</returns>
	internal async Task<bool> _ExportAsync()
	{
		if(_Running is not null) { return false; }

		string file = _FileName;
		if(file.Length == 0)
		{
			_Context.ShowError("dbcsv:error.nofile".LookUp("Please enter a file name."));
			return false;
		}

		_CsvOptions options = new() { _Delimiter = _Delimiter, _ColumnNames = _ColumnNames, _RegionalFormat = _RegionalFormat, _Quoting = _Quoting,
									  _Encoding = _Encoding };
		int rows;
		try
		{
			file = Path.GetFullPath(file);
			if(File.Exists(file) && (!_Replace(file))) { return false; }

			if(_Table is not null) { rows = _CsvWriter._Write(file, _Table, options); }
			else { rows = await _ExportItemAsync(file, options); }
		}
		catch(OperationCanceledException)
		{
			_Context.ShowMessage("dbcsv:message.cancelled".LookUp("The export has been cancelled."));
			if(_CloseWhenDone) { Close(); }
			return false;
		}
		catch(Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
		{
			_Context.ShowError("dbcsv:error.write".LookUp("The file could not be written: $MESSAGE", ("MESSAGE", ex.Message)));
			if(_CloseWhenDone) { Close(); }
			return false;
		}
		catch(Exception ex) when (ex is System.Data.Common.DbException or InvalidOperationException)
		{
			_Context.ShowError("dbcsv:error.read".LookUp("The data could not be read: $MESSAGE", ("MESSAGE", ex.Message)));
			if(_CloseWhenDone) { Close(); }
			return false;
		}

		options._CopyTo(_Settings);
		_Settings._Directory = Path.GetDirectoryName(file);
		_Settings._Save();

		_Context.ShowMessage("dbcsv:message.exported".LookUp("$ROWS rows have been exported to $FILE.", ("ROWS", rows.ToString("N0", CultureInfo.CurrentCulture)),
															 ("FILE", file)));
		DialogResult = DialogResult.OK;
		Close();
		return true;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows the window for the context: for the table or view of the explorer if it refers to one, otherwise for the
	///          result table.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="context">Context.</param>
	internal static void _Show(_CsvSettings settings, IPlugInContext context)
	{
		_CsvExportWindow? window = null;
		if(context.CatalogItem is not null)
		{
			if(CsvSupportPlugIn._GetItem(context) is ICatalogItem item) { window = new(settings, item, context); }
		}
		else if(context.Table is SqlTable table) { window = new(settings, table, context); }
		if(window is null) return;

		using(window) { window.ShowDialog(context.Owner as IWin32Window); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Exports a table or view of the explorer; the window shows the progress meanwhile.</summary>
	/// <param name="file">File name.</param>
	/// <param name="options">Options.</param>
	/// <returns>Returns the number of rows.</returns>
	/// <remarks>The export reports its progress to a field that a timer shows four times a second: progress reports posted to the
	///          window would flood its message queue, so that it would not react to Cancel. The size of the info text is fixed
	///          meanwhile, so that the window keeps its size.</remarks>
	private async Task<int> _ExportItemAsync(string file, _CsvOptions options)
	{
		string info = _LabelInfo.Text;
		using CancellationTokenSource cts = new();
		_CsvProgress progress = new();
		using System.Windows.Forms.Timer timer = new() { Interval = 250 };
		timer.Tick += (s, e) =>
		{
			int rows = progress._Value;
			if((rows > 0) && (!IsDisposed)) { _LabelInfo.Text = "dbcsv:window.progress".LookUp("$ROWS rows exported…", ("ROWS", rows.ToString("N0", CultureInfo.CurrentCulture))); }
		};

		_Running = cts;
		_SetInputEnabled(false);
		_SetSizeFixed(true);
		_LabelInfo.Text = "dbcsv:window.exporting".LookUp("Exporting…");
		timer.Start();
		try
		{
			ICatalogItem item = _Item!;
			IPlugInContext context = _Context;
			return await Task.Run(() => _CsvWriter._WriteAsync(file, context, item, options, progress, cts.Token), cts.Token);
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
			}
		}
	}


	/// <summary>Fixes the size of the info text, so that the window keeps its size, or lets it adapt to its text again.</summary>
	/// <param name="value">Determines if the size is fixed.</param>
	private void _SetSizeFixed(bool value)
	{
		Size size = (value ? _LabelInfo.Size : Size.Empty);
		_LabelInfo.MinimumSize = size;
		_LabelInfo.MaximumSize = size;
	}


	/// <summary>Enables or disables the inputs while an export is running; Cancel stays enabled.</summary>
	/// <param name="enabled">Determines if the inputs are enabled.</param>
	private void _SetInputEnabled(bool enabled)
	{
		foreach(Control i in new Control[] { _TextFile, _ButtonBrowse, _ComboDelimiter, _ComboQuoting, _ComboEncoding, _CheckColumnNames, _CheckRegional, _ButtonExport })
		{
			i.Enabled = enabled;
		}
	}


	/// <summary>Asks if an existing file is replaced.</summary>
	/// <param name="file">File name.</param>
	/// <returns>Returns TRUE if the file is replaced, otherwise FALSE.</returns>
	private bool _Replace(string file)
	{
		if(_ReplaceForTest is not null) { return _ReplaceForTest(file); }

		return (ThemedMessageBox.Show(this, "dbcsv:window.replace".LookUp("$FILE exists already. Do you want to replace it?", ("FILE", file)), Text,
									  MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes);
	}


	/// <summary>Proposes a file name: the directory of the last export and the name of the table.</summary>
	/// <returns>Returns the file name.</returns>
	private string _ProposeFileName()
	{
		string? dir = _Settings._Directory;
		if(string.IsNullOrEmpty(dir) || (!Directory.Exists(dir))) { dir = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments); }

		string name = "result";
		if(_Item is not null) { name = _Item.Name; }
		else if(_Table is not null)
		{
			string?[] tables = _Table.Columns.Select(m => m.BaseTable).Distinct().ToArray();
			if((tables.Length == 1) && (!string.IsNullOrWhiteSpace(tables[0]))) { name = tables[0]!; }
		}
		if(string.IsNullOrWhiteSpace(name)) { name = "result"; }
		foreach(char i in Path.GetInvalidFileNameChars()) { name = name.Replace(i, '_'); }

		return Path.Combine(dir, name + ".csv");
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
	/// <remarks>While an export is running, closing the window cancels it; the window closes when it has stopped.</remarks>
	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		if(_Running is not null)
		{
			e.Cancel = true;
			_CloseWhenDone = true;
			_Running.Cancel();
			return;
		}
		base.OnFormClosing(e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>"..." clicked: chooses the file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		using SaveFileDialog dlg = new()
		{
			Filter = "dbcsv:window.filter".LookUp("CSV Files (*.csv)|*.csv|Text Files (*.txt)|*.txt|All Files (*.*)|*.*"),
			OverwritePrompt = true,
			FileName = Path.GetFileName(_FileName)
		};
		try
		{
			string? dir = Path.GetDirectoryName(_FileName);
			if(!string.IsNullOrEmpty(dir) && Directory.Exists(dir)) { dlg.InitialDirectory = dir; }
		}
		catch(ArgumentException) {}

		if(dlg.ShowDialog(this) == DialogResult.OK) { _FileName = dlg.FileName; }
	}


	/// <summary>Export clicked.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	/// <remarks>The export starts after the pending messages: when Enter clicks the button, its character message would otherwise
	///          answer the question whether an existing file is replaced.</remarks>
	private async void _ButtonExport_Click(object? sender, EventArgs e)
	{
		await Task.Yield();
		if(!IsDisposed) { await _ExportAsync(); }
	}
}
#endif
