namespace Robbiblubber.Data.Databases.PostgreSql;

using System.Text;

using Robbiblubber.Localization;



/// <summary>This class represents a role of the PostgreSQL server in the catalog, in the folder "Users" or "Roles" next to the
///          database.</summary>
/// <remarks><para>Roles that can log in are users (<see cref="CatalogKind.User"/>) in the folder "Users", the others groups
///          (<see cref="CatalogKind.Role"/>) in the folder "Roles". A role moves to the other folder when "Can log in" changes.
///          The predefined roles (<c>pg_…</c>) are system items.</para>
///          <para>The definition creates the role without its password, then its memberships and its comment. Roles are dropped
///          and renamed; before a role is dropped, the objects of this database that it owns or has privileges on are listed,
///          because DROP ROLE fails while there are any.</para></remarks>
public sealed class PostgreSqlRoleItem: CatalogItemBase, IRenameableItem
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
	/// <param name="canLogin">Determines if the role can log in.</param>
	/// <param name="flags">Flags.</param>
	/// <param name="properties">Properties.</param>
	internal PostgreSqlRoleItem(PostgreSqlCatalog catalog, ICatalogItem parent, long oid, string name, bool canLogin, CatalogItemFlag flags,
								IReadOnlyList<CatalogProperty> properties): base(catalog, parent, name, (canLogin ? CatalogKind.User : CatalogKind.Role), false, flags)
	{
		Oid = oid;
		CanLogin = canLogin;
		_Properties = properties;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Loads the users or the other roles of the server.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="folder">Folder.</param>
	/// <param name="login">Determines if the roles that can log in (users) are loaded, otherwise the others.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the roles, the predefined roles last.</returns>
	internal static async Task<IReadOnlyList<ICatalogItem>> _LoadAsync(PostgreSqlCatalog catalog, CatalogFolder folder, bool login,
																	  CancellationToken cancellationToken)
	{
		List<object?[]> rows = await catalog._QueryAsync("SELECT r.oid::bigint, r.rolname::text, r.rolcanlogin, r.rolsuper, r.rolcreatedb, r.rolcreaterole, r.rolinherit, r.rolreplication, " +
														 "r.rolbypassrls, r.rolconnlimit, r.rolvaliduntil::text, " +
														 "(SELECT string_agg(quote_ident(g.rolname) || CASE WHEN m.admin_option THEN ' (ADMIN)' ELSE '' END, ', ' ORDER BY g.rolname) " +
														 "FROM pg_auth_members m JOIN pg_roles g ON g.oid = m.roleid WHERE m.member = r.oid), " +
														 "(SELECT string_agg(quote_ident(u.rolname), ', ' ORDER BY u.rolname) FROM pg_auth_members m JOIN pg_roles u ON u.oid = m.member " +
														 "WHERE m.roleid = r.oid), shobj_description(r.oid, 'pg_authid'), r.rolname = current_user " +
														 "FROM pg_roles r WHERE r.rolcanlogin = @l ORDER BY r.rolname ~ '^pg_', r.rolname", cancellationToken,
														 ("l", login)).ConfigureAwait(false);
		List<ICatalogItem> rval = new();
		foreach(object?[] i in rows)
		{
			string name = PostgreSqlCatalog._String(i[1])!;
			long limit = PostgreSqlCatalog._Long(i[9]);
			CatalogItemFlag flags = (name.StartsWith("pg_", StringComparison.Ordinal) ? CatalogItemFlag.SYSTEM : CatalogItemFlag.NONE);

			rval.Add(new PostgreSqlRoleItem(catalog, folder, PostgreSqlCatalog._Long(i[0]), name, PostgreSqlCatalog._Bool(i[2]), flags,
											[_PostgreSqlObjects._Property("canlogin", "Can log in", PostgreSqlCatalog._Bool(i[2])),
											 _PostgreSqlObjects._Property("superuser", "Superuser", PostgreSqlCatalog._Bool(i[3])),
											 _PostgreSqlObjects._Property("createdb", "Can create databases", PostgreSqlCatalog._Bool(i[4])),
											 _PostgreSqlObjects._Property("createrole", "Can create roles", PostgreSqlCatalog._Bool(i[5])),
											 _PostgreSqlObjects._Property("inherit", "Inherits privileges", PostgreSqlCatalog._Bool(i[6])),
											 _PostgreSqlObjects._Property("replication", "Replication", PostgreSqlCatalog._Bool(i[7])),
											 _PostgreSqlObjects._Property("bypassrls", "Bypasses row level security", PostgreSqlCatalog._Bool(i[8])),
											 _PostgreSqlObjects._Property("connectionlimit", "Connection limit", ((limit < 0) ? null : limit)),
											 _PostgreSqlObjects._Property("validuntil", "Password valid until", PostgreSqlCatalog._String(i[10])),
											 _PostgreSqlObjects._Property("memberof", "Member of", PostgreSqlCatalog._String(i[11])),
											 _PostgreSqlObjects._Property("members", "Members", PostgreSqlCatalog._String(i[12])),
											 _PostgreSqlObjects._Property("currentuser", "Current user", PostgreSqlCatalog._Bool(i[14])),
											 _PostgreSqlObjects._Property("comment", "Comment", PostgreSqlCatalog._String(i[13]))]));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the notice before the role is dropped: the objects of this database that depend on the role.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the notice, NULL if no objects of this database depend on the role.</returns>
	private async Task<string?> _GetDropNoticeAsync(CancellationToken cancellationToken)
	{
		List<object?[]> rows = await ((PostgreSqlCatalog) Catalog)._QueryAsync("SELECT DISTINCT pg_describe_object(d.classid, d.objid, d.objsubid), d.deptype::text FROM pg_shdepend d " +
																			  "WHERE d.refclassid = 'pg_authid'::regclass AND d.refobjid = @o::oid AND d.deptype IN ('o', 'a', 'i') " +
																			  "AND d.dbid IN (0, (SELECT oid FROM pg_database WHERE datname = current_database())) ORDER BY 2 DESC, 1",
																			  cancellationToken, ("o", Oid)).ConfigureAwait(false);
		if(rows.Count == 0) { return null; }

		StringBuilder rval = new("postgresql:notice.role".LookUp("The role owns or has privileges on these objects of the database; DROP ROLE fails until they are dropped or given to another role (REASSIGN OWNED, DROP OWNED):"));
		rval.Append('\n');
		foreach(object?[] i in rows.Take(25))
		{
			rval.Append("\n• ").Append(PostgreSqlCatalog._String(i[0]));
			if(PostgreSqlCatalog._String(i[1]) == "o") { rval.Append(" (").Append("postgresql:notice.role.owner".LookUp("owner")).Append(')'); }
		}
		if(rows.Count > 25) { rval.Append("\n… ").Append("postgresql:notice.more".LookUp("and $n more", ("n", (rows.Count - 25).ToString()))); }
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


	/// <summary>Gets if the role can log in.</summary>
	public bool CanLogin
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the definition of the role for the role editor.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the definition, NULL if the role no longer exists.</returns>
	public Task<PostgreSqlRoleDefinition?> GetRoleDefinitionAsync(CancellationToken cancellationToken = default)
	{
		return PostgreSqlRoleDefinition.LoadAsync(Catalog, Name, cancellationToken);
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
	/// <remarks>Without the password, which cannot be read.</remarks>
	protected override async Task<string?> _LoadDefinitionAsync(CancellationToken cancellationToken)
	{
		PostgreSqlRoleDefinition? definition = await GetRoleDefinitionAsync(cancellationToken).ConfigureAwait(false);
		if(definition is null) { return null; }

		return definition.GetScript();
	}


	/// <inheritdoc/>
	protected override Task<IReadOnlyList<CatalogProperty>> _LoadPropertiesAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(_Properties);
	}


	/// <inheritdoc/>
	/// <remarks>Predefined roles have no actions.</remarks>
	protected override IReadOnlyList<ICatalogAction> _CreateActions()
	{
		if(Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return []; }

		return [new CatalogSqlAction("drop", "databases:action.drop", "Drop", (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_PARENT),
									 m => "DROP ROLE " + m.QualifiedName, (m, n) => _GetDropNoticeAsync(n))];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IRenameableItem                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Predefined roles cannot be renamed.</remarks>
	public bool CanRename
	{
		get { return !Flags.HasFlag(CatalogItemFlag.SYSTEM); }
	}


	/// <inheritdoc/>
	public ValueTask<IReadOnlyList<string>> GetRenameStatementsAsync(string name, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_PostgreSqlActions._GetRenameStatements(this, name, m => "ALTER ROLE " + QualifiedName + " RENAME TO " + m));
	}


	/// <inheritdoc/>
	public ValueTask RenameAsync(string name, CancellationToken cancellationToken = default)
	{
		return _PostgreSqlActions._RenameAsync(this, name, cancellationToken);
	}
}
