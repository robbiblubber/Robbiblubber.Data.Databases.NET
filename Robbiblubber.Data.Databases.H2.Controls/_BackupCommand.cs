namespace Robbiblubber.Data.Databases.H2.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Back Up… for H2 databases: it writes a ZIP file with <c>BACKUP TO</c>.</summary>
/// <remarks>Not available for in-memory connections; for an in-memory database behind a JDBC URL, the window shows that it cannot
///          be backed up.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(H2ProviderDescriptor.KEY)]
internal sealed class _BackupCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the database of a server item is a database file opened by the Java host on this computer.</summary>
	/// <param name="server">Server item.</param>
	/// <returns>Returns TRUE for database files, FALSE for servers, URLs and in-memory databases.</returns>
	internal static bool _IsLocal(H2ServerItem server)
	{
		return ((server.Catalog.Provider is H2Provider p) && (p.Mode == H2ConnectionMode.FILE));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "backup"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.BACKUP; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "dbclient:command.backup".LookUp("Back Up…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for databases that are not in-memory connections.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is H2ServerItem server) && (!((server.Catalog.Provider is H2Provider p) && (p.Mode == H2ConnectionMode.MEMORY))));
	}


	/// <inheritdoc/>
	public async Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		H2ServerItem server = ((context.Item as H2ServerItem) ?? throw new InvalidOperationException("The item is no H2 database."));
		string? path = await new H2Backup(server.Catalog).GetDatabasePathAsync(context.CancellationToken);

		using _BackupEditor editor = new(server, path, _IsLocal(server));
		return CatalogTaskDialog.Show(editor, context);
	}
}
