namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the editor of "Switch to Container…" of Oracle connections.</summary>
/// <remarks><para>It offers the containers the user can see (<see cref="OracleContainers"/>); another name can be typed, because
///          <c>V$CONTAINERS</c> lists the pluggable databases only for users with container data of all containers. It
///          offers to save the container in the connection, if the application can save the connection
///          (<see cref="CatalogCommandContext.CanSaveConnection"/>).</para>
///          <para>The switch is applied to all connections of the application that belong to the explorer
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>) with <see cref="OracleProvider.ChangeContainerAsync"/>:
///          open connections are closed and opened again in the container.</para></remarks>
[SupportedOSPlatform("windows")]
internal sealed class _SwitchContainerEditor: ICatalogTaskEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Containers.</summary>
	private readonly OracleContainers _Containers;

	/// <summary>Context.</summary>
	private readonly CatalogCommandContext _Context;

	/// <summary>Page.</summary>
	private readonly CatalogEditorPage _Page;

	/// <summary>Container.</summary>
	private readonly ComboBox _Container = new() { DropDownStyle = ComboBoxStyle.DropDown, Width = 240 };

	/// <summary>"Save in the connection" check box.</summary>
	private readonly CheckBox _Save = new() { AutoSize = true };



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="containers">Containers.</param>
	/// <param name="context">Context.</param>
	internal _SwitchContainerEditor(OracleContainers containers, CatalogCommandContext context)
	{
		_Containers = containers;
		_Context = context;

		Title = "oracle:switch.title".LookUp("Switch to Container: $name", ("name", containers.Current));
		AcceptText = "oracle:switch.accept".LookUp("&Switch");
		_Save.Text = "oracle:switch.save".LookUp("&Save in the connection");
		_Save.Enabled = context.CanSaveConnection;

		foreach(string i in containers.Names) { _Container.Items.Add(i); }
		_Container.Text = (containers.Names.FirstOrDefault(m => m != containers.Current) ?? string.Empty);
		_Container.TextChanged += (s, e) => InputChanged?.Invoke(this, EventArgs.Empty);

		_Page = new("oracle:switch.page".LookUp("Switch"));
		_Page.AddRow(new Label { AutoSize = true, Margin = new Padding(0, 3, 0, 9),
								 Text = "oracle:switch.question".LookUp("The connection works in the container $name. Switch to:", ("name", containers.Current)) });
		_Page.AddField("oracle:switch.container".LookUp("&Container:"), _Container);
		_Page.AddField(string.Empty, _Save);
		_Page.AddFooter(new Label { AutoSize = true, Margin = new Padding(0, 6, 0, 4), MaximumSize = new Size(440, 0),
									Text = "oracle:switch.hint".LookUp("The explorer and the tabs of the window switch to the container; their sessions start again. Tabs with an open transaction switch when the transaction has ended. Without saving, the connection uses the container until the window is closed or uses another connection.") });
		Pages = [_Page];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the container combo box, for tests.</summary>
	internal ComboBox _ContainerBox
	{
		get { return _Container; }
	}


	/// <summary>Gets the "Save in the connection" check box, for tests.</summary>
	internal CheckBox _SaveCheckBox
	{
		get { return _Save; }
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
	/// <remarks>A name is needed, and it must not be that of the current container.</remarks>
	public string? Error
	{
		get
		{
			string name = _Container.Text.Trim();
			if(name.Length == 0) { return "oracle:switch.error.empty".LookUp("Enter the name of a container."); }
			if(name.Equals(_Containers.Current, StringComparison.OrdinalIgnoreCase))
			{
				return "oracle:switch.error.current".LookUp("The connection already works in the container $name.", ("name", _Containers.Current));
			}
			return null;
		}
	}


	/// <inheritdoc/>
	/// <remarks>The switch runs with the cancellation token of the dialog, not with the one of the command: the explorer cancels
	///          its commands when its connection is closed, which the switch does.</remarks>
	public async Task<string?> RunAsync(IProgress<string> progress, CancellationToken cancellationToken)
	{
		string name = _Container.Text.Trim();
		progress.Report("oracle:switch.running".LookUp("Switching to $name…", ("name", name)));

		CatalogCommandContext context = new(_Context.Item, _Context.Owner, cancellationToken)
		{
			ConfigureConnections = _Context.ConfigureConnections,
			CanSaveConnection = _Context.CanSaveConnection
		};
		await context.ApplyToConnectionsAsync((m, n) => ((m is OracleProvider p) ? p.ChangeContainerAsync(name, n) : Task.CompletedTask), _Save.Checked);
		return null;
	}


	/// <inheritdoc/>
	/// <remarks>The catalog is loaded again, so the explorer shows the container.</remarks>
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
