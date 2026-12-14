namespace Robbiblubber.Data.Databases.MySqlBase;

using Robbiblubber.Localization;



/// <summary>This class implements the grant wizard of the servers of the MySQL family: it grants or revokes the same privileges on
///          many objects of a database to or from many accounts at once.</summary>
/// <remarks><para>The objects are the tables, views, sequences (MariaDB), functions and procedures of the database. The privileges
///          are chosen per object type, so that tables can get SELECT and functions EXECUTE in one go.</para>
///          <para>GRANT names one object and all accounts, for example <c>GRANT SELECT, INSERT ON `sales`.`orders` TO `app`@`%`,
///          `audit`@`%`</c>. The servers refuse to revoke a privilege that has not been granted, so REVOKE only names the privileges
///          the wizard has read for the account and object (<see cref="ReloadAsync"/>); the grant option is revoked from the
///          accounts that have it.</para></remarks>
public sealed class MySqlBaseGrantWizard
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Object types in the order of the statements.</summary>
	private static readonly string[] _ObjectTypes = [MySqlBasePrivileges.TABLE, MySqlBasePrivileges.FUNCTION, MySqlBasePrivileges.PROCEDURE];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly MySqlBaseCatalog _Catalog;

	/// <summary>Grants on the objects by object (<see cref="MySqlBaseGrantObject.SqlName"/>) and account.</summary>
	private Dictionary<(string SqlName, string Account), MySqlBaseGrant> _Grants = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Database.</param>
	/// <param name="objects">Objects.</param>
	/// <param name="accounts">Accounts.</param>
	private MySqlBaseGrantWizard(MySqlBaseCatalog catalog, string database, IReadOnlyList<MySqlBaseGrantObject> objects, IReadOnlyList<string> accounts)
	{
		_Catalog = catalog;
		Database = database;
		Objects = objects;
		Accounts = accounts;

		IReadOnlyList<string> routine = MySqlBasePrivileges._GetRoutinePrivileges();
		Available = new Dictionary<string, IReadOnlyList<string>>
		{
			[MySqlBasePrivileges.TABLE] = MySqlBasePrivileges._GetTablePrivileges(catalog),
			[MySqlBasePrivileges.FUNCTION] = routine,
			[MySqlBasePrivileges.PROCEDURE] = routine
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the objects of a database, the accounts of the server and their privileges on the objects.</summary>
	/// <param name="catalog">Catalog.</param>
	/// <param name="database">Name of the database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the wizard: the tables, views and sequences by name, then the functions and procedures by name; the roles,
	///          then the users, without the system accounts.</returns>
	public static async Task<MySqlBaseGrantWizard> LoadAsync(MySqlBaseCatalog catalog, string database, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(catalog);
		ArgumentNullException.ThrowIfNull(database);

		List<MySqlBaseGrantObject> objects = [];
		foreach(object?[] i in await catalog._QueryAsync("SELECT TABLE_NAME, TABLE_TYPE FROM information_schema.TABLES WHERE TABLE_SCHEMA = @d ORDER BY TABLE_NAME",
														 cancellationToken, ("d", database)).ConfigureAwait(false))
		{
			objects.Add(new(MySqlBasePrivileges.TABLE, MySqlBaseTableItem._GetKind(MySqlBaseCatalog._String(i[1]) ?? string.Empty), database, MySqlBaseCatalog._String(i[0])!));
		}
		foreach(object?[] i in await catalog._QueryAsync("SELECT ROUTINE_NAME, ROUTINE_TYPE FROM information_schema.ROUTINES WHERE ROUTINE_SCHEMA = @d AND ROUTINE_TYPE IN ('FUNCTION', 'PROCEDURE') " +
														 "ORDER BY ROUTINE_TYPE, ROUTINE_NAME", cancellationToken, ("d", database)).ConfigureAwait(false))
		{
			bool function = (MySqlBaseCatalog._String(i[1]) == "FUNCTION");
			objects.Add(new((function ? MySqlBasePrivileges.FUNCTION : MySqlBasePrivileges.PROCEDURE), (function ? CatalogKind.Function : CatalogKind.Procedure), database, MySqlBaseCatalog._String(i[0])!));
		}

		List<string> accounts = [.. await MySqlBaseAccountDefinition.GetAccountsAsync(catalog, true, cancellationToken).ConfigureAwait(false),
								 .. await MySqlBaseAccountDefinition.GetAccountsAsync(catalog, false, cancellationToken).ConfigureAwait(false)];

		MySqlBaseGrantWizard rval = new(catalog, database, objects, accounts);
		await rval.ReloadAsync(cancellationToken).ConfigureAwait(false);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the chosen privileges of an object type in the order of <see cref="Available"/>.</summary>
	/// <param name="privileges">Chosen privileges by object type.</param>
	/// <param name="objectType">Object type.</param>
	/// <returns>Returns the privileges, empty if none have been chosen.</returns>
	private List<string> _Chosen(IReadOnlyDictionary<string, IReadOnlyCollection<string>> privileges, string objectType)
	{
		if(!privileges.TryGetValue(objectType, out IReadOnlyCollection<string>? chosen)) { return []; }

		HashSet<string> set = new(chosen, StringComparer.OrdinalIgnoreCase);
		return Available[objectType].Where(set.Contains).ToList();
	}


	/// <summary>Creates the statements.</summary>
	/// <param name="objects">Chosen objects.</param>
	/// <param name="accounts">Chosen accounts.</param>
	/// <param name="privileges">Chosen privileges by object type.</param>
	/// <param name="revoke">Determines if the privileges are revoked.</param>
	/// <param name="grantOption">Determines if the privileges are granted with the grant option, or if only the grant option is
	///                           revoked.</param>
	/// <returns>Returns the statements.</returns>
	private List<string> _Build(List<MySqlBaseGrantObject> objects, List<string> accounts, IReadOnlyDictionary<string, IReadOnlyCollection<string>> privileges, bool revoke, bool grantOption)
	{
		List<string> rval = [];
		foreach(string type in _ObjectTypes)
		{
			List<string> chosen = _Chosen(privileges, type);
			foreach(MySqlBaseGrantObject obj in objects.Where(m => m.ObjectType == type))
			{
				string on = (" ON " + obj.SqlName);
				if(!revoke)
				{
					if(chosen.Count > 0) { rval.Add("GRANT " + string.Join(", ", chosen) + on + " TO " + string.Join(", ", accounts) + (grantOption ? " WITH GRANT OPTION" : string.Empty)); }
					continue;
				}

				if(grantOption)
				{
					List<string> from = accounts.Where(m => _Grants.TryGetValue((obj.SqlName, m), out MySqlBaseGrant? g) && g.GrantOption).ToList();
					if(from.Count > 0) { rval.Add("REVOKE GRANT OPTION" + on + " FROM " + string.Join(", ", from)); }
					continue;
				}

				foreach(IGrouping<string, string> i in accounts.GroupBy(m => string.Join(", ", chosen.Where(p => _Grants.TryGetValue((obj.SqlName, m), out MySqlBaseGrant? g) && g.Privileges.Contains(p)))))
				{
					if(i.Key.Length > 0) { rval.Add("REVOKE " + i.Key + on + " FROM " + string.Join(", ", i)); }
				}
			}
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the database.</summary>
	public string Database
	{
		get;
	}


	/// <summary>Gets the objects of the database: tables, views and sequences, then functions, then procedures, each by name.</summary>
	public IReadOnlyList<MySqlBaseGrantObject> Objects
	{
		get;
	}


	/// <summary>Gets the accounts as they are written in SQL: the roles, then the users, without the system accounts.</summary>
	public IReadOnlyList<string> Accounts
	{
		get;
	}


	/// <summary>Gets the privileges by object type (<see cref="MySqlBasePrivileges.TABLE"/>,
	///          <see cref="MySqlBasePrivileges.FUNCTION"/>, <see cref="MySqlBasePrivileges.PROCEDURE"/>).</summary>
	public IReadOnlyDictionary<string, IReadOnlyList<string>> Available
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the privileges of the accounts on the objects again, for example after the statements have been executed.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	public async Task ReloadAsync(CancellationToken cancellationToken = default)
	{
		Dictionary<(string SqlName, string Account), MySqlBaseGrant> grants = [];
		MySqlBaseGrant get(string type, string name, string user, string host)
		{
			string account = _MySqlBaseAccount._Quote(user, host);
			string sqlName = new MySqlBaseGrantObject(type, CatalogKind.Table, Database, name).SqlName;
			if(!grants.TryGetValue((sqlName, account), out MySqlBaseGrant? rval)) { grants[(sqlName, account)] = rval = new(account); }
			return rval;
		}

		foreach(object?[] i in await _Catalog._QueryAsync("SELECT TABLE_NAME, GRANTEE, PRIVILEGE_TYPE, IS_GRANTABLE FROM information_schema.TABLE_PRIVILEGES WHERE TABLE_SCHEMA = @d",
														  cancellationToken, ("d", Database)).ConfigureAwait(false))
		{
			if(MySqlBasePrivileges._ParseGrantee(MySqlBaseCatalog._String(i[1])) is not { } account) { continue; }

			MySqlBaseGrant g = get(MySqlBasePrivileges.TABLE, MySqlBaseCatalog._String(i[0])!, account.User, account.Host);
			if(MySqlBaseCatalog._String(i[3]) == "YES") { g.GrantOption = true; }
			string privilege = (MySqlBaseCatalog._String(i[2]) ?? string.Empty).ToUpperInvariant();
			if(privilege != "USAGE") { g.Privileges.Add(privilege); }
		}
		foreach((string Type, string Name, string User, string Host, string Privileges) i in (await MySqlBasePrivileges._ReadRoutineGrantsAsync(_Catalog, Database, null, null, cancellationToken).ConfigureAwait(false) ?? []))
		{
			if(i.Type is MySqlBasePrivileges.FUNCTION or MySqlBasePrivileges.PROCEDURE) { MySqlBasePrivileges._AddRoutinePrivileges(get(i.Type, i.Name, i.User, i.Host), i.Privileges); }
		}

		_Grants = grants;
	}


	/// <summary>Checks a choice of the wizard.</summary>
	/// <param name="objects">Chosen objects.</param>
	/// <param name="accounts">Chosen accounts as they are written in SQL.</param>
	/// <param name="privileges">Chosen privileges by object type.</param>
	/// <param name="revoke">Determines if the privileges are revoked instead of granted.</param>
	/// <param name="grantOption">Determines if the privileges are granted <c>WITH GRANT OPTION</c>, or if only the grant option is
	///                           revoked.</param>
	/// <returns>Returns the first error, NULL if the choice is complete: at least one object, one account and, unless only the
	///          grant option is revoked, one privilege for an object type of the objects; revoking needs a privilege that one of
	///          the accounts has.</returns>
	public string? GetError(IEnumerable<MySqlBaseGrantObject> objects, IEnumerable<string> accounts, IReadOnlyDictionary<string, IReadOnlyCollection<string>> privileges,
							bool revoke = false, bool grantOption = false)
	{
		ArgumentNullException.ThrowIfNull(objects);
		ArgumentNullException.ThrowIfNull(accounts);
		ArgumentNullException.ThrowIfNull(privileges);

		List<MySqlBaseGrantObject> list = objects.ToList();
		List<string> to = accounts.Distinct().ToList();
		if(list.Count == 0) { return "mysqlbase:grantwizard.error.objects".LookUp("Select at least one object."); }
		if(to.Count == 0) { return "mysqlbase:grantwizard.error.accounts".LookUp("Select at least one account."); }
		if(!(revoke && grantOption) && (!list.Any(m => _Chosen(privileges, m.ObjectType).Count > 0)))
		{
			return "mysqlbase:grantwizard.error.privileges".LookUp("Select at least one privilege for the selected objects.");
		}
		if(revoke && (_Build(list, to, privileges, revoke, grantOption).Count == 0))
		{
			return (grantOption ? "mysqlbase:grantwizard.error.nooption".LookUp("None of the selected accounts has the grant option on the selected objects.")
								: "mysqlbase:grantwizard.error.nothing".LookUp("None of the selected accounts has these privileges on the selected objects."));
		}
		return null;
	}


	/// <summary>Gets the statements that grant or revoke the privileges.</summary>
	/// <param name="objects">Chosen objects.</param>
	/// <param name="accounts">Chosen accounts as they are written in SQL.</param>
	/// <param name="privileges">Chosen privileges by object type; object types without privileges are left out.</param>
	/// <param name="revoke">Determines if the privileges are revoked instead of granted.</param>
	/// <param name="grantOption">Determines if the privileges are granted <c>WITH GRANT OPTION</c>, or if only the grant option is
	///                           revoked (<c>REVOKE GRANT OPTION</c>).</param>
	/// <returns>Returns the statements, one per object for GRANT, in the order tables, functions, procedures.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the choice is not complete (<see cref="GetError"/>).</exception>
	public IReadOnlyList<string> GetStatements(IEnumerable<MySqlBaseGrantObject> objects, IEnumerable<string> accounts, IReadOnlyDictionary<string, IReadOnlyCollection<string>> privileges,
											   bool revoke = false, bool grantOption = false)
	{
		List<MySqlBaseGrantObject> list = objects.ToList();
		List<string> to = accounts.Distinct().ToList();
		if(GetError(list, to, privileges, revoke, grantOption) is string error) { throw new InvalidOperationException(error); }

		return _Build(list, to, privileges, revoke, grantOption);
	}
}
