namespace Robbiblubber.Data.Databases.MongoDb;

using System.Data.Common;

using MongoDB.Bson;
using MongoDB.Driver;

using Robbiblubber.Data.MongoDb;
using Robbiblubber.Data.MongoDb.Shell;



/// <summary>This class implements the catalog of a MongoDB connection.</summary>
/// <remarks><para>The root is the server (<see cref="MongoDbServerItem"/>) with the databases; a database has folders for its
///          collections, views, time series collections and system collections. Collections and views have their fields, which
///          are determined from a sample of documents and the <c>$jsonSchema</c> of the validator, collections also their
///          indexes.</para>
///          <para>Qualified names are expressions of the shell: the default database of the connection is <c>db</c>, others
///          are <c>db.getSiblingDB("name")</c>; a collection is <c>db.people</c>, or <c>db.getCollection("order items")</c>
///          if its name is no JavaScript name or is the name of a method of databases. Databases other than the default
///          database have the flag <see cref="CatalogItemFlag.ON_DEMAND"/>, so connecting does not load all databases for the
///          auto completion.</para>
///          <para>The catalog reads through the driver of the catalog connection; actions and scripts run as shell commands.
///          Scripts run statement by statement without a transaction, because MongoDB refuses commands that change the
///          structure in transactions.</para></remarks>
public sealed class MongoDbCatalog: CatalogBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Names of the methods of databases, which cannot be used as names of collections after a dot.</summary>
	private static readonly HashSet<string> _DatabaseMethods = new(MongoDbMethods.GetNames(typeof(MongoDbShellDatabase)), StringComparer.Ordinal);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Default database.</summary>
	private string _DefaultDatabase = "test";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	internal MongoDbCatalog(MongoDbProvider provider): base(provider)
	{
		if(provider.Database.Trim().Length > 0) { _DefaultDatabase = provider.Database.Trim(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets how a collection is accessed on a database.</summary>
	/// <param name="collection">Name of the collection.</param>
	/// <returns>Returns <c>.people</c>, or <c>.getCollection("order items")</c> for names that are no valid JavaScript names,
	///          methods of databases or keywords.</returns>
	internal static string _GetCollectionAccess(string collection)
	{
		bool plain = ((collection.Length > 0) && MongoDbLanguage._IsNameStart(collection[0]) && collection.All(MongoDbLanguage._IsNamePart) &&
					  (!_DatabaseMethods.Contains(collection)) && (!MongoDbLanguage.Instance.Keywords.Contains(collection)));
		return (plain ? ("." + collection) : (".getCollection(" + MongoDbLanguage._Quote(collection) + ")"));
	}


	/// <summary>Gets if a database is a system database.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns TRUE for <c>admin</c>, <c>config</c> and <c>local</c>.</returns>
	internal static bool _IsSystemDatabase(string name)
	{
		return (name is "admin" or "config" or "local");
	}


	/// <summary>Runs a command.</summary>
	/// <param name="connection">Catalog connection.</param>
	/// <param name="database">Database.</param>
	/// <param name="command">Command.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the answer.</returns>
	internal static Task<BsonDocument> _RunAsync(DbConnection connection, string database, BsonDocument command, CancellationToken cancellationToken)
	{
		return ((MongoDbConnection) connection).Client.GetDatabase(database).RunCommandAsync<BsonDocument>(command, cancellationToken: cancellationToken);
	}


	/// <summary>Lists the collections of a database.</summary>
	/// <param name="connection">Catalog connection.</param>
	/// <param name="database">Database.</param>
	/// <param name="name">Name of a collection, NULL for all.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the answers of <c>listCollections</c>, sorted by name.</returns>
	internal static async Task<List<BsonDocument>> _ListCollectionsAsync(DbConnection connection, string database, string? name, CancellationToken cancellationToken)
	{
		ListCollectionsOptions options = new() { Filter = ((name is null) ? new BsonDocument() : new BsonDocument("name", name)) };
		IAsyncCursor<BsonDocument> cursor = await ((MongoDbConnection) connection).Client.GetDatabase(database).ListCollectionsAsync(options, cancellationToken).ConfigureAwait(false);
		return (await cursor.ToListAsync(cancellationToken).ConfigureAwait(false)).OrderBy(m => m.GetValue("name", string.Empty).ToString(), StringComparer.Ordinal).ToList();
	}


	/// <summary>Gets a string from a document.</summary>
	/// <param name="document">Document.</param>
	/// <param name="name">Name of the field.</param>
	/// <returns>Returns the value as text, NULL if it is missing or NULL.</returns>
	internal static string? _String(BsonDocument? document, string name)
	{
		if((document is null) || (!document.TryGetValue(name, out BsonValue v)) || v.IsBsonNull) { return null; }
		return (v.IsString ? v.AsString : v.ToString());
	}


	/// <summary>Gets a number from a document.</summary>
	/// <param name="document">Document.</param>
	/// <param name="name">Name of the field.</param>
	/// <returns>Returns the value, NULL if it is missing or no number.</returns>
	internal static long? _Long(BsonDocument? document, string name)
	{
		if((document is null) || (!document.TryGetValue(name, out BsonValue v)) || (!v.IsNumeric)) { return null; }
		return v.ToInt64();
	}


	/// <summary>Gets a document from a document.</summary>
	/// <param name="document">Document.</param>
	/// <param name="name">Name of the field.</param>
	/// <returns>Returns the document, NULL if it is missing or no document.</returns>
	internal static BsonDocument? _Document(BsonDocument? document, string name)
	{
		if((document is null) || (!document.TryGetValue(name, out BsonValue v)) || (!v.IsBsonDocument)) { return null; }
		return v.AsBsonDocument;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the expression of a database.</summary>
	/// <param name="database">Database.</param>
	/// <returns>Returns <c>db</c> for the default database, otherwise <c>db.getSiblingDB("name")</c>.</returns>
	internal string _GetDatabaseExpression(string database)
	{
		return (string.Equals(database, DefaultDatabase, StringComparison.Ordinal) ? "db" : ("db.getSiblingDB(" + MongoDbLanguage._Quote(database) + ")"));
	}


	/// <summary>Gets the expression of a collection or view.</summary>
	/// <param name="database">Database.</param>
	/// <param name="collection">Collection.</param>
	/// <returns>Returns the expression, for example <c>db.people</c> or <c>db.getCollection("order items")</c>.</returns>
	internal string _GetCollectionExpression(string database, string collection)
	{
		return (_GetDatabaseExpression(database) + _GetCollectionAccess(collection));
	}


	/// <summary>Sets the default database when the catalog connection has been opened.</summary>
	/// <param name="database">Database of the connection.</param>
	internal void _SetDefaultDatabase(string? database)
	{
		if(!string.IsNullOrEmpty(database)) { _DefaultDatabase = database; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the provider.</summary>
	public new MongoDbProvider Provider
	{
		get { return (MongoDbProvider) base.Provider; }
	}


	/// <summary>Gets the default database of the connection, <c>test</c> if the connection names none.</summary>
	public string DefaultDatabase
	{
		get { return _DefaultDatabase; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogBase                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogItem> _CreateItems()
	{
		return [new MongoDbServerItem(this)];
	}


	/// <inheritdoc/>
	/// <remarks>The statements are executed one by one without a transaction: MongoDB refuses most commands that change the
	///          structure in a transaction. The statements before an error stay executed.</remarks>
	protected override async Task _ExecuteScriptAsync(DbConnection connection, IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		foreach(string i in statements)
		{
			await using DbCommand cmd = connection.CreateCommand();
			cmd.CommandText = i;
			await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
		}
	}
}
