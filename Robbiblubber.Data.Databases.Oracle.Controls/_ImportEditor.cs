namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Globalization;
using System.Runtime.Versioning;
using System.Text;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of the import into Oracle (Import… of the server or a schema): it runs an SQL script
///          file.</summary>
/// <remarks><para>Pages: "Source" (script file), "Options" (errors) and "Result" (the failed statements).</para>
///          <para>The file is read as UTF-8 unless it has another byte order mark. <see cref="OracleImporter"/> runs on a worker
///          thread.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _ImportEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly ICatalog _Catalog;

	/// <summary>Schema in which the script runs, NULL for the current schema.</summary>
	private readonly OracleSchemaItem? _Schema;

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
	/// <param name="catalog">Catalog of the Oracle connection.</param>
	/// <param name="schema">Schema in which the script runs, NULL for the current schema.</param>
	internal _ImportEditor(ICatalog catalog, OracleSchemaItem? schema)
	{
		_Catalog = catalog;
		_Schema = (((schema is null) || schema.IsSessionUser) ? null : schema);

		Title = "oracle:import.title".LookUp("Import: $name", ("name", (schema?.DisplayName ?? catalog.Items[0].DisplayName)));
		AcceptText = "oracle:import.accept".LookUp("&Import");

		_PageSource = new("oracle:import.page.source".LookUp("Source"));
		_PageSource.AddField("oracle:import.file".LookUp("SQL &script file:"), _File);
		_LabelSource.Text = ((_Schema is null) ? "oracle:import.hint".LookUp("The script runs on the connection of the explorer in the current schema, as SQL*Plus runs it; EXEC is executed, other SQL*Plus commands (SET, PROMPT, @ …) are skipped.")
											   : "oracle:import.hint.schema".LookUp("The script runs on the connection of the explorer in the schema $schema, as SQL*Plus runs it; EXEC is executed, other SQL*Plus commands (SET, PROMPT, @ …) are skipped.",
																					("schema", _Schema.DisplayName)));
		_LabelSource.MaximumSize = new Size(560, 0);
		_PageSource.AddFooter(_LabelSource);

		_PageOptions = new("oracle:import.page.options".LookUp("Options"));
		_CheckStop.Text = "oracle:import.stop".LookUp("Sto&p at the first error");
		_PageOptions.AddField(string.Empty, _CheckStop);
		_LabelOptions.MaximumSize = new Size(560, 0);
		_PageOptions.AddFooter(_LabelOptions);

		_PageResult = new("oracle:import.page.result".LookUp("Result"));
		_PageResult.AddFill(_TextResult);

		_File.Box.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), (schema?.Name ?? "export") + ".sql");

		Pages = [_PageSource, _PageOptions, _PageResult];
		_UpdateControls();

		_File.Box.TextChanged += _Input_Changed;
		_File.BrowseButton.Click += _ButtonBrowse_Click;
		_CheckStop.CheckedChanged += _Options_Changed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Builds the result text of a script.</summary>
	/// <param name="result">Result.</param>
	/// <returns>Returns the text: a summary and the failed statements.</returns>
	private static string _GetResultText(OracleScriptResult result)
	{
		StringBuilder rval = new();
		rval.AppendLine(_GetSummary(result));
		foreach(OracleScriptError i in result.Errors)
		{
			string statement = i.Statement.ReplaceLineEndings(" ");
			if(statement.Length > 200) { statement = statement[..200] + "…"; }

			rval.AppendLine();
			rval.AppendLine("oracle:import.result.error".LookUp("Statement $number (line $line): $message", ("number", i.Number.ToString(CultureInfo.CurrentCulture)),
															 ("line", i.Line.ToString(CultureInfo.CurrentCulture)), ("message", i.Message.ReplaceLineEndings(" "))));
			rval.AppendLine("    " + statement);
		}
		return rval.ToString();
	}


	/// <summary>Builds the summary of a script.</summary>
	/// <param name="result">Result.</param>
	/// <returns>Returns the summary.</returns>
	private static string _GetSummary(OracleScriptResult result)
	{
		string rval = "oracle:import.result.summary".LookUp("$executed of $count statements executed, $errors errors, $skipped skipped.",
															("executed", result.Executed.ToString("N0", CultureInfo.CurrentCulture)),
															("count", result.Statements.ToString("N0", CultureInfo.CurrentCulture)),
															("errors", result.Errors.Count.ToString("N0", CultureInfo.CurrentCulture)),
															("skipped", result.Skipped.ToString("N0", CultureInfo.CurrentCulture)));
		if(result.Stopped) { rval += " " + "oracle:import.result.stopped".LookUp("The script has stopped at the error."); }
		if(result.RolledBack) { rval += " " + "oracle:import.result.rolledback".LookUp("The changes since the last commit have been rolled back."); }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows what the options do.</summary>
	private void _UpdateControls()
	{
		_LabelOptions.Text = (_CheckStop.Checked ? "oracle:import.hint.stop".LookUp("An error rolls back the changes since the last commit; DDL statements commit, so the statements before them stay executed.")
												 : "oracle:import.hint.continue".LookUp("A failed statement is rolled back alone; the other statements are committed at the end."));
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


	/// <summary>Gets the options of the input, for tests.</summary>
	internal OracleScriptOptions _Options
	{
		get { return new() { StopOnError = _CheckStop.Checked, Schema = _Schema?.Name }; }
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
			if(file is null) { return "oracle:import.error.nofilename".LookUp("Enter a valid file name."); }
			if(!File.Exists(file)) { return "oracle:import.error.nofile".LookUp("The file $file does not exist.", ("file", file)); }
			return null;
		}
	}


	/// <inheritdoc/>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		if(Error is string error) { throw new InvalidOperationException(error); }

		string file = _File.FullPath!;
		OracleImporter importer = new(_Catalog);
		OracleScriptOptions options = _Options;

		_Imported = true;
		OracleScriptResult result = await Task.Run(async () =>
		{
			string script;
			using(StreamReader reader = new(file, new UTF8Encoding(false), true)) { script = await reader.ReadToEndAsync(cancellationToken); }
			return await importer.ExecuteScriptAsync(script, options, progress, cancellationToken);
		}, cancellationToken);

		_TextResult.Text = _GetResultText(result);
		string rval = _GetSummary(result);
		if(result.Errors.Count > 0) { rval += " " + "oracle:import.result.see".LookUp("See the Result tab."); }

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


	/// <summary>Handles the changes of the options.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Options_Changed(object? sender, EventArgs e)
	{
		_UpdateControls();
		InputChanged?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Handles the Click event of the "…" button: the user chooses the file.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _ButtonBrowse_Click(object? sender, EventArgs e)
	{
		_File.Browse(false, "oracle:export.filter".LookUp("SQL Scripts (*.sql)|*.sql|All Files (*.*)|*.*"), "sql");
	}
}
