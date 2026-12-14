namespace Robbiblubber.Data.Databases.MongoDb.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of "Switch to Database…" of MongoDB connections.</summary>
/// <remarks><para>It asks for the switch and offers to save the database in the connection, if the application can save the
///          connection (<see cref="CatalogCommandContext.CanSaveConnection"/>).</para>
///          <para>The switch is applied to all connections of the application that belong to the explorer
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>) with <see cref="MongoDbProvider.ChangeDatabaseAsync"/>:
///          the connections switch like <c>use</c>.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SwitchDatabaseEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database to switch to.</summary>
	private readonly MongoDbDatabaseItem _Database;

	/// <summary>Context.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Page.</summary>
	private readonly CatalogEditorPage _Page;

	/// <summary>"Save in the connection" check box.</summary>
	private readonly CheckBox _Save = new() { AutoSize = true };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="database">Database to switch to.</param>
	/// <param name="context">Context.</param>
	internal _SwitchDatabaseEditor(MongoDbDatabaseItem database, CatalogCommandContext context)
	{
		_Database = database;
		_Context = context;

		Title = "mongodb:switch.title".LookUp("Switch to Database: $name", ("name", database.Name));
		AcceptText = "mongodb:switch.accept".LookUp("&Switch");
		_Save.Text = "mongodb:switch.save".LookUp("&Save in the connection");
		_Save.Enabled = context.CanSaveConnection;

		_Page = new("mongodb:switch.page".LookUp("Switch"));
		_Page.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 3, 0, 9),
								 Text = "mongodb:switch.question".LookUp("Switch the connection to the database $name?", ("name", database.Name)) });
		_Page.AddField(string.Empty, _Save);
		_Page.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 6, 0, 4), MaximumSize = new Size(440, 0),
									Text = "mongodb:switch.hint".LookUp("The explorer and the tabs of the window switch to the database, like use; their sessions and JavaScript variables are kept. Tabs with an open transaction switch when the transaction has ended. Without saving, the connection uses the database until the window is closed or uses another connection. use, in contrast, switches only one tab.") });
		Pages = [_Page];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the "Save in the connection" check box, for tests.</summary>
	internal CheckBox _SaveCheckBox
	{
		get { return _Save; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogTaskEditor                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The editor has no input that can be wrong, so the event is never raised.</remarks>
	public event EventHandler? InputChanged
	{
		add {}
		remove {}
	}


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
		get { return null; }
	}


	/// <inheritdoc/>
	/// <remarks>The switch runs with the cancellation token of the dialog, like the switch of the other providers.</remarks>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		string name = _Database.Name;
		progress.Report("mongodb:switch.running".LookUp("Switching to $name…", ("name", name)));

		CatalogCommandContext context = new(_Context.Item, _Context.Owner, cancellationToken)
		{
			ConfigureConnections = _Context.ConfigureConnections,
			CanSaveConnection = _Context.CanSaveConnection
		};
		await context.ApplyToConnectionsAsync((m, n) => ((m is MongoDbProvider p) ? p.ChangeDatabaseAsync(name, n) : Task.CompletedTask), _Save.Checked);
		return null;
	}


	/// <inheritdoc/>
	/// <remarks>The catalog is loaded again, so the explorer loads the new database and scripts of the explorer write it as <c>db</c>.</remarks>
	public CatalogCommandResult GetResult()
	{
		return new CatalogCommandResult(true);
	}


	/// <inheritdoc/>
	public void Dispose()
	{
		foreach(Control i in Pages) { i.Dispose(); }
	}
}
