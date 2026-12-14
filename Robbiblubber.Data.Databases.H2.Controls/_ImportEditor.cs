namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Globalization;
using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of the import into H2 databases (Import… of a database or a schema): it runs an SQL
///          script file.</summary>
/// <remarks><para>Pages: "Source" (script file), "Options" (errors) and "Result" (the failed statements).</para>
///          <para>The file is read as UTF-8 unless it has another byte order mark. <see cref="H2Importer"/> runs on a worker thread.
///          For a schema, the names without schema refer to the schema.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ImportEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly H2ServerItem _Database;

	/// <summary>Schema of the names without schema, NULL for the schema of the connection.</summary>
	private readonly H2SchemaItem? _Schema;

	/// <summary>"Source" page.</summary>
	private readonly CatalogEditorPage _PageSource;

	/// <summary>"Options" page.</summary>
	private readonly CatalogEditorPage _PageOptions;

	/// <summary>"Result" page.</summary>
	private readonly CatalogEditorPage _PageResult;

	/// <summary>File.</summary>
	private readonly _FileField _File = new();

	/// <summary>Note on the source.</summary>
	private readonly Label _LabelSource = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>"Stop at the first error" check box.</summary>
	private readonly CheckBox _CheckStop = new() { AutoSize = true, Checked = true };

	/// <summary>Note on the options.</summary>
	private readonly Label _LabelOptions = new() { AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

	/// <summary>Result of the script.</summary>
	private readonly TextBox _TextResult = new() { Multiline = true, ReadOnly = true, ScrollBars = ScrollBars.Both, WordWrap = false, Dock = DockStyle.Fill };

	/// <summary>Determines if a script has run.</summary>
	private bool _Imported = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database.</param>
	/// <param name="schema">Schema of the names without schema, NULL for the schema of the connection.</param>
	internal _ImportEditor(H2ServerItem database, H2SchemaItem? schema = null)
	{
		_Database = database;
		_Schema = schema;

		Title = "h2:import.title".LookUp("Import: $name", ("name", ((schema is null) ? database.DisplayName : schema.DisplayName)));
		AcceptText = "h2:import.accept".LookUp("&Import");

		_PageSource = new("h2:import.page.source".LookUp("Source"));
		_PageSource.AddField("h2:import.file".LookUp("SQL &script file:"), _File);
		_LabelSource.Text = ((schema is null) ? "h2:import.hint".LookUp("The script runs on the connection of the explorer; client commands are skipped. Scripts of Export… and of SCRIPT of H2 can be run.")
											  : "h2:import.hint.schema".LookUp("The script runs on the connection of the explorer; names without schema refer to the schema $schema. Client commands are skipped.",
																			   ("schema", schema.Name)));
		_LabelSource.MaximumSize = new Size(560, 0);
		_PageSource.AddFooter(_LabelSource);

		_PageOptions = new("h2:import.page.options".LookUp("Options"));
		_CheckStop.Text = "h2:import.stop".LookUp("Sto&p at the first error");
		_PageOptions.AddField(string.Empty, _CheckStop);
		_LabelOptions.Text = "h2:import.hint.commit".LookUp("H2 commits each statement that changes the structure; the statements before an error stay executed.");
		_LabelOptions.MaximumSize = new Size(560, 0);
		_PageOptions.AddFooter(_LabelOptions);

		_PageResult = new("h2:import.page.result".LookUp("Result"));
		_PageResult.AddFill(_TextResult);

		_File.Box.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), _ExportEditor._GetFileName(database) + ".sql");

		Pages = [_PageSource, _PageOptions, _PageResult];

		_File.Box.TextChanged += _Input_Changed;
		_File.BrowseButton.Click += _ButtonBrowse_Click;
		_CheckStop.CheckedChanged += _Input_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Builds the result text of a script.</summary>
	/// <param name="result">Result.</param>
	/// <returns>Returns the text: a summary and the failed statements.</returns>
	private static string _GetResultText(H2ScriptResult result)
	{
		StringBuilder rval = new();
		rval.AppendLine(_GetSummary(result));
		foreach(H2ScriptError i in result.Errors)
		{
			string statement = i.Statement.Trim().ReplaceLineEndings(" ");
			if(statement.Length > 200) { statement = statement[..200] + "…"; }

			rval.AppendLine();
			rval.AppendLine("h2:import.result.error".LookUp("Statement $number (line $line): $message", ("number", i.Number.ToString(CultureInfo.CurrentCulture)),
															 ("line", i.Line.ToString(CultureInfo.CurrentCulture)), ("message", i.Message.ReplaceLineEndings(" "))));
			rval.AppendLine("    " + statement);
		}
		return rval.ToString();
	}


	/// <summary>Builds the summary of a script.</summary>
	/// <param name="result">Result.</param>
	/// <returns>Returns the summary.</returns>
	private static string _GetSummary(H2ScriptResult result)
	{
		string rval = "h2:import.result.summary".LookUp("$executed of $count statements executed, $errors errors, $skipped skipped.",
														("executed", result.Executed.ToString("N0", CultureInfo.CurrentCulture)),
														("count", result.Statements.ToString("N0", CultureInfo.CurrentCulture)),
														("errors", result.Errors.Count.ToString("N0", CultureInfo.CurrentCulture)),
														("skipped", result.Skipped.ToString("N0", CultureInfo.CurrentCulture)));
		if(result.Stopped) { rval += " " + "h2:import.result.stopped".LookUp("The script has stopped at the error."); }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the file box, for tests.</summary>
	internal TextBox _FileBox
	{
		get { return _File.Box; }
	}


	/// <summary>Gets the "Stop at the first error" box, for tests.</summary>
	internal CheckBox _StopBox
	{
		get { return _CheckStop; }
	}


	/// <summary>Gets the result text, for tests.</summary>
	internal string _ResultText
	{
		get { return _TextResult.Text; }
	}


	/// <summary>Gets the note on the source, for tests.</summary>
	internal string _SourceHint
	{
		get { return _LabelSource.Text; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogTaskEditor                                                                                   //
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
	public string AcceptText
	{
		get;
	}


	/// <inheritdoc/>
	public string? Error
	{
		get
		{
			string? file = _File.FullPath;
			if(file is null) { return "h2:import.error.nofilename".LookUp("Enter a valid file name."); }
			if(!File.Exists(file)) { return "h2:import.error.nofile".LookUp("The file $file does not exist.", ("file", file)); }
			return null;
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		string file = _File.FullPath!;
		H2Importer importer = new(_Database.Catalog);
		H2ScriptOptions options = new() { StopOnError = _CheckStop.Checked, Schema = _Schema?.Name };

		_Imported = true;
		H2ScriptResult result = await Task.Run(async () =>
		{
			string script;
			using(StreamReader reader = new(file, new UTF8Encoding(false), true)) { script = await reader.ReadToEndAsync(cancellationToken); }
			return await importer.ExecuteScriptAsync(script, options, progress, cancellationToken);
		}, cancellationToken);

		_TextResult.Text = _GetResultText(result);
		string rval = _GetSummary(result);
		if(result.Errors.Count > 0) { rval += " " + "h2:import.result.see".LookUp("See the Result tab."); }

		return rval;
	}


	/// <inheritdoc/>
	public CatalogCommandResult GetResult()
	{
		return (_Imported ? new(true) : CatalogCommandResult.None);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the changes of the input fields.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Input_Changed(object? sender, EventArgs e)
	{
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the Click event of the "…" button: the user chooses the file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		_File.Browse(false, "h2:export.filter".LookUp("SQL Scripts (*.sql)|*.sql|All Files (*.*)|*.*"), "sql");
	}
}
