namespace Robbiblubber.Data.Databases.Oracle;

using System.Data.Common;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

using global::Oracle.ManagedDataAccess.Client;

using Robbiblubber.Localization;



/// <summary>This class exports objects of Oracle schemas to an SQL script, as SQL*Plus, SQLcl and <see cref="OracleImporter"/>
///          run it.</summary>
/// <remarks><para>The definitions come from <c>DBMS_METADATA</c>, without the schema, so the script creates the objects in the
///          current schema (or in the schema set with <c>ALTER SESSION SET CURRENT_SCHEMA</c>). The objects are written per
///          schema: types, sequences and tables, then the rows, then the identity columns are set to continue after their
///          largest value, then the indexes and foreign keys, then views, materialized views, synonyms and PL/SQL units in the
///          order of their dependencies, then the triggers and the privileges; so the rows are loaded without triggers and
///          checks of foreign keys. PL/SQL units and views that still reference later objects are compiled by Oracle when they
///          are used.</para>
///          <para>The rows are read in one read-only transaction, so they are consistent. They are written as <c>INSERT</c> (or
///          <c>INSERT ALL</c>) of literals: numbers exactly, dates and time stamps with all digits and their time zone, binary
///          values as <c>HEXTORAW</c>. Rows with long LOBs are written as PL/SQL blocks that build the LOBs in parts. Columns of
///          object types, collections, <c>BFILE</c> and <c>ANYDATA</c> are not exported, which the script notes; virtual columns
///          are not exported either. Identity columns of the type <c>GENERATED ALWAYS</c> accept the values while the rows are
///          loaded.</para>
///          <para>Users, roles, profiles and tablespaces are written before the schemas: tablespaces, profiles, roles and users
///          with their quotas, then the roles and system privileges granted to the users and roles and the default roles of the
///          users. Their object privileges follow at the end of the script, after the objects of the schemas; privileges on
///          exported objects are written with these objects only. Passwords of users and roles are written as hashes
///          (<c>IDENTIFIED BY VALUES</c>) if the user may read them (<c>SELECT</c> on <c>SYS.USER$</c>, as <c>SYS</c> has it),
///          otherwise the script notes that the password must be set; tablespaces are written with the names of their files. These objects are never dropped; the
///          statements fail where they already exist. Exporting them needs the role <c>SELECT_CATALOG_ROLE</c>.</para>
///          <para>The export runs on the catalog connection, so the catalog cannot be used while it runs. Objects of other schemas
///          need the role <c>SELECT_CATALOG_ROLE</c> (for their definitions) and the privilege to read their rows.</para></remarks>
public sealed class OracleExporter
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Length of a part of a long string in a PL/SQL block, in characters.</summary>
	private const int _TEXT_PART = 8000;

	/// <summary>Length of a part of a long binary value in a PL/SQL block, in bytes.</summary>
	private const int _BINARY_PART = 16000;

	/// <summary>Longest string that is written as one literal, in characters.</summary>
	private const int _MAX_TEXT = 1000;

	/// <summary>Longest binary value that is written as one literal, in bytes.</summary>
	private const int _MAX_BINARY = 2000;

	/// <summary>Maximum length of the text of an INSERT ALL statement before it is ended.</summary>
	private const int _MAX_INSERT_LENGTH = 500_000;

	/// <summary>Format of dates.</summary>
	private const string _DATE_FORMAT = "YYYY-MM-DD HH24:MI:SS";

	/// <summary>Format of time stamps.</summary>
	private const string _TIMESTAMP_FORMAT = "YYYY-MM-DD HH24:MI:SS.FF9";

	/// <summary>Error codes of DROP statements for objects that do not exist.</summary>
	private const string _DROP_CODES = "-942, -2289, -4043, -1434, -12003";

	/// <summary>Error number of a table that has been changed by DDL shortly before the read-only transaction began.</summary>
	private const int _TABLE_CHANGED = 1466;

	/// <summary>Number of attempts to start the read-only transaction while tables have been changed too recently.</summary>
	private const int _SNAPSHOT_ATTEMPTS = 10;

	/// <summary>Statement that makes <c>DBMS_METADATA</c> write the schemas of the objects.</summary>
	private const string _EMIT_SCHEMA_ON = "BEGIN DBMS_METADATA.SET_TRANSFORM_PARAM(DBMS_METADATA.SESSION_TRANSFORM, 'EMIT_SCHEMA', TRUE); END;";

	/// <summary>Statement that makes <c>DBMS_METADATA</c> leave out the schemas of the objects.</summary>
	private const string _EMIT_SCHEMA_OFF = "BEGIN DBMS_METADATA.SET_TRANSFORM_PARAM(DBMS_METADATA.SESSION_TRANSFORM, 'EMIT_SCHEMA', FALSE); END;";

	/// <summary>Statement that resets the transformation parameters of <c>DBMS_METADATA</c> for the session.</summary>
	private const string _METADATA_DEFAULTS = "BEGIN DBMS_METADATA.SET_TRANSFORM_PARAM(DBMS_METADATA.SESSION_TRANSFORM, 'DEFAULT'); END;";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Object types in the order they are created; bodies follow the units in the last group.</summary>
	private static readonly string[] _Types = ["TYPE", "SEQUENCE", "TABLE", "VIEW", "MATERIALIZED VIEW", "SYNONYM", "FUNCTION", "PROCEDURE", "PACKAGE"];

	/// <summary>Object types of the folders of a schema.</summary>
	private static readonly Dictionary<string, string> _FolderTypes = new(StringComparer.Ordinal)
	{
		[CatalogKind.Table.Key] = "TABLE", [CatalogKind.View.Key] = "VIEW", [CatalogKind.MaterializedView.Key] = "MATERIALIZED VIEW", [CatalogKind.Sequence.Key] = "SEQUENCE",
		[CatalogKind.Synonym.Key] = "SYNONYM", [CatalogKind.Function.Key] = "FUNCTION", [CatalogKind.Procedure.Key] = "PROCEDURE", [CatalogKind.Package.Key] = "PACKAGE",
		[CatalogKind.UserDefinedType.Key] = "TYPE"
	};

	/// <summary>Pattern of the precision in the name of a data type, for example <c>(6)</c> in <c>TIMESTAMP(6)</c>.</summary>
	private static readonly Regex _Precision = new(@"\(\s*\d+(\s*,\s*-?\d+)?\s*(CHAR|BYTE)?\s*\)", RegexOptions.CultureInvariant);

	/// <summary>Types of users, roles, profiles and tablespaces in the order they are created.</summary>
	private static readonly string[] _ServerTypes = ["TABLESPACE", "PROFILE", "ROLE", "USER"];

	/// <summary>Types of the kinds of users, roles, profiles and tablespaces.</summary>
	private static readonly Dictionary<string, string> _ServerKinds = new(StringComparer.Ordinal)
	{
		[CatalogKind.User.Key] = "USER", [CatalogKind.Role.Key] = "ROLE", [OracleKinds.Profile.Key] = "PROFILE", [OracleKinds.Tablespace.Key] = "TABLESPACE"
	};

	/// <summary>Queries of the users, roles, profiles and tablespaces of the folders: users and roles that Oracle maintains,
	///          common users and roles of a pluggable database, the profiles that Oracle supplies, <c>SYSTEM</c>, <c>SYSAUX</c> and
	///          undo tablespaces are left out.</summary>
	private static readonly Dictionary<string, (string View, string Sql)> _ServerQueries = new(StringComparer.Ordinal)
	{
		["USER"] = ("DBA_USERS", "SELECT username FROM dba_users WHERE oracle_maintained = 'N' AND (common = 'NO' OR SYS_CONTEXT('USERENV', 'CON_ID') <= 1) ORDER BY username"),
		["ROLE"] = ("DBA_ROLES", "SELECT role FROM dba_roles WHERE oracle_maintained = 'N' AND (common = 'NO' OR SYS_CONTEXT('USERENV', 'CON_ID') <= 1) ORDER BY role"),
		["PROFILE"] = ("DBA_PROFILES", "SELECT DISTINCT profile FROM dba_profiles WHERE profile <> 'DEFAULT' AND profile NOT LIKE 'ORA\\_%' ESCAPE '\\' " +
									   "AND (common = 'NO' OR SYS_CONTEXT('USERENV', 'CON_ID') <= 1) ORDER BY profile"),
		["TABLESPACE"] = ("DBA_TABLESPACES", "SELECT tablespace_name FROM dba_tablespaces WHERE tablespace_name NOT IN ('SYSTEM', 'SYSAUX') AND contents <> 'UNDO' ORDER BY tablespace_name")
	};

	/// <summary>Pattern of the object of an object privilege, for example <c>ON "SHOP"."ORDERS"</c>.</summary>
	private static readonly Regex _GrantObject = new("\\bON\\s+\"((?:[^\"]|\"\")+)\"\\.\"((?:[^\"]|\"\")+)\"", RegexOptions.CultureInvariant);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Catalog.</summary>
	private readonly OracleCatalog _Catalog;

	/// <summary>Options.</summary>
	private readonly OracleExportOptions _Options;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="options">Options.</param>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public OracleExporter(ICatalog catalog, OracleExportOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		_Catalog = OracleSecurity._Catalog(catalog);
		_Options = options;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes text.</summary>
	/// <param name="writer">Writer.</param>
	/// <param name="text">Text; line breaks are <c>\n</c>.</param>
	/// <returns>Returns a task.</returns>
	private static Task _WriteAsync(TextWriter writer, string text)
	{
		return ((writer.NewLine == "\n") ? writer.WriteAsync(text) : writer.WriteAsync(text.Replace("\n", writer.NewLine, StringComparison.Ordinal)));
	}


	/// <summary>Gets the format of the values of a column.</summary>
	/// <param name="dataType">Data type of <c>ALL_TAB_COLS</c>.</param>
	/// <returns>Returns the format: <c>N</c> number, <c>F</c>/<c>E</c> binary float/double, <c>D</c> date, <c>T</c> time stamp,
	///          <c>Z</c> with time zone, <c>L</c> with local time zone, <c>I</c>/<c>Y</c> intervals, <c>S</c> string, <c>U</c> national
	///          string, <c>C</c> CLOB, <c>K</c> NCLOB, <c>G</c> LONG, <c>X</c> RAW, <c>B</c> BLOB, <c>W</c> LONG RAW, <c>O</c>
	///          boolean, <c>J</c> JSON, <c>M</c> XMLTYPE; NUL if the column is not exported.</returns>
	private static char _GetFormat(string dataType)
	{
		return _Precision.Replace(dataType.ToUpperInvariant(), string.Empty).Trim() switch
		{
			"NUMBER" or "FLOAT" or "INTEGER" => 'N',
			"BINARY_FLOAT" => 'F',
			"BINARY_DOUBLE" => 'E',
			"DATE" => 'D',
			"TIMESTAMP" => 'T',
			"TIMESTAMP WITH TIME ZONE" => 'Z',
			"TIMESTAMP WITH LOCAL TIME ZONE" => 'L',
			"INTERVAL DAY TO SECOND" => 'I',
			"INTERVAL YEAR TO MONTH" => 'Y',
			"VARCHAR2" or "CHAR" or "ROWID" or "UROWID" => 'S',
			"NVARCHAR2" or "NCHAR" => 'U',
			"CLOB" => 'C',
			"NCLOB" => 'K',
			"LONG" => 'G',
			"RAW" => 'X',
			"BLOB" => 'B',
			"LONG RAW" => 'W',
			"BOOLEAN" => 'O',
			"JSON" => 'J',
			"XMLTYPE" => 'M',
			_ => '\0'
		};
	}


	/// <summary>Gets the expression that reads a column.</summary>
	/// <param name="column">Column as it is written in SQL.</param>
	/// <param name="format">Format of <see cref="_GetFormat"/>.</param>
	/// <returns>Returns the expression; numbers, dates, time stamps, intervals and booleans are read as text.</returns>
	private static string _GetExpression(string column, char format)
	{
		return format switch
		{
			'N' => "TO_CHAR(" + column + ", 'TM9', 'NLS_NUMERIC_CHARACTERS=''.,''')",
			'F' or 'E' => "CASE WHEN " + column + " IS NAN THEN 'Nan' WHEN " + column + " IS INFINITE THEN CASE WHEN " + column + " > 0 THEN 'Inf' ELSE '-Inf' END " +
						  "ELSE TO_CHAR(" + column + ", 'TME', 'NLS_NUMERIC_CHARACTERS=''.,''') END",
			'D' => "TO_CHAR(" + column + ", '" + _DATE_FORMAT + "')",
			'T' => "TO_CHAR(" + column + ", '" + _TIMESTAMP_FORMAT + "')",
			'Z' => "TO_CHAR(" + column + ", '" + _TIMESTAMP_FORMAT + " TZR')",
			'L' => "TO_CHAR(SYS_EXTRACT_UTC(" + column + "), '" + _TIMESTAMP_FORMAT + "')",
			'I' or 'Y' => "TO_CHAR(" + column + ")",
			'O' => "CASE WHEN " + column + " THEN 'TRUE' WHEN NOT " + column + " THEN 'FALSE' END",
			'J' => "JSON_SERIALIZE(" + column + " RETURNING CLOB)",
			'M' => "XMLSERIALIZE(CONTENT " + column + " AS CLOB)",
			_ => column
		};
	}


	/// <summary>Gets if a value is written in a PL/SQL block because it is too long for a literal.</summary>
	/// <param name="value">Value.</param>
	/// <param name="format">Format.</param>
	/// <returns>Returns TRUE if the value is too long.</returns>
	private static bool _IsLong(object value, char format)
	{
		return format switch
		{
			'C' or 'K' or 'G' or 'J' or 'M' => ((value is string s) && (s.Length > _MAX_TEXT)),
			'B' or 'W' => ((value is byte[] b) && (b.Length > _MAX_BINARY)),
			_ => false
		};
	}


	/// <summary>Gets a string literal.</summary>
	/// <param name="text">Text.</param>
	/// <param name="national">Determines if the literal is national (<c>N'…'</c>).</param>
	/// <returns>Returns the literal.</returns>
	private static string _Text(string text, bool national)
	{
		return ((national || text.Any(m => m > 'ÿ')) ? "N" : string.Empty) + OracleCatalog._Literal(text);
	}


	/// <summary>Gets the literal of a value.</summary>
	/// <param name="value">Value as it has been read.</param>
	/// <param name="format">Format.</param>
	/// <returns>Returns the literal.</returns>
	private static string _GetLiteral(object? value, char format)
	{
		if(value is null) { return "NULL"; }
		string text = ((value is byte[]) ? string.Empty : (OracleCatalog._String(value) ?? string.Empty));
		switch(format)
		{
			case 'N': return text;
			case 'F' or 'E':
				string suffix = ((format == 'F') ? "BINARY_FLOAT_" : "BINARY_DOUBLE_");
				if(text.Equals("Nan", StringComparison.OrdinalIgnoreCase)) { return suffix + "NAN"; }
				if(text.Equals("Inf", StringComparison.OrdinalIgnoreCase)) { return suffix + "INFINITY"; }
				if(text.Equals("-Inf", StringComparison.OrdinalIgnoreCase)) { return "-" + suffix + "INFINITY"; }
				return text + ((format == 'F') ? "f" : "d");
			case 'D': return "TO_DATE('" + text + "', '" + _DATE_FORMAT + "')";
			case 'T' or 'Z': return "TIMESTAMP '" + text + "'";
			case 'L': return "TIMESTAMP '" + text + " UTC'";
			case 'I': return "INTERVAL '" + text + "' DAY(9) TO SECOND(9)";
			case 'Y': return "INTERVAL '" + text + "' YEAR(9) TO MONTH";
			case 'O': return text;
			case 'X' or 'B' or 'W': return "HEXTORAW('" + Convert.ToHexString((byte[]) value) + "')";
			case 'U' or 'K': return _Text(text, true);
			case 'M': return "XMLTYPE(" + _Text(text, false) + ")";
		}
		return _Text(text, false);
	}


	/// <summary>Orders units by their dependencies; units without order between them keep their order.</summary>
	/// <param name="units">Units.</param>
	/// <param name="dependencies">Dependencies: the key of a unit and the key of a unit it references.</param>
	/// <returns>Returns the units; cycles are broken in the order of the units.</returns>
	private static List<_Unit> _Order(List<_Unit> units, ILookup<string, string> dependencies)
	{
		Dictionary<string, _Unit> byKey = units.ToDictionary(m => m.Key, StringComparer.Ordinal);
		HashSet<string> done = new(StringComparer.Ordinal), visiting = new(StringComparer.Ordinal);
		List<_Unit> rval = [];

		void visit(_Unit unit)
		{
			if(done.Contains(unit.Key) || (!visiting.Add(unit.Key))) { return; }
			foreach(string i in dependencies[unit.Key])
			{
				if(byKey.TryGetValue(i, out _Unit? referenced)) { visit(referenced); }
			}
			visiting.Remove(unit.Key);
			if(done.Add(unit.Key)) { rval.Add(unit); }
		}

		foreach(_Unit i in units) { visit(i); }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the owner of an item: the schema it is in.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the schema, NULL if the item is not in a schema.</returns>
	private static OracleSchemaItem? _GetSchema(ICatalogItem? item)
	{
		for(; item is not null; item = item.Parent)
		{
			if(item is OracleSchemaItem rval) { return (rval.IsPublic ? null : rval); }
		}
		return null;
	}


	/// <summary>Collects the units of the items of the options.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the units in the order of the items.</returns>
	private async Task<List<_Unit>> _CollectAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		List<_Unit> rval = [];
		HashSet<string> keys = new(StringComparer.Ordinal);

		void add(string owner, string name, string type)
		{
			_Unit unit = new(owner, name, type);
			if(keys.Add(unit.Key)) { rval.Add(unit); }
		}

		async Task addAllAsync(string owner, IReadOnlyCollection<string> types)
		{
			List<object?[]> rows = await OracleCatalog._ReadAsync(connection, "SELECT o.object_name, o.object_type FROM all_objects o WHERE o.owner = :o " +
																			  "AND o.object_type IN ('TABLE', 'VIEW', 'MATERIALIZED VIEW', 'SEQUENCE', 'SYNONYM', 'FUNCTION', 'PROCEDURE', 'PACKAGE', 'TYPE') " +
																			  "AND o.generated = 'N' AND o.secondary = 'N' AND o.object_name NOT LIKE 'BIN$%' " +
																			  "AND o.object_name NOT LIKE 'MLOG$\\_%' ESCAPE '\\' AND o.object_name NOT LIKE 'RUPD$\\_%' ESCAPE '\\' " +
																			  "AND NOT (o.object_type = 'TABLE' AND EXISTS (SELECT 1 FROM all_mviews m WHERE m.owner = o.owner AND m.mview_name = o.object_name)) " +
																			  "AND NOT (o.object_type = 'TABLE' AND EXISTS (SELECT 1 FROM all_tables t WHERE t.owner = o.owner AND t.table_name = o.object_name " +
																			  "AND (t.iot_type = 'IOT_OVERFLOW' OR t.nested = 'YES' OR t.temporary = 'Y' AND t.duration IS NULL))) " +
																			  "AND NOT (o.object_type = 'SEQUENCE' AND EXISTS (SELECT 1 FROM all_tab_identity_cols i WHERE i.owner = o.owner AND i.sequence_name = o.object_name)) " +
																			  "ORDER BY o.object_name", cancellationToken, ("o", owner)).ConfigureAwait(false);
			foreach(object?[] i in rows)
			{
				string type = OracleCatalog._String(i[1])!;
				if(types.Contains(type)) { add(owner, OracleCatalog._String(i[0])!, type); }
			}
		}

		foreach(ICatalogItem i in _Options.Items)
		{
			cancellationToken.ThrowIfCancellationRequested();
			if(_GetSchema(i) is not OracleSchemaItem schema) { continue; }

			switch(i)
			{
				case OracleSchemaItem:
					await addAllAsync(schema.Name, _Types).ConfigureAwait(false);
					break;
				case CatalogFolder folder:
					if(_FolderTypes.TryGetValue(folder.ContentKind.Key, out string? folderType) && ReferenceEquals(folder.Parent, schema))
					{
						await addAllAsync(schema.Name, [folderType]).ConfigureAwait(false);
					}
					break;
				case OracleTableItem table:
					if(table.Kind == CatalogKind.Table) { add(table.Owner, table.Name, "TABLE"); }
					else if(table.Kind == CatalogKind.View) { add(table.Owner, table.Name, "VIEW"); }
					else if(table.Kind == CatalogKind.MaterializedView) { add(table.Owner, table.Name, "MATERIALIZED VIEW"); }
					break;
				case OracleObjectItem obj:
					if((obj.Parent is CatalogFolder) && (obj.ObjectType is "SEQUENCE" or "FUNCTION" or "PROCEDURE" or "PACKAGE" or "TYPE")) { add(obj.Owner, obj.Name, obj.ObjectType); }
					break;
				case OracleSynonymItem synonym:
					if(!synonym.IsPublic) { add(schema.Name, synonym.Name, "SYNONYM"); }
					break;
			}
		}
		return rval;
	}


	/// <summary>Collects the users, roles, profiles and tablespaces of the items of the options.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the objects in the order they are created: tablespaces, profiles, roles, users, each in the order of the
	///          items.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the user may not read the objects of a folder.</exception>
	private async Task<List<_ServerUnit>> _CollectServerAsync(DbConnection connection, CancellationToken cancellationToken)
	{
		List<_ServerUnit> rval = [];
		HashSet<string> keys = new(StringComparer.Ordinal);

		void add(string type, string name)
		{
			if(keys.Add(type + "\0" + name)) { rval.Add(new(type, name)); }
		}

		foreach(ICatalogItem i in _Options.Items)
		{
			cancellationToken.ThrowIfCancellationRequested();
			if((i is CatalogFolder folder) && (folder.Parent is null) && _ServerKinds.TryGetValue(folder.ContentKind.Key, out string? type))
			{
				(string View, string Sql) query = _ServerQueries[type];
				List<object?[]> rows;
				try
				{
					rows = await OracleCatalog._ReadAsync(connection, query.Sql, cancellationToken).ConfigureAwait(false);
				}
				catch(Exception ex) when (OracleCatalog._IsError(ex, 942) || OracleCatalog._IsError(ex, 1031))
				{
					throw new InvalidOperationException("oracle:catalog.noright".LookUp("Reading $view requires the role SELECT_CATALOG_ROLE.", ("view", query.View)), ex);
				}
				foreach(object?[] j in rows) { add(type, OracleCatalog._String(j[0])!); }
			}
			else if(IsExportable(i)) { add(_ServerKinds[i.Kind.Key], i.Name); }
		}
		return rval.OrderBy(m => Array.IndexOf(_ServerTypes, m.Type)).ToList();
	}


	/// <summary>Reads the statements of a user, role, profile or tablespace.</summary>
	/// <param name="connection">Connection; the transformation parameters of <c>DBMS_METADATA</c> have been set.</param>
	/// <param name="unit">Object.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <remarks>A definition that cannot be read stays NULL. The object privileges are read with the schemas of the objects.</remarks>
	private async Task _LoadServerAsync(DbConnection connection, _ServerUnit unit, CancellationToken cancellationToken)
	{
		unit.Create = await OracleCatalog._GetDdlAsync(connection, unit.Type, null, unit.Name, cancellationToken).ConfigureAwait(false);
		if((unit.Create is null) || (unit.Type is not ("USER" or "ROLE"))) { return; }

		if(!unit.Create.Contains("IDENTIFIED BY VALUES", StringComparison.Ordinal))
		{
			List<object?[]> rows = await OracleCatalog._ReadAsync(connection, ((unit.Type == "USER") ? "SELECT authentication_type FROM dba_users WHERE username = :n"
																									: "SELECT authentication_type FROM dba_roles WHERE role = :n"),
																  cancellationToken, ("n", unit.Name)).ConfigureAwait(false);
			unit.NoPassword = (OracleCatalog._String(rows.FirstOrDefault()?[0]) == "PASSWORD");
		}
		if(unit.Type == "USER") { unit.Quotas = await OracleCatalog._GetGrantedDdlAsync(connection, "TABLESPACE_QUOTA", unit.Name, cancellationToken).ConfigureAwait(false); }
		if(!_Options.Privileges) { return; }

		unit.RoleGrants = await OracleCatalog._GetGrantedDdlAsync(connection, "ROLE_GRANT", unit.Name, cancellationToken).ConfigureAwait(false);
		unit.SystemGrants = await OracleCatalog._GetGrantedDdlAsync(connection, "SYSTEM_GRANT", unit.Name, cancellationToken).ConfigureAwait(false);
		if(unit.Type == "USER") { unit.DefaultRoles = await OracleCatalog._GetGrantedDdlAsync(connection, "DEFAULT_ROLE", unit.Name, cancellationToken).ConfigureAwait(false); }

		await OracleCatalog._ExecuteAsync(connection, _EMIT_SCHEMA_ON, cancellationToken).ConfigureAwait(false);
		try
		{
			if(await OracleCatalog._GetGrantedDdlAsync(connection, "OBJECT_GRANT", unit.Name, cancellationToken).ConfigureAwait(false) is string grants)
			{
				unit.ObjectGrants.AddRange(grants.Split('\n').Select(m => m.Trim()).Where(m => m.Length > 0));
			}
		}
		finally { await OracleCatalog._ExecuteAsync(connection, _EMIT_SCHEMA_OFF, CancellationToken.None).ConfigureAwait(false); }
	}


	/// <summary>Writes the users, roles, profiles and tablespaces.</summary>
	/// <param name="units">Objects in the order they are created.</param>
	/// <param name="writer">Writer.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <remarks>Quotas follow all users, as they name tablespaces; the grants follow all roles and users, as they name each
	///          other; the default roles follow the grants of the roles.</remarks>
	private async Task _WriteServerAsync(List<_ServerUnit> units, TextWriter writer, CancellationToken cancellationToken)
	{
		StringBuilder text = new("--\n-- " + "oracle:export.serverobjects".LookUp("Users, roles, profiles and tablespaces") + "\n");
		if(units.Any(m => (m.Type is "USER" or "ROLE") && (m.Create?.Contains("IDENTIFIED BY VALUES", StringComparison.Ordinal) ?? false)))
		{
			text.Append("-- ").Append("oracle:export.passwords".LookUp("The passwords are written as hashes (IDENTIFIED BY VALUES); keep the script safe.")).Append('\n');
		}
		text.Append("--\n\n");
		foreach(_ServerUnit i in units.Where(m => m.Create is null))
		{
			text.Append("-- ").Append("oracle:export.unreadable".LookUp("The definition of $name cannot be read.", ("name", _Catalog._Quote(i.Name)))).Append("\n\n");
		}
		await _WriteAsync(writer, text.ToString()).ConfigureAwait(false);

		units = units.Where(m => m.Create is not null).ToList();
		foreach(_ServerUnit i in units)
		{
			cancellationToken.ThrowIfCancellationRequested();
			string note = string.Empty;
			if(i.NoPassword)
			{
				note = ("-- " + ((i.Type == "USER") ? "oracle:export.nopassword.user".LookUp("The password hash of $name cannot be read (this needs SELECT on SYS.USER$); " +
																							   "set the password with ALTER USER … IDENTIFIED BY.", ("name", _Catalog._Quote(i.Name)))
													: "oracle:export.nopassword.role".LookUp("The password hash of $name cannot be read (this needs SELECT on SYS.USER$); " +
																							   "set the password with ALTER ROLE … IDENTIFIED BY.", ("name", _Catalog._Quote(i.Name)))) + "\n");
			}
			await _WriteAsync(writer, note + i.Create + "\n").ConfigureAwait(false);
		}

		List<_ServerUnit> grantees = units.Where(m => m.Type == "ROLE").Concat(units.Where(m => m.Type == "USER")).ToList();
		foreach(string? i in units.Select(m => m.Quotas).Concat(grantees.Select(m => m.RoleGrants)).Concat(grantees.Select(m => m.SystemGrants)).Concat(grantees.Select(m => m.DefaultRoles)))
		{
			if(i is not null) { await _WriteAsync(writer, i + "\n").ConfigureAwait(false); }
		}
	}


	/// <summary>Writes the object privileges of the users and roles.</summary>
	/// <param name="units">Users, roles, profiles and tablespaces.</param>
	/// <param name="exported">Schema objects of the export; their privileges have been written with them.</param>
	/// <param name="writer">Writer.</param>
	/// <returns>Returns a task.</returns>
	private async Task _WriteObjectGrantsAsync(List<_ServerUnit> units, List<_Unit> exported, TextWriter writer)
	{
		HashSet<string> objects = exported.Where(m => (m.Create is not null) && (m.Grants is not null)).Select(m => m.Owner + "\0" + m.Name).ToHashSet(StringComparer.Ordinal);
		List<string> grants = units.SelectMany(m => m.ObjectGrants).Where(m =>
		{
			Match match = _GrantObject.Match(m);
			return ((!match.Success) || (!objects.Contains(match.Groups[1].Value.Replace("\"\"", "\"", StringComparison.Ordinal) + "\0" +
														   match.Groups[2].Value.Replace("\"\"", "\"", StringComparison.Ordinal))));
		}).ToList();
		if(grants.Count == 0) { return; }

		await _WriteAsync(writer, "--\n-- " + "oracle:export.objectgrants".LookUp("Object privileges of the users and roles") + "\n--\n\n" + string.Join("\n", grants) + "\n\n").ConfigureAwait(false);
	}


	/// <summary>Reads the statements of a unit.</summary>
	/// <param name="connection">Connection; the transformation parameters of <c>DBMS_METADATA</c> have been set.</param>
	/// <param name="unit">Unit.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	/// <remarks>A definition that cannot be read stays NULL.</remarks>
	private async Task _LoadAsync(DbConnection connection, _Unit unit, CancellationToken cancellationToken)
	{
		string type = unit.Type switch { "PACKAGE" => "PACKAGE_SPEC", "TYPE" => "TYPE_SPEC", _ => unit.Type };
		unit.Create = await OracleCatalog._GetDdlAsync(connection, type, unit.Owner, unit.Name, cancellationToken).ConfigureAwait(false);
		if(unit.Create is null) { return; }

		if(unit.Type is "PACKAGE" or "TYPE")
		{
			unit.Body = await OracleCatalog._GetDdlAsync(connection, unit.Type + "_BODY", unit.Owner, unit.Name, cancellationToken).ConfigureAwait(false);
		}
		if(_Options.Privileges) { unit.Grants = await OracleCatalog._GetDependentDdlAsync(connection, "OBJECT_GRANT", unit.Owner, unit.Name, cancellationToken).ConfigureAwait(false); }
		if(unit.Type is not ("TABLE" or "VIEW" or "MATERIALIZED VIEW")) { return; }

		unit.Comments = await OracleCatalog._GetDependentDdlAsync(connection, "COMMENT", unit.Owner, unit.Name, cancellationToken).ConfigureAwait(false);
		if(_Options.Triggers)
		{
			foreach(object?[] i in await OracleCatalog._ReadAsync(connection, "SELECT owner, trigger_name FROM all_triggers WHERE table_owner = :o AND table_name = :t " +
																			  "AND base_object_type IN ('TABLE', 'VIEW') ORDER BY trigger_name", cancellationToken,
																  ("o", unit.Owner), ("t", unit.Name)).ConfigureAwait(false))
			{
				if(await OracleCatalog._GetDdlAsync(connection, "TRIGGER", OracleCatalog._String(i[0]), OracleCatalog._String(i[1])!, cancellationToken).ConfigureAwait(false) is string trigger)
				{
					unit.Triggers.Add(trigger);
				}
			}
		}
		if(unit.Type != "TABLE") { return; }

		unit.ForeignKeys = await OracleCatalog._GetDependentDdlAsync(connection, "REF_CONSTRAINT", unit.Owner, unit.Name, cancellationToken).ConfigureAwait(false);
		if(_Options.Indexes)
		{
			foreach(object?[] i in await OracleCatalog._ReadAsync(connection, "SELECT i.owner, i.index_name FROM all_indexes i WHERE i.table_owner = :o AND i.table_name = :t " +
																			  "AND i.index_type <> 'LOB' AND i.generated = 'N' AND NOT EXISTS (SELECT 1 FROM all_constraints c " +
																			  "WHERE c.owner = i.table_owner AND c.table_name = i.table_name AND c.index_name = i.index_name) " +
																			  "ORDER BY i.index_name", cancellationToken, ("o", unit.Owner), ("t", unit.Name)).ConfigureAwait(false))
			{
				if(await OracleCatalog._GetDdlAsync(connection, "INDEX", OracleCatalog._String(i[0]), OracleCatalog._String(i[1])!, cancellationToken).ConfigureAwait(false) is string index)
				{
					unit.Indexes.Add(index);
				}
			}
		}

		foreach(object?[] i in await OracleCatalog._ReadAsync(connection, "SELECT column_name, data_type FROM all_tab_cols WHERE owner = :o AND table_name = :t " +
																		  "AND virtual_column = 'NO' AND user_generated = 'YES' ORDER BY internal_column_id", cancellationToken,
															  ("o", unit.Owner), ("t", unit.Name)).ConfigureAwait(false))
		{
			unit.Columns.Add((OracleCatalog._String(i[0])!, _GetFormat(OracleCatalog._String(i[1]) ?? string.Empty)));
		}
		foreach(object?[] i in await OracleCatalog._ReadAsync(connection, "SELECT i.column_name, i.generation_type, c.default_on_null FROM all_tab_identity_cols i " +
																		  "JOIN all_tab_columns c ON c.owner = i.owner AND c.table_name = i.table_name AND c.column_name = i.column_name " +
																		  "WHERE i.owner = :o AND i.table_name = :t", cancellationToken,
															  ("o", unit.Owner), ("t", unit.Name)).ConfigureAwait(false))
		{
			string generation = (OracleCatalog._String(i[1]) ?? "ALWAYS");
			if((generation != "ALWAYS") && OracleCatalog._Bool(i[2])) { generation += " ON NULL"; }
			unit.Identity.Add((OracleCatalog._String(i[0])!, generation));
		}
	}


	/// <summary>Starts the read-only transaction in which the rows are read, so that they are consistent.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="tables">Tables.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the transaction.</returns>
	/// <remarks>A read-only transaction cannot read tables that have been changed by DDL shortly before it began
	///          (<c>ORA-01466</c>), so the tables are read without rows first; if one fails, the transaction starts again a
	///          second later.</remarks>
	private async Task<DbTransaction> _BeginSnapshotAsync(DbConnection connection, IReadOnlyList<_Unit> tables, CancellationToken cancellationToken)
	{
		for(int attempt = 1; ; attempt++)
		{
			DbTransaction rval = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
			try
			{
				await OracleCatalog._ExecuteAsync(connection, "SET TRANSACTION READ ONLY", cancellationToken).ConfigureAwait(false);
				foreach(_Unit i in tables)
				{
					await OracleCatalog._ReadAsync(connection, "SELECT 1 FROM " + _Catalog._Qualify(i.Owner, i.Name) + " WHERE 1 = 0", cancellationToken).ConfigureAwait(false);
				}
				return rval;
			}
			catch(Exception ex) when (OracleCatalog._IsError(ex, _TABLE_CHANGED) && (attempt < _SNAPSHOT_ATTEMPTS))
			{
				await rval.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
				await rval.DisposeAsync().ConfigureAwait(false);
			}
			catch
			{
				await rval.DisposeAsync().ConfigureAwait(false);
				throw;
			}
			await Task.Delay(1000, cancellationToken).ConfigureAwait(false);
		}
	}


	/// <summary>Writes the rows of a table.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="unit">Table.</param>
	/// <param name="writer">Writer.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the number of rows.</returns>
	private async Task<long> _WriteRowsAsync(DbConnection connection, _Unit unit, TextWriter writer, CancellationToken cancellationToken)
	{
		List<(string Name, char Format)> columns = unit.Columns.Where(m => m.Format != '\0').ToList();
		List<string> skipped = unit.Columns.Where(m => m.Format == '\0').Select(m => _Catalog._Quote(m.Name)).ToList();
		if(skipped.Count > 0)
		{
			await _WriteAsync(writer, "-- " + "oracle:export.skipped".LookUp("Columns of $table that are not exported: $columns", ("table", _Catalog._Quote(unit.Name)),
																			 ("columns", string.Join(", ", skipped))) + "\n").ConfigureAwait(false);
		}
		if(columns.Count == 0) { return 0; }

		string table = _Catalog._Quote(unit.Name);
		string into = (table + " (" + string.Join(", ", columns.Select(m => _Catalog._Quote(m.Name))) + ") VALUES (");
		int perInsert = Math.Max(1, _Options.RowsPerInsert);
		long rval = 0;
		int inStatement = 0, length = 0;

		await using DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = ("SELECT " + string.Join(", ", columns.Select(m => _GetExpression(_Catalog._Quote(m.Name), m.Format))) + " FROM " + _Catalog._Qualify(unit.Owner, unit.Name));
		if(cmd is OracleCommand ocmd)
		{
			ocmd.InitialLOBFetchSize = -1;
			ocmd.InitialLONGFetchSize = -1;
			ocmd.FetchSize = (4L * 1024L * 1024L);
		}

		StringBuilder text = new();
		async Task endAsync()
		{
			if(inStatement == 0) { return; }
			text.Append((perInsert > 1) ? "SELECT 1 FROM DUAL;\n" : string.Empty);
			await _WriteAsync(writer, text.ToString()).ConfigureAwait(false);
			text.Clear();
			inStatement = length = 0;
		}

		await using DbDataReader rd = await cmd.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
		object?[] values = new object?[columns.Count];
		while(await rd.ReadAsync(cancellationToken).ConfigureAwait(false))
		{
			for(int i = 0; i < values.Length; i++) { values[i] = (rd.IsDBNull(i) ? null : rd.GetValue(i)); }
			rval++;

			if(values.Select((m, n) => ((m is not null) && _IsLong(m, columns[n].Format))).Any(m => m))
			{
				await endAsync().ConfigureAwait(false);
				await _WriteAsync(writer, _GetBlock(into, columns, values)).ConfigureAwait(false);
				continue;
			}

			string row = (into + string.Join(", ", values.Select((m, n) => _GetLiteral(m, columns[n].Format))) + ")");
			if(perInsert == 1)
			{
				await _WriteAsync(writer, "INSERT INTO " + row + ";\n").ConfigureAwait(false);
				continue;
			}
			if(inStatement == 0) { text.Append("INSERT ALL\n"); }
			text.Append("    INTO ").Append(row).Append('\n');
			inStatement++;
			length += row.Length;
			if((inStatement >= perInsert) || (length >= _MAX_INSERT_LENGTH)) { await endAsync().ConfigureAwait(false); }
		}
		await endAsync().ConfigureAwait(false);
		if(rval > 0) { await _WriteAsync(writer, "COMMIT;\n\n").ConfigureAwait(false); }

		return rval;
	}


	/// <summary>Gets the PL/SQL block that inserts a row with long values.</summary>
	/// <param name="into">Table and columns, followed by <c>VALUES (</c>.</param>
	/// <param name="columns">Columns.</param>
	/// <param name="values">Values.</param>
	/// <returns>Returns the block with the line <c>/</c>.</returns>
	private static string _GetBlock(string into, List<(string Name, char Format)> columns, object?[] values)
	{
		StringBuilder declare = new("DECLARE\n"), body = new("BEGIN\n");
		List<string> literals = [];
		for(int i = 0; i < values.Length; i++)
		{
			char format = columns[i].Format;
			if((values[i] is not object value) || (!_IsLong(value, format)))
			{
				literals.Add(_GetLiteral(values[i], format));
				continue;
			}

			string v = ("v" + i.ToString(CultureInfo.InvariantCulture));
			switch(format)
			{
				case 'B':
					declare.Append("    ").Append(v).Append(" BLOB;\n");
					body.Append("    DBMS_LOB.CREATETEMPORARY(").Append(v).Append(", TRUE);\n");
					byte[] bytes = (byte[]) value;
					for(int j = 0; j < bytes.Length; j += _BINARY_PART)
					{
						body.Append("    DBMS_LOB.APPEND(").Append(v).Append(", TO_BLOB(HEXTORAW('").Append(Convert.ToHexString(bytes, j, Math.Min(_BINARY_PART, bytes.Length - j))).Append("')));\n");
					}
					literals.Add(v);
					break;
				case 'W':
					declare.Append("    ").Append(v).Append(" RAW(32767) := HEXTORAW('").Append(Convert.ToHexString((byte[]) value)).Append("');\n");
					literals.Add(v);
					break;
				default:
					bool national = (format == 'K');
					string text = (string) value;
					declare.Append("    ").Append(v).Append((format == 'G') ? " VARCHAR2(32767);\n" : (national ? " NCLOB;\n" : " CLOB;\n"));
					if(format != 'G') { body.Append("    DBMS_LOB.CREATETEMPORARY(").Append(v).Append(", TRUE);\n"); }
					for(int j = 0; j < text.Length; j += _TEXT_PART)
					{
						string part = _Text(text.Substring(j, Math.Min(_TEXT_PART, text.Length - j)), national);
						if(format == 'G') { body.Append("    ").Append(v).Append(" := ").Append(v).Append(" || ").Append(part).Append(";\n"); }
						else { body.Append("    DBMS_LOB.APPEND(").Append(v).Append(", ").Append(national ? "TO_NCLOB(" : "TO_CLOB(").Append(part).Append("));\n"); }
					}
					literals.Add((format == 'M') ? ("XMLTYPE(" + v + ")") : v);
					break;
			}
		}
		body.Append("    INSERT INTO ").Append(into).Append(string.Join(", ", literals)).Append(");\nEND;\n/\n");
		return declare.Append(body).ToString();
	}


	/// <summary>Writes the statements of one schema.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="schema">Schema.</param>
	/// <param name="units">Units of the schema.</param>
	/// <param name="setSchema">Determines if the schema is set with <c>ALTER SESSION SET CURRENT_SCHEMA</c>.</param>
	/// <param name="writer">Writer.</param>
	/// <param name="progress">Progress, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	private async Task _WriteSchemaAsync(DbConnection connection, string schema, List<_Unit> units, bool setSchema, TextWriter writer, IProgress<string>? progress,
										 CancellationToken cancellationToken)
	{
		if(setSchema)
		{
			await _WriteAsync(writer, "--\n-- " + "oracle:export.schema".LookUp("Schema $name", ("name", _Catalog._Quote(schema))) + "\n--\n\n" +
									  "ALTER SESSION SET CURRENT_SCHEMA = " + _Catalog._Quote(schema) + ";\n\n").ConfigureAwait(false);
		}
		foreach(_Unit i in units.Where(m => m.Create is null))
		{
			await _WriteAsync(writer, "-- " + "oracle:export.unreadable".LookUp("The definition of $name cannot be read.", ("name", _Catalog._Qualify(i.Owner, i.Name))) + "\n\n").ConfigureAwait(false);
		}
		units = units.Where(m => m.Create is not null).ToList();

		ILookup<string, string> dependencies = (await OracleCatalog._ReadAsync(connection, "SELECT name, type, referenced_name, referenced_type FROM all_dependencies " +
																						   "WHERE owner = :o AND referenced_owner = :o", cancellationToken, ("o", schema)).ConfigureAwait(false))
											   .Select(m => (Key: _Unit._GetKey(schema, OracleCatalog._String(m[0])!, OracleCatalog._String(m[1])!),
															 Referenced: _Unit._GetKey(schema, OracleCatalog._String(m[2])!, OracleCatalog._String(m[3])!)))
											   .ToLookup(m => m.Key, m => m.Referenced, StringComparer.Ordinal);
		List<_Unit> types = _Order(units.Where(m => m.Type == "TYPE").ToList(), dependencies);
		List<_Unit> tables = units.Where(m => m.Type is "SEQUENCE" or "TABLE").OrderBy(m => m.Type == "TABLE").ThenBy(m => m.Name, StringComparer.Ordinal).ToList();
		List<_Unit> code = _Order(units.Where(m => m.Type is not ("TYPE" or "SEQUENCE" or "TABLE")).OrderBy(m => Array.IndexOf(_Types, m.Type)).ThenBy(m => m.Name, StringComparer.Ordinal).ToList(),
								  dependencies);
		List<_Unit> all = [.. types, .. tables, .. code];

		if(_Options.Structure)
		{
			if(_Options.Drop)
			{
				StringBuilder drop = new();
				foreach(_Unit i in all.AsEnumerable().Reverse())
				{
					string statement = ("DROP " + i.Type + " " + _Catalog._Quote(i.Name) + i.Type switch { "TABLE" => " CASCADE CONSTRAINTS PURGE", "TYPE" => " FORCE", _ => string.Empty });
					drop.Append("BEGIN\n    EXECUTE IMMEDIATE ").Append(OracleCatalog._Literal(statement)).Append(";\nEXCEPTION\n    WHEN OTHERS THEN\n        IF SQLCODE NOT IN (")
						.Append(_DROP_CODES).Append(") THEN RAISE; END IF;\nEND;\n/\n");
				}
				if(drop.Length > 0) { await _WriteAsync(writer, drop.Append('\n').ToString()).ConfigureAwait(false); }
			}

			foreach(_Unit i in types.Concat(tables))
			{
				cancellationToken.ThrowIfCancellationRequested();
				await _WriteAsync(writer, i.Create + (i.Comments ?? string.Empty) + "\n").ConfigureAwait(false);
			}
		}

		if(_Options.Data)
		{
			foreach(_Unit i in tables.Where(m => m.Type == "TABLE"))
			{
				cancellationToken.ThrowIfCancellationRequested();
				progress?.Report("oracle:export.progress".LookUp("Exporting $name…", ("name", _Catalog._Qualify(i.Owner, i.Name))));
				string table = _Catalog._Quote(i.Name);
				StringBuilder before = new();
				foreach((string Column, string Generation) j in i.Identity.Where(m => m.Generation == "ALWAYS"))
				{
					before.Append("ALTER TABLE ").Append(table).Append(" MODIFY ").Append(_Catalog._Quote(j.Column)).Append(" GENERATED BY DEFAULT AS IDENTITY;\n");
				}
				if(before.Length > 0) { await _WriteAsync(writer, before.ToString()).ConfigureAwait(false); }

				await _WriteRowsAsync(connection, i, writer, cancellationToken).ConfigureAwait(false);

				StringBuilder after = new();
				foreach((string Column, string Generation) j in i.Identity)
				{
					after.Append("ALTER TABLE ").Append(table).Append(" MODIFY ").Append(_Catalog._Quote(j.Column)).Append(" GENERATED ").Append(j.Generation)
						 .Append(" AS IDENTITY (START WITH LIMIT VALUE);\n");
				}
				if(after.Length > 0) { await _WriteAsync(writer, after.Append('\n').ToString()).ConfigureAwait(false); }
			}
		}

		if(_Options.Structure)
		{
			foreach(_Unit i in tables.Where(m => m.Type == "TABLE"))
			{
				string text = (string.Concat(i.Indexes) + (i.ForeignKeys ?? string.Empty));
				if(text.Length > 0) { await _WriteAsync(writer, text + "\n").ConfigureAwait(false); }
			}
			foreach(_Unit i in code)
			{
				cancellationToken.ThrowIfCancellationRequested();
				await _WriteAsync(writer, i.Create + (i.Comments ?? string.Empty) + "\n").ConfigureAwait(false);
			}
			foreach(_Unit i in types.Concat(code).Where(m => m.Body is not null))
			{
				await _WriteAsync(writer, i.Body + "\n").ConfigureAwait(false);
			}
			foreach(string i in all.SelectMany(m => m.Triggers)) { await _WriteAsync(writer, i + "\n").ConfigureAwait(false); }
			foreach(_Unit i in all.Where(m => m.Grants is not null)) { await _WriteAsync(writer, i.Grants + "\n").ConfigureAwait(false); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the objects of a kind can be exported, and the folders of the kind with them.</summary>
	/// <param name="kind">Kind.</param>
	/// <returns>Returns TRUE for tables, views, materialized views, sequences, synonyms, functions, procedures, packages and
	///          types, and for users, roles, profiles and tablespaces.</returns>
	public static bool IsExportable(CatalogKind kind)
	{
		return (_FolderTypes.ContainsKey(kind.Key) || _ServerKinds.ContainsKey(kind.Key));
	}


	/// <summary>Gets if the user of a catalog may export users, roles, profiles and tablespaces.</summary>
	/// <param name="catalog">Catalog of an Oracle connection.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if the user may read the <c>DBA_</c> views, for example with the role <c>SELECT_CATALOG_ROLE</c>.</returns>
	/// <exception cref="ArgumentException">Thrown when the catalog is no Oracle catalog.</exception>
	public static async Task<bool> CanExportServerObjectsAsync(ICatalog catalog, CancellationToken cancellationToken = default)
	{
		return (await _OracleServerFolders._TryQueryAsync(OracleSecurity._Catalog(catalog), "SELECT 1 FROM dba_users WHERE ROWNUM = 1", cancellationToken).ConfigureAwait(false) is not null);
	}


	/// <summary>Gets if a user, role, profile or tablespace can be exported.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns TRUE for users and roles that Oracle does not maintain, profiles other than <c>DEFAULT</c> and the
	///          profiles that Oracle supplies (<c>ORA_…</c>), and tablespaces other than <c>SYSTEM</c>, <c>SYSAUX</c> and undo
	///          tablespaces; FALSE for other items.</returns>
	public static bool IsExportable(ICatalogItem item)
	{
		ArgumentNullException.ThrowIfNull(item);

		if((item is not OracleDictionaryItem dictionaryItem) || (!_ServerKinds.TryGetValue(item.Kind.Key, out string? type)) || item.Flags.HasFlag(CatalogItemFlag.SYSTEM)) { return false; }
		return type switch
		{
			"PROFILE" => ((item.Name != OracleProfileDefinition.DEFAULT) && (!item.Name.StartsWith("ORA_", StringComparison.Ordinal))),
			"TABLESPACE" => ((item.Name is not ("SYSTEM" or "SYSAUX")) && ((dictionaryItem._GetProperty("contents") as string) != "UNDO")),
			_ => true
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the catalog.</summary>
	public ICatalog Catalog
	{
		get { return _Catalog; }
	}


	/// <summary>Gets the options.</summary>
	public OracleExportOptions Options
	{
		get { return _Options; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Writes the export as an SQL script.</summary>
	/// <param name="writer">Writer; lines end with its <see cref="TextWriter.NewLine"/>.</param>
	/// <param name="progress">Progress that gets a text for each object, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task.</returns>
	public async Task WriteScriptAsync(TextWriter writer, IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(writer);

		await _Catalog.UseConnectionAsync(async (connection, n) =>
		{
			List<_Unit> units = await _CollectAsync(connection, n).ConfigureAwait(false);
			List<_ServerUnit> server = (_Options.Structure ? await _CollectServerAsync(connection, n).ConfigureAwait(false) : []);
			List<string> schemas = units.Select(m => m.Owner).Distinct(StringComparer.Ordinal).ToList();
			bool setSchema = (_Options.SetSchema || (schemas.Count > 1));

			await OracleCatalog._ExecuteAsync(connection, "BEGIN " +
														  "DBMS_METADATA.SET_TRANSFORM_PARAM(DBMS_METADATA.SESSION_TRANSFORM, 'SQLTERMINATOR', TRUE); " +
														  "DBMS_METADATA.SET_TRANSFORM_PARAM(DBMS_METADATA.SESSION_TRANSFORM, 'PRETTY', TRUE); " +
														  "DBMS_METADATA.SET_TRANSFORM_PARAM(DBMS_METADATA.SESSION_TRANSFORM, 'SEGMENT_ATTRIBUTES', " + (_Options.Storage ? "TRUE" : "FALSE") + "); " +
														  "DBMS_METADATA.SET_TRANSFORM_PARAM(DBMS_METADATA.SESSION_TRANSFORM, 'CONSTRAINTS_AS_ALTER', FALSE); " +
														  "DBMS_METADATA.SET_TRANSFORM_PARAM(DBMS_METADATA.SESSION_TRANSFORM, 'REF_CONSTRAINTS', FALSE); " +
														  "DBMS_METADATA.SET_TRANSFORM_PARAM(DBMS_METADATA.SESSION_TRANSFORM, 'EMIT_SCHEMA', FALSE); " +
														  "END;", n).ConfigureAwait(false);
			DbTransaction? transaction = null;
			try
			{
				if(_Options.Data && units.Any(m => m.Type == "TABLE")) { transaction = await _BeginSnapshotAsync(connection, units.Where(m => m.Type == "TABLE").ToList(), n).ConfigureAwait(false); }

				foreach(_Unit i in units)
				{
					n.ThrowIfCancellationRequested();
					progress?.Report("oracle:export.progress.read".LookUp("Reading $name…", ("name", _Catalog._Qualify(i.Owner, i.Name))));
					await _LoadAsync(connection, i, n).ConfigureAwait(false);
				}
				foreach(_ServerUnit i in server)
				{
					n.ThrowIfCancellationRequested();
					progress?.Report("oracle:export.progress.read".LookUp("Reading $name…", ("name", _Catalog._Quote(i.Name))));
					await _LoadServerAsync(connection, i, n).ConfigureAwait(false);
				}

				string header = ((schemas.Count > 0) ? "oracle:export.header".LookUp("Oracle export of $schemas", ("schemas", string.Join(", ", schemas.Select(_Catalog._Quote))))
													 : "oracle:export.header.server".LookUp("Oracle export of users, roles, profiles and tablespaces"));
				await _WriteAsync(writer, "-- " + header + "\n" +
										  "-- " + "oracle:export.server".LookUp("Server version $version", ("version", connection.ServerVersion)) + "\n" +
										  "-- " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + "\n\n" +
										  "SET DEFINE OFF\n\n").ConfigureAwait(false);
				if(server.Count > 0) { await _WriteServerAsync(server, writer, n).ConfigureAwait(false); }
				foreach(string i in schemas)
				{
					await _WriteSchemaAsync(connection, i, units.Where(m => m.Owner == i).ToList(), setSchema, writer, progress, n).ConfigureAwait(false);
				}
				if(server.Count > 0) { await _WriteObjectGrantsAsync(server, units, writer).ConfigureAwait(false); }
				await writer.FlushAsync(n).ConfigureAwait(false);
			}
			finally
			{
				if(transaction is not null)
				{
					try { await transaction.CommitAsync(CancellationToken.None).ConfigureAwait(false); } catch(DbException) {}
					await transaction.DisposeAsync().ConfigureAwait(false);
				}
				try { await OracleCatalog._ExecuteAsync(connection, _METADATA_DEFAULTS, CancellationToken.None).ConfigureAwait(false); } catch(DbException) {}
			}
		}, cancellationToken).ConfigureAwait(false);
	}


	/// <summary>Gets the export as an SQL script.</summary>
	/// <param name="progress">Progress that gets a text for each object, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the script; lines end with <c>\n</c>.</returns>
	public async Task<string> GetScriptAsync(IProgress<string>? progress = null, CancellationToken cancellationToken = default)
	{
		using StringWriter rval = new(CultureInfo.InvariantCulture) { NewLine = "\n" };
		await WriteScriptAsync(rval, progress, cancellationToken).ConfigureAwait(false);

		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Unit                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class describes an exported object with its statements.</summary>
	/// <param name="owner">Owner.</param>
	/// <param name="name">Name.</param>
	/// <param name="type">Object type of <c>ALL_OBJECTS</c>.</param>
	private sealed class _Unit(string owner, string name, string type)
	{
		/// <summary>Gets the key of an object.</summary>
		/// <param name="owner">Owner.</param>
		/// <param name="name">Name.</param>
		/// <param name="type">Object type; bodies count as their units.</param>
		/// <returns>Returns the key.</returns>
		internal static string _GetKey(string owner, string name, string type)
		{
			return (owner + "\0" + name + "\0" + type switch { "PACKAGE BODY" => "PACKAGE", "TYPE BODY" => "TYPE", _ => type });
		}


		/// <summary>Gets the owner.</summary>
		public string Owner { get; } = owner;

		/// <summary>Gets the name.</summary>
		public string Name { get; } = name;

		/// <summary>Gets the object type.</summary>
		public string Type { get; } = type;

		/// <summary>Gets the key.</summary>
		public string Key { get; } = _GetKey(owner, name, type);

		/// <summary>Gets or sets the statement that creates the object, NULL if it cannot be read.</summary>
		public string? Create { get; set; }

		/// <summary>Gets or sets the body of a package or type, NULL for none.</summary>
		public string? Body { get; set; }

		/// <summary>Gets or sets the comments, NULL for none.</summary>
		public string? Comments { get; set; }

		/// <summary>Gets or sets the foreign keys of a table, NULL for none.</summary>
		public string? ForeignKeys { get; set; }

		/// <summary>Gets or sets the privileges, NULL for none.</summary>
		public string? Grants { get; set; }

		/// <summary>Gets the indexes of a table.</summary>
		public List<string> Indexes { get; } = [];

		/// <summary>Gets the triggers of a table or view.</summary>
		public List<string> Triggers { get; } = [];

		/// <summary>Gets the columns of a table with their formats.</summary>
		public List<(string Name, char Format)> Columns { get; } = [];

		/// <summary>Gets the identity columns of a table with their generation (<c>ALWAYS</c>, <c>BY DEFAULT</c>,
		///          <c>BY DEFAULT ON NULL</c>).</summary>
		public List<(string Column, string Generation)> Identity { get; } = [];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _ServerUnit                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class describes an exported user, role, profile or tablespace with its statements.</summary>
	/// <param name="type">Type: <c>USER</c>, <c>ROLE</c>, <c>PROFILE</c> or <c>TABLESPACE</c>.</param>
	/// <param name="name">Name.</param>
	private sealed class _ServerUnit(string type, string name)
	{
		/// <summary>Gets the type.</summary>
		public string Type { get; } = type;

		/// <summary>Gets the name.</summary>
		public string Name { get; } = name;

		/// <summary>Gets or sets the statement that creates the object, NULL if it cannot be read.</summary>
		public string? Create { get; set; }

		/// <summary>Gets or sets if the user or role has a password whose hash cannot be read.</summary>
		public bool NoPassword { get; set; }

		/// <summary>Gets or sets the quotas of a user, NULL for none.</summary>
		public string? Quotas { get; set; }

		/// <summary>Gets or sets the roles granted to a user or role, NULL for none.</summary>
		public string? RoleGrants { get; set; }

		/// <summary>Gets or sets the system privileges of a user or role, NULL for none.</summary>
		public string? SystemGrants { get; set; }

		/// <summary>Gets or sets the default roles of a user, NULL for none.</summary>
		public string? DefaultRoles { get; set; }

		/// <summary>Gets the statements that grant the object privileges of a user or role.</summary>
		public List<string> ObjectGrants { get; } = [];
	}
}
