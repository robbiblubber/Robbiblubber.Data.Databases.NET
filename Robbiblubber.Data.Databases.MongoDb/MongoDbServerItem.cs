namespace Robbiblubber.Data.Databases.MongoDb;

using MongoDB.Bson;
using MongoDB.Driver;

using Robbiblubber.Data.MongoDb;
using Robbiblubber.Localization;



/// <summary>This class implements the root item of a MongoDB catalog: the server or cluster of the connection.</summary>
/// <remarks><para>It is named after the server setting or the connection. Its properties come from <c>buildInfo</c>,
///          <c>hello</c> and <c>connectionStatus</c>, which every user can run.</para>
///          <para>Its children are the databases the user may access (<c>listDatabases</c> with
///          <c>authorizedDatabases</c>), sorted by name; the default database of the connection is added if it does not exist
///          yet. <c>admin</c>, <c>config</c> and <c>local</c> are system databases.</para>
///          <para><c>$external</c>, which holds the users of x.509, LDAP and Kerberos, is not listed by <c>listDatabases</c>; it
///          is added as a system database with its users only if the user may read them (<c>usersInfo</c>).</para></remarks>
public sealed class MongoDbServerItem: CatalogItemBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	internal MongoDbServerItem(MongoDbCatalog catalog): base(catalog, null, _GetName(catalog.Provider), CatalogKind.Server, true)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the name of the server.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the server setting, if the provider has no enhanced connection string; otherwise the name of the
	///          connection.</returns>
	private static string _GetName(MongoDbProvider provider)
	{
		if(string.IsNullOrWhiteSpace(provider.EnhancedConnectionString) && (provider.Server.Trim().Length > 0)) { return provider.Server.Trim(); }
		return provider.Name;
	}


	/// <summary>Gets the topology of a server from the answer of <c>hello</c>.</summary>
	/// <param name="hello">Answer of <c>hello</c>.</param>
	/// <returns>Returns the topology.</returns>
	internal static string _GetTopology(BsonDocument hello)
	{
		if(hello.TryGetValue("msg", out BsonValue msg) && (msg.ToString() == "isdbgrid")) { return "mongodb:topology.sharded".LookUp("Sharded cluster"); }
		if(hello.TryGetValue("setName", out BsonValue set))
		{
			return "mongodb:topology.replicaset".LookUp("Replica set $name", ("name", set.ToString()!));
		}
		return "mongodb:topology.standalone".LookUp("Standalone");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public new MongoDbCatalog Catalog
	{
		get { return (MongoDbCatalog) base.Catalog; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The server is not part of qualified names.</remarks>
	public override string QualifiedName
	{
		get { return string.Empty; }
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<ICatalogItem>> _LoadChildrenAsync(CancellationToken cancellationToken)
	{
		return await Catalog.UseConnectionAsync<IReadOnlyList<ICatalogItem>>(async (m, n) =>
		{
			MongoDbConnection cn = (MongoDbConnection) m;
			Catalog._SetDefaultDatabase(cn.Database);

			ListDatabasesOptions options = new() { AuthorizedDatabases = true, NameOnly = true };
			IAsyncCursor<BsonDocument> cursor = await cn.Client.ListDatabasesAsync(options, n).ConfigureAwait(false);
			SortedSet<string> names = new(StringComparer.Ordinal);
			foreach(BsonDocument i in await cursor.ToListAsync(n).ConfigureAwait(false))
			{
				if(MongoDbCatalog._String(i, "name") is string name) { names.Add(name); }
			}
			names.Add(Catalog.DefaultDatabase);
			try
			{
				await MongoDbCatalog._RunAsync(m, MongoDbUserDefinition.EXTERNAL, new BsonDocument("usersInfo", 1), n).ConfigureAwait(false);
				names.Add(MongoDbUserDefinition.EXTERNAL);
			}
			catch(MongoCommandException) {}

			List<ICatalogItem> rval = [];
			foreach(string i in names)
			{
				CatalogItemFlag flags = ((MongoDbCatalog._IsSystemDatabase(i) || (i == MongoDbUserDefinition.EXTERNAL)) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE);
				flags |= (string.Equals(i, Catalog.DefaultDatabase, StringComparison.Ordinal) ? CatalogItemFlag.CURRENT : CatalogItemFlag.ON_DEMAND);
				rval.Add(new MongoDbDatabaseItem(Catalog, this, i, flags));
			}
			return rval;
		}, cancellationToken).ConfigureAwait(false);
	}


	/// <inheritdoc/>
	protected override async Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return await Catalog.UseConnectionAsync(async (m, n) =>
		{
			List<CatalogProperty> rval = [];
			MongoDbConnection cn = (MongoDbConnection) m;
			IMongoDatabase admin = cn.Client.GetDatabase("admin");

			void add(string key, string symbol, string label, string? value)
			{
				if(!string.IsNullOrEmpty(value)) { rval.Add(new(key, symbol.LookUp(label), value)); }
			}
			static string? text(BsonDocument doc, string name)
			{
				return ((doc.TryGetValue(name, out BsonValue v) && (!v.IsBsonNull)) ? v.ToString() : null);
			}

			BsonDocument build = await admin.RunCommandAsync<BsonDocument>(new BsonDocument("buildInfo", 1), cancellationToken: n).ConfigureAwait(false);
			BsonDocument hello = await admin.RunCommandAsync<BsonDocument>(new BsonDocument("hello", 1), cancellationToken: n).ConfigureAwait(false);
			BsonDocument status = await admin.RunCommandAsync<BsonDocument>(new BsonDocument("connectionStatus", 1), cancellationToken: n).ConfigureAwait(false);

			string? edition = null;
			if(build.TryGetValue("modules", out BsonValue modules) && modules.IsBsonArray && modules.AsBsonArray.Any(m => (m.ToString() == "enterprise")))
			{
				edition = "Enterprise";
			}
			add("version", "mongodb:property.version", "Version", text(build, "version") + ((edition is null) ? string.Empty : (" " + edition)));
			add("topology", "mongodb:property.topology", "Topology", _GetTopology(hello));
			add("host", "mongodb:property.host", "Host", text(hello, "me") ?? text(hello, "primary") ?? cn.DataSource);
			if(hello.TryGetValue("hosts", out BsonValue hosts) && hosts.IsBsonArray)
			{
				add("members", "mongodb:property.members", "Members", string.Join(", ", hosts.AsBsonArray.Select(x => x.ToString())));
			}
			add("primary", "mongodb:property.primary", "Primary", text(hello, "primary"));
			add("database", "mongodb:property.database", "Database", cn.Database);

			if(status.TryGetValue("authInfo", out BsonValue info) && info.IsBsonDocument && info.AsBsonDocument.TryGetValue("authenticatedUsers", out BsonValue users) &&
			   users.IsBsonArray && (users.AsBsonArray.Count > 0))
			{
				add("user", "mongodb:property.user", "User", string.Join(", ", users.AsBsonArray.OfType<BsonDocument>().Select(x => text(x, "user") + "@" + text(x, "db"))));
			}
			if(build.TryGetValue("storageEngines", out BsonValue engines) && engines.IsBsonArray)
			{
				add("engines", "mongodb:property.engines", "Storage engines", string.Join(", ", engines.AsBsonArray.Select(x => x.ToString())));
			}
			add("transactions", "mongodb:property.transactions", "Transactions",
				(cn.SupportsTransactions ? "mongodb:property.yes".LookUp("Yes") : "mongodb:property.no".LookUp("No (standalone server)")));
			return rval;
		}, cancellationToken).ConfigureAwait(false);
	}
}
