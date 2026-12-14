namespace Robbiblubber.Data.Databases.MySqlBase.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class provides a base implementation for the command "Switch to Database…" of the providers of the MySQL family:
///          it opens the editor that switches the default database of the connection.</summary>
/// <remarks><para>The connection switches to the database in the explorer and in the tabs of the window
///          (<see cref="CatalogCommandContext.ApplyToConnectionsAsync"/>), on request also in the saved connection; the sessions
///          are kept (<see cref="MySqlBaseProvider.ChangeDatabaseAsync"/>).</para>
///          <para>Derived classes are marked with <see cref="CatalogCommandAttribute"/> for their provider.</para></remarks>
[SupportedOSPlatform("windows")]
public abstract class MySqlBaseSwitchDatabaseCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Databases the command is not available for.</summary>
	private static readonly HashSet<string> _Excluded = new(["information_schema", "performance_schema"], StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	protected MySqlBaseSwitchDatabaseCommand()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "switchdatabase"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.CONNECTION; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "mysqlbase:command.switchdatabase".LookUp("&Switch to Database…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for the databases except the default database of the connection, <c>information_schema</c> and
	///          <c>performance_schema</c>; not as guest of another provider.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is MySqlBaseDatabaseItem { IsDefault: false } database) && (database.Catalog.Provider.HostProvider is null) &&
				(!_Excluded.Contains(database.Name)));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		MySqlBaseDatabaseItem database = ((context.Item as MySqlBaseDatabaseItem) ?? throw new InvalidOperationException("The item is no database."));
		using _SwitchDatabaseEditor editor = new(database, context);
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
