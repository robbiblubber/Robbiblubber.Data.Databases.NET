namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;



/// <summary>This class implements catalog actions that run a database command and check its answer, for example
///          <c>validate</c>.</summary>
/// <remarks>The shell statement is shown as the SQL of the action; the action itself runs the command directly, so it can
///          read the answer. It fails with the message that the check returns.</remarks>
internal sealed class _MongoDbCommandAction: CatalogSqlAction
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Database.</summary>
	private readonly string _Database;

	/// <summary>Command.</summary>
	private readonly BsonDocument _Command;

	/// <summary>Function that checks the answer and returns the error, NULL if there is none.</summary>
	private readonly Func<BsonDocument, string?> _Check;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="key">Key.</param>
	/// <param name="symbol">Locale symbol of the text.</param>
	/// <param name="defaultText">Default text.</param>
	/// <param name="options">Options.</param>
	/// <param name="statement">Shell statement that is equivalent to the command.</param>
	/// <param name="database">Database.</param>
	/// <param name="command">Command.</param>
	/// <param name="check">Function that checks the answer and returns the error, NULL if there is none.</param>
	internal _MongoDbCommandAction(string key, string symbol, string defaultText, CatalogActionOption options, string statement, string database,
								   BsonDocument command, Func<BsonDocument, string?> check): base(key, symbol, defaultText, options, m => statement)
	{
		_Database = database;
		_Command = command;
		_Check = check;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogSqlAction                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <exception cref="InvalidOperationException">Thrown when the check of the answer fails.</exception>
	public override async ValueTask ExecuteAsync(ICatalogItem item, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(item);
		if(item is not CatalogItemBase b) { throw new ArgumentException("Catalog items have to derive from CatalogItemBase.", nameof(item)); }

		BsonDocument answer = await b.Catalog.UseConnectionAsync((m, n) => MongoDbCatalog._RunAsync(m, _Database, _Command, n), cancellationToken).ConfigureAwait(false);
		if(_Check(answer) is string error) { throw new InvalidOperationException(error); }

		if(Options.HasFlag(CatalogActionOption.REFRESH_ITEM)) { item.Invalidate(); }
		if(Options.HasFlag(CatalogActionOption.REFRESH_PARENT)) { item.Parent?.Invalidate(); }
		if(Options.HasFlag(CatalogActionOption.REFRESH_OWNER)) { GetOwner(item)?.Invalidate(); }
	}
}
