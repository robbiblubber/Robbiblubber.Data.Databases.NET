namespace Robbiblubber.Data.Databases.MongoDb;

using System.Globalization;
using System.Text;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class creates the actions of the catalog items of MongoDB.</summary>
/// <remarks><para>The actions are shell statements that are executed on the catalog connection, for example <c>db.people.drop()</c>.
///          System databases and system collections have no actions.</para>
///          <para>The confirmation of dropping a collection lists the views on it, which fail afterwards; the confirmation of
///          dropping a database lists how many collections and views are dropped with it.</para>
///          <para>"Validate" fails if the server finds the collection invalid; the errors of the validation are the message.
///          "Compact" is offered for collections only and asks for confirmation, since it can take a while; it runs with
///          <c>force: true</c>, which the primary of a replica set requires.</para></remarks>
internal static class _MongoDbActions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Maximum number of objects that a notice lists.</summary>
	private const int _MAX_LISTED = 25;

	/// <summary>Options of "Drop".</summary>
	private const CatalogActionOption _DROP_OPTIONS = (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the action "Drop".</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="notice">Function that reads the notice, NULL for none.</param>
	/// <returns>Returns the action.</returns>
	private static CatalogSqlAction _Drop(string statement, Func<ICatalogItem, CancellationToken, Task<string?>>? notice = null)
	{
		return new CatalogSqlAction("drop", "databases:action.drop", "Drop", _DROP_OPTIONS, m => statement, notice);
	}


	/// <summary>Reads the notice of dropping a database.</summary>
	/// <param name="database">Database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the notice with the numbers of the collections and views, without system collections.</returns>
	private static async Task<string?> _GetDatabaseNoticeAsync(MongoDbDatabaseItem database, CancellationToken cancellationToken)
	{
		List<BsonDocument> list = await database.Catalog.UseConnectionAsync((m, n) => MongoDbCatalog._ListCollectionsAsync(m, database.Name, null, n), cancellationToken).ConfigureAwait(false);
		list = list.Where(m => !(MongoDbCatalog._String(m, "name") ?? string.Empty).StartsWith("system.", StringComparison.Ordinal)).ToList();
		int views = list.Count(m => MongoDbCatalog._String(m, "type") == "view");

		StringBuilder rval = new("mongodb:notice.database".LookUp("Everything in it is dropped with it: $collections collections and $views views.",
																   ("collections", (list.Count - views).ToString("N0", CultureInfo.CurrentCulture)),
																   ("views", views.ToString("N0", CultureInfo.CurrentCulture))));
		if(database.Name == database.Catalog.DefaultDatabase) { rval.Append("\n\n").Append("mongodb:notice.defaultdatabase".LookUp("It is the default database of the connection.")); }
		return rval.ToString();
	}


	/// <summary>Reads the notice of dropping a collection or view.</summary>
	/// <param name="collection">Collection or view.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the notice with the views on it, NULL if there are none.</returns>
	private static async Task<string?> _GetCollectionNoticeAsync(MongoDbCollectionItem collection, CancellationToken cancellationToken)
	{
		List<BsonDocument> list = await collection.Catalog.UseConnectionAsync((m, n) => MongoDbCatalog._ListCollectionsAsync(m, collection.Database, null, n), cancellationToken).ConfigureAwait(false);
		List<string> views = list.Where(m => (MongoDbCatalog._String(m, "type") == "view") &&
											 (MongoDbCatalog._String(MongoDbCatalog._Document(m, "options"), "viewOn") == collection.Name))
								 .Select(m => MongoDbCatalog._String(m, "name") ?? string.Empty).ToList();
		if(views.Count == 0) { return null; }

		StringBuilder rval = new("mongodb:notice.views".LookUp("The following views are based on it and fail afterwards:"));
		rval.Append('\n');
		foreach(string i in views.Take(_MAX_LISTED)) { rval.Append("\n• ").Append(i); }
		if(views.Count > _MAX_LISTED)
		{
			rval.Append("\n… ").Append("mongodb:notice.more".LookUp("and $n more", ("n", (views.Count - _MAX_LISTED).ToString(CultureInfo.CurrentCulture))));
		}
		return rval.ToString();
	}


	/// <summary>Gets the notice of dropping a user.</summary>
	/// <param name="user">User.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a notice if the user is the user of the connection, otherwise NULL.</returns>
	private static async Task<string?> _GetUserNoticeAsync(MongoDbUserItem user, CancellationToken cancellationToken)
	{
		BsonDocument status = await user.Catalog.UseConnectionAsync((m, n) => MongoDbCatalog._RunAsync(m, "admin", new BsonDocument("connectionStatus", 1), n), cancellationToken).ConfigureAwait(false);
		BsonArray users = ((MongoDbCatalog._Document(status, "authInfo")?.TryGetValue("authenticatedUsers", out BsonValue v) == true) && v.IsBsonArray) ? v.AsBsonArray : [];
		if(!users.OfType<BsonDocument>().Any(m => (MongoDbCatalog._String(m, "user") == user.Name) && (MongoDbCatalog._String(m, "db") == user.Database))) { return null; }

		return "mongodb:notice.currentuser".LookUp("It is the user of the connection; signing in with it fails afterwards.");
	}


	/// <summary>Gets the notice of dropping a role: the users and roles of its database that hold it.</summary>
	/// <param name="role">Role.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the notice, NULL if no user or role of the database holds the role.</returns>
	private static async Task<string?> _GetRoleNoticeAsync(MongoDbRoleItem role, CancellationToken cancellationToken)
	{
		MongoDbRoleReference r = new(role.Name, role.Database);
		List<string> holders = [];
		foreach(BsonDocument i in await MongoDbUserDefinition._ReadUsersAsync(role.Catalog, role.Database, null, cancellationToken).ConfigureAwait(false))
		{
			if(MongoDbRoleReference._Read(i).Contains(r)) { holders.Add(MongoDbCatalog._String(i, "user") ?? string.Empty); }
		}
		foreach(BsonDocument i in await MongoDbRoleDefinition._ReadRolesAsync(role.Catalog, role.Database, null, false, cancellationToken).ConfigureAwait(false))
		{
			if(MongoDbRoleReference._Read(i).Contains(r)) { holders.Add(MongoDbCatalog._String(i, "role") ?? string.Empty); }
		}
		if(holders.Count == 0) { return null; }

		StringBuilder rval = new("mongodb:notice.role".LookUp("The following users and roles of the database lose it:"));
		rval.Append('\n');
		foreach(string i in holders.Take(_MAX_LISTED)) { rval.Append("\n• ").Append(i); }
		if(holders.Count > _MAX_LISTED)
		{
			rval.Append("\n… ").Append("mongodb:notice.more".LookUp("and $n more", ("n", (holders.Count - _MAX_LISTED).ToString(CultureInfo.CurrentCulture))));
		}
		return rval.ToString();
	}


	/// <summary>Checks the answer of <c>validate</c>.</summary>
	/// <param name="answer">Answer.</param>
	/// <returns>Returns the errors, NULL if the collection is valid.</returns>
	private static string? _CheckValidation(BsonDocument answer)
	{
		if(answer.TryGetValue("valid", out BsonValue valid) && valid.ToBoolean()) { return null; }

		List<string> errors = [];
		if(answer.TryGetValue("errors", out BsonValue e) && e.IsBsonArray) { errors.AddRange(e.AsBsonArray.Select(m => (m.IsString ? m.AsString : (m.ToString() ?? string.Empty)))); }
		if(errors.Count == 0) { errors.Add("mongodb:error.invalid".LookUp("The collection is not valid.")); }
		return string.Join("\n", errors);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the actions of a database.</summary>
	/// <param name="database">Database.</param>
	/// <returns>Returns "Drop" for databases other than the system databases, otherwise no actions.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForDatabase(MongoDbDatabaseItem database)
	{
		if(database.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }
		return [_Drop(database.QualifiedName + ".dropDatabase()", (m, n) => _GetDatabaseNoticeAsync(database, n))];
	}


	/// <summary>Creates the actions of a collection, time series collection or view.</summary>
	/// <param name="collection">Collection.</param>
	/// <returns>Returns "Drop" for views; "Drop", "Delete All Documents", "Validate" and, for collections, "Compact" for
	///          collections; no actions for system collections.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForCollection(MongoDbCollectionItem collection)
	{
		if(collection.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		string qn = collection.QualifiedName, db = collection.Catalog._GetDatabaseExpression(collection.Database);
		List<ICatalogAction> rval = [_Drop(qn + ".drop()", (m, n) => _GetCollectionNoticeAsync(collection, n))];
		if(collection.IsView) { return rval; }

		rval.Add(new CatalogSqlAction("deleteall", "mongodb:action.deleteall", "Delete All Documents",
									  (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_ITEM), m => qn + ".deleteMany({})"));
		rval.Add(new _MongoDbCommandAction("validate", "mongodb:action.validate", "Validate", CatalogActionOption.NONE, qn + ".validate()",
										   collection.Database, new BsonDocument("validate", collection.Name), _CheckValidation));
		if(collection.Kind == MongoDbKinds.Collection)
		{
			rval.Add(new CatalogSqlAction("compact", "mongodb:action.compact", "Compact", (CatalogActionOption.CONFIRM | CatalogActionOption.REFRESH_ITEM),
										  m => db + ".runCommand(" + _MongoDbShellWriter.Write(new BsonDocument { { "compact", collection.Name }, { "force", true } }) + ")",
										  (m, n) => Task.FromResult<string?>("mongodb:action.compact.notice".LookUp("The collection is rewritten, on the primary of a replica set too (force); this can take a while for large collections and slows down other operations."))));
		}
		return rval;
	}


	/// <summary>Gets the actions of a user.</summary>
	/// <param name="user">User.</param>
	/// <returns>Returns the actions: Drop (<c>dropUser</c>).</returns>
	internal static IReadOnlyList<ICatalogAction> _ForUser(MongoDbUserItem user)
	{
		string statement = _MongoDbDefinitions._Database(user.Database) + ".dropUser(" + MongoDbLanguage._Quote(user.Name) + ")";
		return [_Drop(statement, (m, n) => _GetUserNoticeAsync(user, n))];
	}


	/// <summary>Gets the actions of a role.</summary>
	/// <param name="role">Role.</param>
	/// <returns>Returns the actions: Drop (<c>dropRole</c>) for roles of users, none for built-in roles.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForRole(MongoDbRoleItem role)
	{
		if(role.IsBuiltin) { return []; }

		string statement = _MongoDbDefinitions._Database(role.Database) + ".dropRole(" + MongoDbLanguage._Quote(role.Name) + ")";
		return [_Drop(statement, (m, n) => _GetRoleNoticeAsync(role, n))];
	}


	/// <summary>Creates the actions of an index.</summary>
	/// <param name="index">Index.</param>
	/// <returns>Returns "Drop" and "Hide" or "Unhide", no actions for <c>_id_</c> and indexes of system collections.</returns>
	internal static IReadOnlyList<ICatalogAction> _ForIndex(MongoDbIndexItem index)
	{
		if(index.IsIdIndex || index.Collection.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		string qn = index.Collection.QualifiedName, name = MongoDbLanguage._Quote(index.Name);
		return
		[
			_Drop(qn + ".dropIndex(" + name + ")"),
			(index.IsHidden ? new CatalogSqlAction("unhide", "mongodb:action.unhide", "Unhide", CatalogActionOption.REFRESH_PARENT, m => qn + ".unhideIndex(" + name + ")")
							: new CatalogSqlAction("hide", "mongodb:action.hide", "Hide", CatalogActionOption.REFRESH_PARENT, m => qn + ".hideIndex(" + name + ")"))
		];
	}
}
