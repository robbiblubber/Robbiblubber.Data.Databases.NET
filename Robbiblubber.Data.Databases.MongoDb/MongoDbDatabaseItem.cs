namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;

using Robbiblubber.Localization;



/// <summary>This class represents a database of a MongoDB server.</summary>
/// <remarks><para>A database has folders for its collections, views, time series collections and system collections
///          (<c>system.*</c>), and for its users and roles; the folders of time series and system collections are only shown if
///          there are any. <c>local</c> has no users and roles; <c>$external</c> has its users only.</para>
///          <para>The properties come from <c>dbStats</c>. Databases other than the system databases can be dropped.</para></remarks>
public sealed class MongoDbDatabaseItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Folder of the collections.</summary>
	private readonly CatalogFolder _Collections;

	/// <summary>Folder of the views.</summary>
	private readonly CatalogFolder _Views;

	/// <summary>Folder of the time series collections.</summary>
	private readonly CatalogFolder _TimeSeries;

	/// <summary>Folder of the system collections.</summary>
	private readonly CatalogFolder _System;

	/// <summary>Folder of the users.</summary>
	private readonly CatalogFolder _Users;

	/// <summary>Folder of the roles.</summary>
	private readonly CatalogFolder _Roles;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="name">Name.</param>
	/// <param name="flags">Flags: <see cref="CatalogItemFlag.SYSTEM"/> for system databases, <see cref="CatalogItemFlag.ON_DEMAND"/>
	///                     for databases other than the default database.</param>
	internal MongoDbDatabaseItem(MongoDbCatalog catalog, ICatalogItem parent, string name, CatalogItemFlag flags): base(catalog, parent, name, CatalogKind.Database, true, flags)
	{
		_Collections = new(catalog, this, "mongodb:folder.collections", "Collections", (m, n) => _LoadCollectionsAsync(m, _Content.COLLECTIONS, n), contentKind: MongoDbKinds.Collection);
		_Views = new(catalog, this, "databases:folder.views", "Views", (m, n) => _LoadCollectionsAsync(m, _Content.VIEWS, n), contentKind: MongoDbKinds.View);
		_TimeSeries = new(catalog, this, "mongodb:folder.timeseries", "Time Series", (m, n) => _LoadCollectionsAsync(m, _Content.TIME_SERIES, n), contentKind: MongoDbKinds.TimeSeries);
		_System = new(catalog, this, "mongodb:folder.system", "System Collections", (m, n) => _LoadCollectionsAsync(m, _Content.SYSTEM, n), CatalogItemFlag.SYSTEM);
		_Users = new(catalog, this, "databases:folder.users", "Users", _LoadUsersAsync, contentKind: CatalogKind.User);
		_Roles = new(catalog, this, "databases:folder.roles", "Roles", _LoadRolesAsync, contentKind: CatalogKind.Role);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets which folder a collection belongs to.</summary>
	/// <param name="info">Answer of <c>listCollections</c> for the collection.</param>
	/// <returns>Returns the content.</returns>
	private static _Content _GetContent(BsonDocument info)
	{
		if((MongoDbCatalog._String(info, "name") ?? string.Empty).StartsWith("system.", StringComparison.Ordinal)) { return _Content.SYSTEM; }
		return MongoDbCatalog._String(info, "type") switch
		{
			"view" => _Content.VIEWS,
			"timeseries" => _Content.TIME_SERIES,
			_ => _Content.COLLECTIONS
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the collections of a folder.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="content">Content of the folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the collections, sorted by name.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadCollectionsAsync(CatalogFolder folder, _Content content, CancellationToken cancellationToken)
	{
		List<BsonDocument> infos = await Catalog.UseConnectionAsync((m, n) => MongoDbCatalog._ListCollectionsAsync(m, Name, null, n), cancellationToken).ConfigureAwait(false);
		CatalogItemFlag flags = (Flags & CatalogItemFlag.SYSTEM);
		if(content == _Content.SYSTEM) { flags |= CatalogItemFlag.SYSTEM; }

		return infos.Where(m => _GetContent(m) == content).Select(m => (ICatalogItem) new MongoDbCollectionItem(Catalog, folder, Name, m, flags)).ToList();
	}


	/// <summary>Loads the users.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the users, sorted by name.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadUsersAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<BsonDocument> users = await MongoDbUserDefinition._ReadUsersAsync(Catalog, Name, null, cancellationToken).ConfigureAwait(false);
		return users.Select(m => (ICatalogItem) new MongoDbUserItem(Catalog, folder, Name, m)).ToList();
	}


	/// <summary>Loads the roles.</summary>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the roles of users, then the built-in roles, each sorted by name.</returns>
	private async Task<IReadOnlyList<ICatalogItem>> _LoadRolesAsync(CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<BsonDocument> roles = await MongoDbRoleDefinition._ReadRolesAsync(Catalog, Name, null, false, cancellationToken).ConfigureAwait(false);
		return roles.Select(m => (ICatalogItem) new MongoDbRoleItem(Catalog, folder, Name, m)).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the database is <c>$external</c>, which only holds users of x.509, LDAP and Kerberos.</summary>
	public bool IsExternal
	{
		get { return (Name == MongoDbUserDefinition.EXTERNAL); }
	}


	/// <summary>Gets the catalog.</summary>
	public new MongoDbCatalog Catalog
	{
		get { return (MongoDbCatalog) base.Catalog; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns <c>db</c> for the default database, otherwise <c>db.getSiblingDB("name")</c>.</remarks>
	public override string QualifiedName
	{
		get { return Catalog._GetDatabaseExpression(Name); }
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		base.Invalidate();
		_Collections.Invalidate();
		_Views.Invalidate();
		_TimeSeries.Invalidate();
		_System.Invalidate();
		_Users.Invalidate();
		_Roles.Invalidate();
	}


	/// <inheritdoc/>
	/// <remarks>System databases have no actions; other databases are dropped ("Drop").</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		return _MongoDbActions._ForDatabase(this);
	}


	/// <inheritdoc/>
	/// <remarks>The folders of time series and system collections are only returned if there are any, those of users and roles
	///          for all databases but <c>local</c>. <c>$external</c> only has the folder of its users.</remarks>
	protected override async Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		if(IsExternal) { return [_Users]; }

		List<BsonDocument> infos = await Catalog.UseConnectionAsync((m, n) => MongoDbCatalog._ListCollectionsAsync(m, Name, null, n), cancellationToken).ConfigureAwait(false);
		HashSet<_Content> contents = infos.Select(_GetContent).ToHashSet();

		List<ICatalogItem> rval = [_Collections, _Views];
		if(contents.Contains(_Content.TIME_SERIES)) { rval.Add(_TimeSeries); }
		if(contents.Contains(_Content.SYSTEM)) { rval.Add(_System); }
		if(Name != "local") { rval.AddRange([_Users, _Roles]); }
		return rval;
	}


	/// <inheritdoc/>
	/// <remarks>Returns the statistics of <c>dbStats</c>: collections, views, documents, sizes and indexes; for <c>$external</c>
	///          only the name.</remarks>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		if(IsExternal) { return [new("name", "mongodb:property.name".LookUp("Name"), Name)]; }

		BsonDocument stats = await Catalog.UseConnectionAsync((m, n) => MongoDbCatalog._RunAsync(m, Name, new BsonDocument("dbStats", 1), n), cancellationToken).ConfigureAwait(false);
		List<CatalogProperty> rval = [new("name", "mongodb:property.name".LookUp("Name"), Name)];

		void add(string key, string field, string symbol, string text)
		{
			if(MongoDbCatalog._Long(stats, field) is long v) { rval.Add(new(key, symbol.LookUp(text), v)); }
		}
		add("collections", "collections", "mongodb:property.collections", "Collections");
		add("views", "views", "mongodb:property.views", "Views");
		add("documents", "objects", "mongodb:property.documents", "Documents");
		add("datasize", "dataSize", "mongodb:property.datasize", "Data size (bytes)");
		add("storagesize", "storageSize", "mongodb:property.storagesize", "Storage size (bytes)");
		add("indexes", "indexes", "mongodb:property.indexes", "Indexes");
		add("indexsize", "indexSize", "mongodb:property.indexsize", "Index size (bytes)");
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [enum] _Content                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This enum defines the contents of the folders of a database.</summary>
	private enum _Content
	{
		/// <summary>Collections.</summary>
		COLLECTIONS = 0,

		/// <summary>Views.</summary>
		VIEWS = 1,

		/// <summary>Time series collections.</summary>
		TIME_SERIES = 2,

		/// <summary>System collections.</summary>
		SYSTEM = 3
	}
}
