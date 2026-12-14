namespace Robbiblubber.Data.Databases.MySqlBase;

using System.Data.Common;
using System.Globalization;
using System.Text;



/// <summary>This class implements the catalog of a server of the MySQL family.</summary>
/// <remarks><para>The root item is the server; its children are the databases of the server
///          (<see cref="MySqlBaseDatabaseItem"/>). Qualified names have the form <c>database.object</c>; names are quoted with
///          backticks where necessary.</para>
///          <para>Names of databases and tables are compared case-sensitively, as on Linux servers; servers with
///          <c>lower_case_table_names</c> store them in lower case anyway.</para>
///          <para>Databases other than the default database have the flag <see cref="CatalogItemFlag.ON_DEMAND"/>: the auto
///          completion only reads their objects once they have been opened in the explorer or a name qualified with the database
///          has been typed.</para>
///          <para>The catalog only uses the classes of <c>System.Data.Common</c>, so it works with any driver.</para></remarks>
public class MySqlBaseCatalog: CatalogBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Kinds of the objects in the folders of a database.</summary>
	private static readonly CatalogKind[] _DatabaseKinds = [CatalogKind.Table, CatalogKind.View, CatalogKind.Sequence, CatalogKind.Function, CatalogKind.Procedure, MySqlBaseKinds.Event];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Language of the provider.</summary>
	private readonly ISqlLanguage _Language;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	public MySqlBaseCatalog(MySqlBaseProvider provider): base(provider)
	{
		_Language = provider.Language;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes statements and reads all rows of all result sets.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="sql">Statements, separated by semicolons.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters; names without prefix, for example <c>d</c> for <c>@d</c>.</param>
	/// <returns>Returns the rows of each result set; NULL values are NULL.</returns>
	/// <remarks>Several statements in one command take one round trip to the server. Connections that cannot execute several
	///          statements in one command (<see cref="IDbConnectionCapabilities"/>, for example over ODBC) get them one by one,
	///          each with the parameters it references.</remarks>
	internal static async Task<List<List<object?[]>>> _ReadSetsAsync(DbConnection connection, string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
	{
		if((connection is IDbConnectionCapabilities caps) && (!caps.SupportsMultipleStatements))
		{
			IReadOnlyList<string> parts = _SplitStatements(sql);
			if(parts.Count > 1)
			{
				List<List<object?[]>> sets = new();
				foreach(string i in parts)
				{
					sets.AddRange(await _ReadSetsAsync(connection, i, cancellationToken, parameters.Where(m => _References(i, m.Name)).ToArray()).ConfigureAwait(false));
				}
				return sets;
			}
		}

		List<List<object?[]>> rval = new();

		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = sql;
		foreach((string Name, object? Value) i in parameters)
		{
			DbParameter p = cmd.CreateParameter();
			p.ParameterName = ("@" + i.Name);
			p.Value = (i.Value ?? DBNull.Value);
			cmd.Parameters.Add(p);
		}

		await using DbDataReader re = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		do
		{
			List<object?[]> rows = new();
			while(await re.ReadAsync(cancellationToken).ConfigureAwait(false))
			{
				object?[] row = new object?[re.FieldCount];
				for(int i = 0; i < row.Length; i++) { row[i] = (re.IsDBNull(i) ? null : re.GetValue(i)); }
				rows.Add(row);
			}
			rval.Add(rows);
		}
		while(await re.NextResultAsync(cancellationToken).ConfigureAwait(false));

		return rval;
	}


	/// <summary>Executes a query and reads all rows.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters; names without prefix.</param>
	/// <returns>Returns the rows of the first result set; NULL values are NULL.</returns>
	internal static async Task<List<object?[]>> _ReadAsync(DbConnection connection, string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
	{
		return (await _ReadSetsAsync(connection, sql, cancellationToken, parameters).ConfigureAwait(false))[0];
	}


	/// <summary>Gets a value as text.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the text, NULL for NULL. Binary values are read as UTF-8.</returns>
	internal static string? _String(object? value)
	{
		if(value is null) { return null; }
		if(value is byte[] bytes) { return Encoding.UTF8.GetString(bytes); }
		return Convert.ToString(value, CultureInfo.InvariantCulture);
	}


	/// <summary>Gets a value as number.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the number, NULL for NULL.</returns>
	internal static long? _Long(object? value)
	{
		if(value is null) { return null; }
		if(value is ulong u) { return ((u > long.MaxValue) ? long.MaxValue : (long) u); }
		return Convert.ToInt64(value, CultureInfo.InvariantCulture);
	}


	/// <summary>Gets a value as Boolean.</summary>
	/// <param name="value">Value: a number, a Boolean or a text such as <c>YES</c>.</param>
	/// <returns>Returns TRUE for numbers other than 0, TRUE and the texts <c>YES</c>, <c>Y</c>, <c>TRUE</c> and <c>1</c>; FALSE
	///          otherwise.</returns>
	internal static bool _Bool(object? value)
	{
		return value switch
		{
			null => false,
			bool b => b,
			string s => (s.Equals("YES", StringComparison.OrdinalIgnoreCase) || s.Equals("Y", StringComparison.OrdinalIgnoreCase) ||
						 s.Equals("TRUE", StringComparison.OrdinalIgnoreCase) || (s == "1")),
			byte[] bytes => _Bool(_String(bytes)),
			_ => (Convert.ToInt64(value, CultureInfo.InvariantCulture) != 0)
		};
	}


	/// <summary>Quotes a name with backticks.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name in backticks, as <c>SHOW CREATE</c> writes it.</returns>
	internal static string _Backtick(string name)
	{
		return ("`" + name.Replace("`", "``") + "`");
	}


	/// <summary>Gets a text as SQL string literal.</summary>
	/// <param name="text">Text.</param>
	/// <returns>Returns the literal; quotes are doubled and backslashes escaped.</returns>
	internal static string _Literal(string text)
	{
		return ("'" + text.Replace("\\", "\\\\").Replace("'", "''") + "'");
	}


	/// <summary>Removes the backslashes that MySQL writes before quotes in expressions of <c>information_schema</c>.</summary>
	/// <param name="expression">Expression, NULL for none.</param>
	/// <returns>Returns the expression as it is written in SQL.</returns>
	internal static string? _Unescape(string? expression)
	{
		return expression?.Replace("\\'", "'");
	}


	/// <summary>Splits a qualified name into its parts.</summary>
	/// <param name="qualifiedName">Qualified name, for example <c>sales.`order items`</c>.</param>
	/// <returns>Returns the unquoted parts.</returns>
	internal static List<string> _Split(string qualifiedName)
	{
		List<string> rval = new();
		StringBuilder part = new();
		bool quoted = false;

		for(int i = 0; i < qualifiedName.Length; i++)
		{
			char c = qualifiedName[i];
			if(c == '`')
			{
				if(quoted && (i + 1 < qualifiedName.Length) && (qualifiedName[i + 1] == '`')) { part.Append('`'); i++; }
				else { quoted = !quoted; }
			}
			else if((c == '.') && (!quoted)) { rval.Add(part.ToString()); part.Clear(); }
			else { part.Append(c); }
		}
		rval.Add(part.ToString());
		return rval;
	}


	/// <summary>Gets the text of a stored program as a statement that can be executed.</summary>
	/// <param name="sql">Statement as <c>SHOW CREATE</c> returns it.</param>
	/// <returns>Returns the statement with a semicolon; a statement that contains semicolons is enclosed in <c>DELIMITER</c>
	///          lines.</returns>
	internal static string _Statement(string sql)
	{
		sql = sql.Trim();
		if(!sql.Contains(';')) { return (sql + ";\n"); }

		string delimiter = (sql.Contains("//") ? "$$" : "//");
		return ("DELIMITER " + delimiter + "\n" + sql + delimiter + "\nDELIMITER ;\n");
	}


	/// <summary>Gets the line of a column, key or constraint from <c>SHOW CREATE TABLE</c>.</summary>
	/// <param name="createTable">Result of <c>SHOW CREATE TABLE</c>.</param>
	/// <param name="start">Start of the line without the indentation, for example <c>`id` </c> or <c>CONSTRAINT `fk` </c>.</param>
	/// <returns>Returns the line without indentation and comma, NULL if there is none.</returns>
	internal static string? _GetCreateLine(string? createTable, string start)
	{
		if(createTable is null) { return null; }

		foreach(string i in createTable.Split('\n'))
		{
			string line = i.Trim();
			if(line.StartsWith(start, StringComparison.Ordinal)) { return line.TrimEnd(','); }
		}
		return null;
	}



	/// <summary>Splits statements at the semicolons outside of quotes and comments.</summary>
	/// <param name="sql">Statements.</param>
	/// <returns>Returns the statements without empty ones.</returns>
	internal static IReadOnlyList<string> _SplitStatements(string sql)
	{
		List<string> rval = [];
		int start = 0;
		char quote = '\0';

		for(int i = 0; i < sql.Length; i++)
		{
			char c = sql[i];
			if(quote != '\0')
			{
				if((c == '\\') && (quote != '`')) { i++; }
				else if(c == quote) { quote = '\0'; }
				continue;
			}

			switch(c)
			{
				case '\'' or '"' or '`': quote = c; break;
				case '-' when ((i + 1) < sql.Length) && (sql[i + 1] == '-'):
				case '#':
					while((i < sql.Length) && (sql[i] != '\n')) { i++; }
					break;
				case '/' when ((i + 1) < sql.Length) && (sql[i + 1] == '*'):
					int end = sql.IndexOf("*/", i + 2, StringComparison.Ordinal);
					i = ((end < 0) ? sql.Length : (end + 1));
					break;
				case ';':
					rval.Add(sql[start..i]);
					start = (i + 1);
					break;
			}
		}
		rval.Add(sql[start..]);
		return rval.Select(m => m.Trim()).Where(m => m.Length > 0).ToList();
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if a statement references a parameter.</summary>
	/// <param name="sql">Statement.</param>
	/// <param name="name">Name of the parameter without prefix.</param>
	/// <returns>Returns TRUE if <c>@name</c> occurs and is not followed by another character of a name.</returns>
	private static bool _References(string sql, string name)
	{
		for(int i = sql.IndexOf("@" + name, StringComparison.OrdinalIgnoreCase); i >= 0; i = sql.IndexOf("@" + name, i + 1, StringComparison.OrdinalIgnoreCase))
		{
			int end = (i + name.Length + 1);
			if((end >= sql.Length) || !(char.IsLetterOrDigit(sql[end]) || (sql[end] == '_'))) { return true; }
		}
		return false;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Finds a user or a role.</summary>
	/// <param name="account">Account, for example <c>app@localhost</c>, <c>`app`@`%`</c> or <c>reader</c>.</param>
	/// <param name="kind">Kind: <see cref="CatalogKind.User"/> or <see cref="CatalogKind.Role"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the item, NULL if it has not been found.</returns>
	private async ValueTask<ICatalogItem?> _FindAccountAsync(string account, CatalogKind kind, CancellationToken cancellationToken)
	{
		CatalogFolder? folder = Items.OfType<CatalogFolder>().FirstOrDefault(m => m.ContentKind == kind);
		if(folder is null) { return null; }

		(string user, string host) = _MySqlBaseAccount._Split(account, "%");
		bool any = (!account.Contains('@'));
		foreach(MySqlBaseAccountItem i in (await folder.GetChildrenAsync(cancellationToken).ConfigureAwait(false)).OfType<MySqlBaseAccountItem>())
		{
			if((i.User == user) && ((i.Host == host) || any)) { return i; }
		}
		return null;
	}


	/// <summary>Finds an object in the folder for its kind of a database.</summary>
	/// <param name="database">Database name.</param>
	/// <param name="name">Object name.</param>
	/// <param name="kind">Kind.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the item, NULL if it has not been found.</returns>
	private async ValueTask<ICatalogItem?> _FindInDatabaseAsync(string database, string name, CatalogKind kind, CancellationToken cancellationToken)
	{
		if(await _GetDatabaseAsync(database, cancellationToken).ConfigureAwait(false) is not MySqlBaseDatabaseItem db) { return null; }
		return await db._FindAsync(name, kind, cancellationToken).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Quotes a name where necessary.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name as it is written in SQL.</returns>
	internal string _Quote(string name)
	{
		return _Language.QuoteIdentifier(name);
	}


	/// <summary>Gets a qualified name.</summary>
	/// <param name="database">Database.</param>
	/// <param name="name">Name.</param>
	/// <returns>Returns the qualified name as it is written in SQL.</returns>
	internal string _Qualify(string database, string name)
	{
		return (_Quote(database) + "." + _Quote(name));
	}


	/// <summary>Executes statements on the catalog connection and reads all result sets.</summary>
	/// <param name="sql">Statements.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters.</param>
	/// <returns>Returns the rows of each result set.</returns>
	internal Task<List<List<object?[]>>> _QuerySetsAsync(string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
	{
		return UseConnectionAsync((m, n) => _ReadSetsAsync(m, sql, n, parameters), cancellationToken);
	}


	/// <summary>Executes a query on the catalog connection.</summary>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <param name="parameters">Parameters.</param>
	/// <returns>Returns the rows.</returns>
	internal Task<List<object?[]>> _QueryAsync(string sql, CancellationToken cancellationToken, params (string Name, object? Value)[] parameters)
	{
		return UseConnectionAsync((m, n) => _ReadAsync(m, sql, n, parameters), cancellationToken);
	}


	/// <summary>Executes a <c>SHOW CREATE</c> statement on the catalog connection.</summary>
	/// <param name="keyword">Object keyword, for example <c>TABLE</c>.</param>
	/// <param name="qualifiedName">Qualified name of the object.</param>
	/// <param name="column">Column of the statement in the result, for example 1 for tables.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statement, NULL if the object does not exist or the user may not see the statement.</returns>
	internal async Task<string?> _ShowCreateAsync(string keyword, string qualifiedName, int column, CancellationToken cancellationToken)
	{
		object?[]? row = (await _QueryAsync("SHOW CREATE " + keyword + " " + qualifiedName, cancellationToken).ConfigureAwait(false)).FirstOrDefault();
		return (((row is null) || (row.Length <= column)) ? null : _String(row[column]));
	}


	/// <summary>Gets a database item.</summary>
	/// <param name="name">Name of the database.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the item, NULL if there is no such database.</returns>
	internal async ValueTask<MySqlBaseDatabaseItem?> _GetDatabaseAsync(string name, CancellationToken cancellationToken)
	{
		foreach(ICatalogItem i in Items)
		{
			foreach(ICatalogItem j in await i.GetChildrenAsync(cancellationToken).ConfigureAwait(false))
			{
				if((j is MySqlBaseDatabaseItem rval) && _NameComparer.Equals(rval.Name, name)) { return rval; }
			}
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the provider.</summary>
	public new MySqlBaseProvider Provider
	{
		get { return (MySqlBaseProvider) base.Provider; }
	}


	/// <summary>Gets the features of the server.</summary>
	/// <remarks>They are known once the provider has connected; before, a MySQL server of version 0.0 is assumed.</remarks>
	public MySqlBaseServerFeatures Features
	{
		get { return (Provider.Features ?? MySqlBaseServerFeatures.Parse(string.Empty)); }
	}


	/// <summary>Gets the default database of the connection, an empty string for none.</summary>
	/// <remarks>It is read from the connection string, so it is also known if the connection string has been entered as a whole.</remarks>
	public string DefaultDatabase
	{
		get
		{
			DbConnectionStringBuilder cs = new() { ConnectionString = Provider.ConnectionString };
			foreach(string i in new[] { "database", "initial catalog" })
			{
				if(cs.TryGetValue(i, out object? value) && (Convert.ToString(value, CultureInfo.InvariantCulture) is string rval) && (rval.Trim().Length > 0)) { return rval.Trim(); }
			}
			return string.Empty;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes statements on the catalog connection with a database as default database.</summary>
	/// <param name="database">Database, unquoted.</param>
	/// <param name="statements">Statements, without terminating semicolons; empty statements are skipped.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the statements have been executed.</returns>
	/// <remarks><para>Like <see cref="CatalogBase.ExecuteScriptAsync"/>, but unqualified names in the statements, for example
	///          the tables of the query of a view or the referenced table of a foreign key, refer to the database. The default
	///          database of the connection is restored afterwards.</para>
	///          <para>The object editors use this method, so they work whatever the default database of the connection is.</para></remarks>
	public Task ExecuteInDatabaseAsync(string database, IEnumerable<string> statements, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(database);
		ArgumentNullException.ThrowIfNull(statements);

		List<string> list = statements.Where(m => !string.IsNullOrWhiteSpace(m)).ToList();
		if(list.Count == 0) { return Task.CompletedTask; }

		return UseConnectionAsync(async (connection, n) =>
		{
			string? current = _String((await _ReadAsync(connection, "SELECT DATABASE()", n).ConfigureAwait(false))[0][0]);
			bool change = (!_NameComparer.Equals(current ?? string.Empty, database));
			if(change) { await _ReadSetsAsync(connection, "USE " + _Quote(database), n).ConfigureAwait(false); }
			try
			{
				await _ExecuteScriptAsync(connection, list, n).ConfigureAwait(false);
			}
			finally
			{
				if(change && (current is not null)) { await _ReadSetsAsync(connection, "USE " + _Quote(current), CancellationToken.None).ConfigureAwait(false); }
			}
		}, cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogBase                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override StringComparer _NameComparer
	{
		get { return StringComparer.Ordinal; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogItem> _CreateItems()
	{
		return [new MySqlBaseServerItem(this),
				new CatalogFolder(this, null, "databases:folder.users", "Users", (m, n) => MySqlBaseAccountItem._LoadAsync(this, m, false, n), contentKind: CatalogKind.User),
				new CatalogFolder(this, null, "databases:folder.roles", "Roles", (m, n) => MySqlBaseAccountItem._LoadAsync(this, m, true, n), contentKind: CatalogKind.Role)];
	}


	/// <inheritdoc/>
	/// <remarks><para>Tables, views, sequences, routines and events are looked up directly in the folder for their kind of their
	///          database; triggers through the table they belong to. Names without database are looked up in the default
	///          database.</para>
	///          <para>Other items are searched breadth-first; names can be quoted with backticks.</para></remarks>
	public override async ValueTask<ICatalogItem?> FindAsync(string qualifiedName, CatalogKind kind, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(qualifiedName);

		if((kind == CatalogKind.User) || (kind == CatalogKind.Role)) { return await _FindAccountAsync(qualifiedName, kind, cancellationToken).ConfigureAwait(false); }

		List<string> parts = _Split(qualifiedName);
		if(kind == CatalogKind.Database) { return ((parts.Count == 1) ? await _GetDatabaseAsync(parts[0], cancellationToken).ConfigureAwait(false) : null); }

		if(_DatabaseKinds.Contains(kind) || (kind == CatalogKind.Trigger))
		{
			if(parts.Count == 1)
			{
				if(DefaultDatabase.Length == 0) { return null; }
				parts.Insert(0, DefaultDatabase);
			}
			return ((parts.Count == 2) ? await _FindInDatabaseAsync(parts[0], parts[1], kind, cancellationToken).ConfigureAwait(false) : null);
		}

		if((parts.Count > 1) && (await _GetDatabaseAsync(parts[0], cancellationToken).ConfigureAwait(false) is null) && (DefaultDatabase.Length > 0))
		{
			qualifiedName = (_Quote(DefaultDatabase) + "." + qualifiedName);
		}
		return await base.FindAsync(string.Join(".", _Split(qualifiedName).Select(_Quote)), kind, cancellationToken).ConfigureAwait(false);
	}


	/// <inheritdoc/>
	/// <remarks>The server item is created again, so all databases and objects are loaded again.</remarks>
	public override void Invalidate()
	{
		_ResetItems();
		base.Invalidate();
	}
}
