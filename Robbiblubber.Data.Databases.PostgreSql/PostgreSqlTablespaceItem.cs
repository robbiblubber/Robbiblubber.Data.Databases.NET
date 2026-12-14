namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Text;

using Robbiblubber.Localization;



/// <summary>This class represents a tablespace of the PostgreSQL server in the catalog, in the folder "Tablespaces" at the root of
///          the catalog.</summary>
/// <remarks><para><c>pg_default</c> and <c>pg_global</c> are system items. Tablespaces are dropped and renamed; this is not
///          possible for the system items.</para>
///          <para><c>DROP TABLESPACE</c> fails while the tablespace holds objects of any database or is the default tablespace of a
///          database; the confirmation lists the databases and the number of objects of the database of the connection. Objects
///          of other databases cannot be seen from the connection.</para></remarks>
public sealed class PostgreSqlTablespaceItem: CatalogItemBase, IRenameableItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Properties.</summary>
	private readonly IReadOnlyList<CatalogProperty> _Properties;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="parent">Parent item.</param>
	/// <param name="oid">Object identifier.</param>
	/// <param name="name">Name.</param>
	/// <param name="properties">Properties.</param>
	internal PostgreSqlTablespaceItem(PostgreSqlCatalog catalog, ICatalogItem parent, long oid, string name, IReadOnlyList<CatalogProperty> properties):
			 base(catalog, parent, name, PostgreSqlKinds.Tablespace, false, ((name is "pg_default" or "pg_global") ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE))
	{
		Oid = oid;
		_Properties = properties;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the tablespaces of the server.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the tablespaces, sorted by name.</returns>
	/// <remarks>The size is only read for tablespaces the user may create objects in and for the default tablespace of the
	///          database; PostgreSQL refuses it for the others.</remarks>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadAsync(PostgreSqlCatalog catalog, CatalogFolder folder, CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT t.oid::bigint, t.spcname::text, pg_get_userbyid(t.spcowner)::text, pg_tablespace_location(t.oid), " +
														 "CASE WHEN has_tablespace_privilege(t.oid, 'CREATE') OR t.oid = (SELECT d.dattablespace FROM pg_database d " +
														 "WHERE d.datname = current_database()) THEN pg_tablespace_size(t.oid) END, t.spcoptions, " +
														 "shobj_description(t.oid, 'pg_tablespace'), " +
														 "(SELECT count(*) FROM pg_database d WHERE d.dattablespace = t.oid) " +
														 "FROM pg_tablespace t ORDER BY t.spcname", cancellationToken).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			IReadOnlyList<string> options = PostgreSqlCatalog._Strings(i[5]);
			string? location = PostgreSqlCatalog._String(i[3]);
			rval.Add(new PostgreSqlTablespaceItem(catalog, folder, PostgreSqlCatalog._Long(i[0]), PostgreSqlCatalog._String(i[1])!,
												  [_PostgreSqlObjects._Property("owner", "Owner", PostgreSqlCatalog._String(i[2])),
												   _PostgreSqlObjects._Property("location", "Directory", (string.IsNullOrEmpty(location) ? null : location)),
												   _PostgreSqlObjects._CommonProperty("size", "Size (bytes)", ((i[4] is null) ? null : PostgreSqlCatalog._Long(i[4]))),
												   _PostgreSqlObjects._Property("options", "Options", ((options.Count == 0) ? null : string.Join(", ", options))),
												   _PostgreSqlObjects._Property("databasecount", "Databases", PostgreSqlCatalog._Long(i[7])),
												   _PostgreSqlObjects._Property("comment", "Comment", PostgreSqlCatalog._String(i[6]))]));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the notice before the tablespace is dropped: the databases and objects that use it.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the notice, NULL if neither a database nor an object of the database of the connection uses it.</returns>
	private async Task<string?> _GetDropNoticeAsync(CancellationToken cancellationToken)
	{
		object?[] row = (await ((PostgreSqlCatalog) Catalog)._QueryAsync("SELECT (SELECT string_agg(d.datname::text, ', ' ORDER BY d.datname) FROM pg_database d " +
																		 "WHERE d.dattablespace = @o::oid), (SELECT count(*) FROM pg_class c WHERE c.reltablespace = @o::oid)",
																		 cancellationToken, ("o", Oid)).ConfigureAwait(false))[0];
		string? databases = PostgreSqlCatalog._String(row[0]);
		long objects = PostgreSqlCatalog._Long(row[1]);
		if((databases is null) && (objects == 0)) { return null; }

		StringBuilder rval = new();
		if(databases is not null)
		{
			rval.Append("postgresql:notice.tablespace.databases".LookUp("It is the default tablespace of these databases: $names.", ("names", databases)));
		}
		if(objects > 0)
		{
			if(rval.Length > 0) { rval.Append('\n'); }
			rval.Append("postgresql:notice.tablespace.objects".LookUp("Tables and indexes of this database in it: $n.", ("n", objects.ToString())));
		}
		rval.Append('\n').Append("postgresql:notice.tablespace".LookUp("DROP TABLESPACE fails while the tablespace is used."));
		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the object identifier.</summary>
	public long Oid
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of the tablespace for the tablespace editor.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the tablespace no longer exists.</returns>
	public Task<PostgreSqlTablespaceDefinition?> GetTablespaceDefinitionAsync(CancellationToken cancellationToken = default)
	{
		return PostgreSqlTablespaceDefinition.LoadAsync(Catalog, Name, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogItemBase                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string QualifiedName
	{
		get { return PostgreSqlCatalog._Quote(Name); }
	}


	/// <inheritdoc/>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		return (await GetTablespaceDefinitionAsync(cancellationToken).ConfigureAwait(false))?.GetScript();
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(_Properties);
	}


	/// <inheritdoc/>
	/// <remarks>The system items have no actions.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT),
									 m => "DROP TABLESPACE " + m.QualifiedName, (m, n) => _GetDropNoticeAsync(n))];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>The system items cannot be renamed.</remarks>
	public bool CanRename
	{
		get { return !Flags.HasFlag(CatalogItemFlag.SYSTEM); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_PostgreSqlActions._GetRenameStatements(this, name, m => "ALTER TABLESPACE " + QualifiedName + " RENAME TO " + m));
	}


	/// <inheritdoc/>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		return _PostgreSqlActions._RenameAsync(this, name, cancellationToken);
	}
}
