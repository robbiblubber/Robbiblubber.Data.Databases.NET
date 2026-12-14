namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;

using System.Runtime.Versioning;

using Microsoft.Extensions.AI;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;
using Robbiblubber.Spellbook;
using Robbiblubber.Spellbook.Controls.Themes;
using Robbiblubber.Util.LanguageModels;



/// <summary>This window writes the documentation of the tables and views of a schema or database into a folder, one Markdown file
///          for each ("Document Tables…" in the explorer).</summary>
/// <remarks>The window is not modal, so that the user can go on working while Joey writes. Existing files are skipped unless they
///          may be overwritten; an object that fails does not stop the others.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _DocumentWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Shared state.</summary>
	private readonly _AiState _State;

	/// <summary>Context of the command.</summary>
	private readonly IPlugInContext _Context;

	/// <summary>Schema or database.</summary>
	private readonly ICatalogItem _Container;

	/// <summary>Explanation.</summary>
	private readonly Label _LabelInfo = new() { AutoSize = true, Margin = new Padding(0, 0, 0, 6) };

	/// <summary>Tables and views.</summary>
	private readonly CheckedListBox _ListItems = new() { Dock = DockStyle.Fill, CheckOnClick = true, IntegralHeight = false, Margin = new Padding(0) };

	/// <summary>Button "Select All".</summary>
	private readonly Button _ButtonAll = new() { AutoSize = true, UseVisualStyleBackColor = true, Margin = new Padding(0, 6, 6, 6) };

	/// <summary>Button "Select None".</summary>
	private readonly Button _ButtonNone = new() { AutoSize = true, UseVisualStyleBackColor = true, Margin = new Padding(0, 6, 0, 6) };

	/// <summary>Folder.</summary>
	private readonly TextBox _TextFolder = new() { Dock = DockStyle.Fill, Margin = new Padding(0, 3, 6, 3) };

	/// <summary>Button "Browse…".</summary>
	private readonly Button _ButtonBrowse = new() { AutoSize = true, UseVisualStyleBackColor = true, Margin = new Padding(0, 2, 0, 2) };

	/// <summary>Check box "Overwrite existing files".</summary>
	private readonly CheckBox _CheckOverwrite = new() { AutoSize = true, Margin = new Padding(0, 6, 0, 6) };

	/// <summary>Progress.</summary>
	private readonly ProgressBar _Progress = new() { Dock = DockStyle.Fill, Height = 16, Margin = new Padding(0, 6, 0, 3) };

	/// <summary>Status.</summary>
	private readonly Label _LabelStatus = new() { AutoSize = true, Margin = new Padding(0, 3, 0, 3) };

	/// <summary>What has been done for each object.</summary>
	private readonly ListBox _ListLog = new() { Dock = DockStyle.Fill, IntegralHeight = false, Height = 90, Margin = new Padding(0, 3, 0, 0) };

	/// <summary>Button "Start" or "Stop".</summary>
	private readonly Button _ButtonStart = new() { Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0, 0, 6, 0) };

	/// <summary>Button "Close".</summary>
	private readonly Button _ButtonClose = new() { Size = new Size(100, 27), UseVisualStyleBackColor = true, Margin = new Padding(0) };

	/// <summary>Cancels the documentation being written, NULL if none is being written.</summary>
	private CancellationTokenSource? _Running = null;

	/// <summary>Determines if the window is closed when the documentation being written has stopped.</summary>
	private bool _CloseWhenDone = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="state">Shared state.</param>
	/// <param name="context">Context of the command; it has the catalog and the language of the connection.</param>
	/// <param name="container">Schema or database.</param>
	internal _DocumentWindow(_AiState state, IPlugInContext context, ICatalogItem container): base()
	{
		ListCommands.Attach(_ListItems);
		ListCommands.Attach(_ListLog);
		_State = state;
		_Context = context;
		_Container = container;

		AutoScaleDimensions = new SizeF(7F, 15F);
		AutoScaleMode = AutoScaleMode.Font;
		ClientSize = new Size(560, 560);
		MinimumSize = new Size(420, 420);
		ShowIcon = false;
		ShowInTaskbar = false;
		MinimizeBox = false;
		StartPosition = FormStartPosition.CenterParent;
		Padding = new Padding(12);
		Text = "dbai:document.title".LookUp("Document Tables of $NAME", ("NAME", container.DisplayName));

		_LabelInfo.Text = "dbai:document.info".LookUp("Joey writes the documentation of each selected table and view into a Markdown file in the folder, as \"Documentation\" in the explorer does.");
		_LabelInfo.MaximumSize = new Size(530, 0);
		_ButtonAll.Text = "dbai:document.all".LookUp("Select &All");
		_ButtonNone.Text = "dbai:document.none".LookUp("Select &None");
		_ButtonBrowse.Text = "dbai:document.browse".LookUp("&Browse…");
		_CheckOverwrite.Text = "dbai:document.overwrite".LookUp("&Overwrite existing files");
		_ButtonStart.Text = "dbai:document.start".LookUp("&Start");
		_ButtonClose.Text = "dbai:window.close".LookUp("Close");
		_TextFolder.Text = (state._DocumentFolder ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments));
		_ButtonStart.Enabled = false;

		Label folder = new() { AutoSize = true, Text = "dbai:document.folder".LookUp("&Folder:"), Anchor = AnchorStyles.Left, Margin = new Padding(0, 3, 6, 3) };
		TableLayoutPanel folderRow = new() { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 3, RowCount = 1, Margin = new Padding(0, 6, 0, 0) };
		folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
		folderRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
		folderRow.Controls.Add(folder, 0, 0);
		folderRow.Controls.Add(_TextFolder, 1, 0);
		folderRow.Controls.Add(_ButtonBrowse, 2, 0);

		FlowLayoutPanel select = new() { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
		select.Controls.AddRange([_ButtonAll, _ButtonNone]);

		FlowLayoutPanel buttons = new() { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Dock = DockStyle.Fill, Margin = new Padding(0, 8, 0, 0) };
		buttons.Controls.AddRange([_ButtonClose, _ButtonStart]);

		TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 9, Margin = new Padding(0) };
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 60F));
		for(int i = 0; i < 5; i++) { layout.RowStyles.Add(new RowStyle(SizeType.AutoSize)); }
		layout.RowStyles.Add(new RowStyle(SizeType.Percent, 40F));
		layout.RowStyles.Add(new RowStyle(SizeType.AutoSize));
		layout.Controls.Add(_LabelInfo, 0, 0);
		layout.Controls.Add(_ListItems, 0, 1);
		layout.Controls.Add(select, 0, 2);
		layout.Controls.Add(folderRow, 0, 3);
		layout.Controls.Add(_CheckOverwrite, 0, 4);
		layout.Controls.Add(_Progress, 0, 5);
		layout.Controls.Add(_LabelStatus, 0, 6);
		layout.Controls.Add(_ListLog, 0, 7);
		layout.Controls.Add(buttons, 0, 8);
		Controls.Add(layout);

		_ButtonAll.Click += (s, e) => _CheckAll(true);
		_ButtonNone.Click += (s, e) => _CheckAll(false);
		_ButtonBrowse.Click += _ButtonBrowse_Click;
		_ButtonStart.Click += _ButtonStart_Click;
		_ButtonClose.Click += (s, e) => Close();
		CancelButton = _ButtonClose;
		ThemeManager.Apply(this);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Checks or unchecks all tables and views.</summary>
	/// <param name="check">Determines if they are checked.</param>
	private void _CheckAll(bool check)
	{
		for(int i = 0; i < _ListItems.Items.Count; i++) { _ListItems.SetItemChecked(i, check); }
	}


	/// <summary>Loads the tables and views of the schema or database.</summary>
	/// <returns>Returns a task that completes when they have been loaded.</returns>
	private async Task _LoadAsync()
	{
		if((_Context.Catalog is null) || (_Context.Language is null))
		{
			_LabelStatus.Text = "dbai:document.offline".LookUp("The window is not connected.");
			return;
		}

		_LabelStatus.Text = "dbai:chat.loading".LookUp("Loading…");
		try
		{
			IReadOnlyList<ICatalogItem> items = await _Documenter._GetRelationsAsync(new SqlCatalogCache(_Context.Catalog), _Container, CancellationToken.None);
			if(IsDisposed) return;

			foreach(ICatalogItem i in items) { _ListItems.Items.Add(new _Item(i), true); }
			_LabelStatus.Text = "dbai:document.count".LookUp("$COUNT tables and views.", ("COUNT", items.Count.ToString()));
			_ButtonStart.Enabled = (items.Count > 0);
		}
		catch(Exception ex)
		{
			if(!IsDisposed) { _LabelStatus.Text = ex.Message; }
		}
	}


	/// <summary>Asks if the structure may be sent, as the options and the earlier choices for the connection allow.</summary>
	/// <param name="count">Number of tables and views.</param>
	/// <returns>Returns TRUE if it may be sent, otherwise returns FALSE.</returns>
	private bool _AllowSchema(int count)
	{
		switch(_State._Options.SchemaAccess)
		{
			case _SchemaAccess.ALWAYS: return true;
			case _SchemaAccess.NEVER:
				MessageBox.Show(this, "dbai:document.noschema".LookUp("Documentation needs the structure of the tables, but Joey may not send it. This can be changed in Tools > Settings > Joey (AI)."),
								Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
				return false;
		}
		if(_State._Store._Load(_Context.Window?.ConnectionKey ?? string.Empty)._SchemaAllowed) { return true; }

		return (MessageBox.Show(this, "dbai:document.askschema".LookUp("May Joey send the structure of the $COUNT selected tables and views (names, columns, keys, indexes) to the model? No data is sent with it.",
																	   ("COUNT", count.ToString())), Text, MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes);
	}


	/// <summary>Writes the documentation of the selected tables and views.</summary>
	/// <returns>Returns a task that completes when all have been written or writing has been stopped.</returns>
	private async Task _RunAsync()
	{
		ICatalogItem[] items = _ListItems.CheckedItems.OfType<_Item>().Select(m => m._Value).ToArray();
		string folder = _TextFolder.Text.Trim();
		if((items.Length == 0) || (_Context.Catalog is null) || (_Context.Language is null)) return;
		if(folder.Length == 0)
		{
			_TextFolder.Focus();
			return;
		}

		try
		{
			Directory.CreateDirectory(folder);
		}
		catch(Exception ex)
		{
			MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
			return;
		}
		_State._DocumentFolder = folder;
		if(!_AllowSchema(items.Length)) return;

		IChatClient client;
		ModelConfiguration model;
		try
		{
			client = _State._CreateChatClient(this, out model);
		}
		catch(_AssistantException ex)
		{
			MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
			return;
		}

		using CancellationTokenSource running = new();
		CancellationToken token = running.Token;
		_Running = running;
		_SetRunning(true);
		_ListLog.Items.Clear();
		_Progress.Maximum = items.Length;
		_Progress.Value = 0;

		int written = 0, skipped = 0, failed = 0;
		try
		{
			if(model.UseOllama) { await model.PrepareAsync(m => BeginInvoke(() => _LabelStatus.Text = m), _AiState._LookUp, token); }

			bool tools = _State._Options.UseTools;
			string notes = _State._Store._Load(_Context.Window?.ConnectionKey ?? string.Empty)._Notes;
			string instructions = _Prompts._GetInstructions(_Context.ProviderName, _Context.ServerVersion, _Context.Language.Key, notes, true, tools, false);
			_SchemaContext schema = new(_Context.Catalog, _Context.Language);

			for(int i = 0; i < items.Length; i++)
			{
				token.ThrowIfCancellationRequested();
				ICatalogItem item = items[i];
				string path = _Documenter._GetPath(folder, item);
				_LabelStatus.Text = "dbai:document.running".LookUp("Documenting $INDEX of $COUNT: $NAME…", ("INDEX", (i + 1).ToString()), ("COUNT", items.Length.ToString()),
																	 ("NAME", item.QualifiedName));

				if(File.Exists(path) && (!_CheckOverwrite.Checked))
				{
					_Log("dbai:document.skipped".LookUp("$FILE exists, skipped.", ("FILE", Path.GetFileName(path))));
					skipped++;
				}
				else
				{
					try
					{
						string text = await _Documenter._DocumentAsync(client, schema, item, instructions, tools, token);
						await File.WriteAllTextAsync(path, _Prompts._ToFileText(text), token);
						_Log("dbai:document.written".LookUp("$FILE written.", ("FILE", Path.GetFileName(path))));
						written++;
					}
					catch(Exception ex) when (!token.IsCancellationRequested)
					{
						_Log("dbai:document.failed".LookUp("$NAME failed: $MESSAGE", ("NAME", item.QualifiedName), ("MESSAGE", ex.Message)));
						failed++;
					}
				}
				if(!IsDisposed) { _Progress.Value = (i + 1); }
			}
			if(!IsDisposed)
			{
				_LabelStatus.Text = "dbai:document.done".LookUp("Done: $WRITTEN written, $SKIPPED skipped, $FAILED failed.", ("WRITTEN", written.ToString()),
															   ("SKIPPED", skipped.ToString()), ("FAILED", failed.ToString()));
			}
		}
		catch(OperationCanceledException) when (token.IsCancellationRequested)
		{
			if(!IsDisposed) { _LabelStatus.Text = "dbai:document.stopped".LookUp("Stopped, $WRITTEN written.", ("WRITTEN", written.ToString())); }
		}
		catch(Exception ex)
		{
			if(!IsDisposed) { _LabelStatus.Text = ex.Message; }
		}
		finally
		{
			client.Dispose();
			_Running = null;
			if(!IsDisposed) { _SetRunning(false); }
		}
		if(_CloseWhenDone && (!IsDisposed)) { Close(); }
	}


	/// <summary>Adds a line to the log and shows it.</summary>
	/// <param name="text">Text.</param>
	private void _Log(string text)
	{
		if(IsDisposed) return;
		_ListLog.Items.Add(text);
		_ListLog.TopIndex = (_ListLog.Items.Count - 1);
	}


	/// <summary>Enables the controls while documentation is written or not.</summary>
	/// <param name="running">Determines if documentation is being written.</param>
	private void _SetRunning(bool running)
	{
		_ListItems.Enabled = (!running);
		_ButtonAll.Enabled = (!running);
		_ButtonNone.Enabled = (!running);
		_TextFolder.Enabled = (!running);
		_ButtonBrowse.Enabled = (!running);
		_CheckOverwrite.Enabled = (!running);
		_ButtonStart.Text = (running ? "dbai:document.stop".LookUp("S&top") : "dbai:document.start".LookUp("&Start"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] Form                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <inheritdoc/>
	protected override void OnShown(EventArgs e)
	{
		base.OnShown(e);
		_LoadAsync().Forget();
	}


	/// <inheritdoc/>
	/// <remarks>While documentation is written, closing stops it first; the window closes when it has stopped.</remarks>
	protected override void OnFormClosing(FormClosingEventArgs e)
	{
		if(_Running is not null)
		{
			e.Cancel = true;
			_CloseWhenDone = true;
			_Running.Cancel();
		}
		base.OnFormClosing(e);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Chooses the folder.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		using FolderBrowserDialog dialog = new() { SelectedPath = _TextFolder.Text.Trim(), ShowNewFolderButton = true, UseDescriptionForTitle = true,
												   Description = "dbai:document.choosefolder".LookUp("Folder for the documentation") };
		if(dialog.ShowDialog(this) == DialogResult.OK) { _TextFolder.Text = dialog.SelectedPath; }
	}


	/// <summary>Starts or stops writing the documentation.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private async void _ButtonStart_Click(object? sender, EventArgs e)
	{
		if(_Running is not null)
		{
			_Running.Cancel();
			return;
		}
		await _RunAsync();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Item                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>This class shows a table or view in the list by its qualified name.</summary>
	/// <param name="value">Table or view.</param>
	private sealed class _Item(ICatalogItem value)
	{
		/// <summary>Gets the table or view.</summary>
		internal ICatalogItem _Value
		{
			get;
		} = value;


		/// <inheritdoc/>
		public override string ToString()
		{
			return (_Value.QualifiedName + (SqlCatalogCache.IsView(_Value) ? " (" + "dbai:document.view".LookUp("view") + ")" : string.Empty));
		}
	}
}
