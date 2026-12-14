namespace Robbiblubber.Data.Databases.Sqlite.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Check… for SQLite databases and tables: integrity, quick and foreign key checks.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqliteProviderDescriptor.KEY)]
internal sealed class _CheckCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "check"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.CHECK; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "dbclient:command.check".LookUp("Check…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 10; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for databases and user tables.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is SqliteDatabaseItem) || ((item is SqliteTableItem table) && _SqliteObjects._IsUserTable(table)));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		using _CheckEditor editor = context.Item switch
		{
			SqliteDatabaseItem database => new(database, null),
			SqliteTableItem table => new(table.Database, table.Name),
			_ => throw new InvalidOperationException("The item is no database or table.")
		};
		return Task.FromResult(CatalogTaskDialog.Show(editor, context));
	}
}
