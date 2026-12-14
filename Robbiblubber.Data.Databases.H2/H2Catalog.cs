namespace Robbiblubber.Data.Databases.H2;

using System.Data.Common;
using System.Text.RegularExpressions;

using Robbiblubber.Data.Databases.Remote;



/// <summary>This class implements the catalog of an H2 2.x database.</summary>
/// <remarks><para>The catalog reads <c>INFORMATION_SCHEMA</c>. The root item is the server (<see cref="H2ServerItem"/>) with the
///          schemas (<see cref="H2SchemaItem"/>); <c>INFORMATION_SCHEMA</c> comes last and is loaded on demand. A schema has folders
///          for tables, views, sequences, functions, procedures and domains (types).</para>
///          <para>Definitions come from H2: tables and views from <c>SCRIPT NODATA … TABLE</c>, other objects from
///          <c>DB_OBJECT_SQL</c>.</para></remarks>
public sealed class H2Catalog: CatalogBase
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the system schema.</summary>
	private const string _SYSTEM_SCHEMA = "INFORMATION_SCHEMA";

	/// <summary>Pattern of a quoted name in a script, with or without schema.</summary>
	private const string _QUOTED_NAME = "(?:\"(?:[^\"]|\"\")*\"\\.?)+";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	public H2Catalog(IDbProvider provider): base(provider)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Determines if a schema is the system schema.</summary>
	/// <param name="schema">Schema name.</param>
	/// <returns>Returns TRUE for <c>INFORMATION_SCHEMA</c>, otherwise FALSE.</returns>
	internal static bool _IsSystemSchema(string? schema)
	{
		return string.Equals(schema, _SYSTEM_SCHEMA, StringComparison.Ordinal);
	}


	/// <summary>Gets a name as H2 writes it in scripts: always in double quotes.</summary>
	/// <param name="parts">Name parts.</param>
	/// <returns>Returns the quoted name.</returns>
	internal static string _ScriptName(params string[] parts)
	{
		return string.Join(".", parts.Select(m => "\"" + m.Replace("\"", "\"\"") + "\""));
	}


	/// <summary>Gets a text as SQL string literal.</summary>
	/// <param name="value">Text.</param>
	/// <returns>Returns the literal.</returns>
	internal static string _Literal(string value)
	{
		return H2Language.Instance.FormatLiteral(value);
	}


	/// <summary>Tidies a statement of a script for a definition: <c>FORCE</c> and <c>NOCHECK</c> are removed and a semicolon is
	///          appended.</summary>
	/// <param name="statement">Statement.</param>
	/// <returns>Returns the statement.</returns>
	internal static string _Tidy(string statement)
	{
		string rval = Regex.Replace(statement.Trim().TrimEnd(';'), "^CREATE\\s+FORCE\\s+", "CREATE ", RegexOptions.IgnoreCase);
		rval = Regex.Replace(rval, "\\s+NOCHECK$", string.Empty, RegexOptions.IgnoreCase);
		return (rval.Replace("\r\n", "\n") + ";");
	}


	/// <summary>Gets the statements of a table script that belong to a table or view.</summary>
	/// <param name="statements">Statements of <c>SCRIPT</c>.</param>
	/// <param name="schema">Schema name.</param>
	/// <param name="table">Table or view name.</param>
	/// <returns>Returns the statements, tidied (<see cref="_Tidy"/>): <c>CREATE TABLE</c> or <c>CREATE VIEW</c>, constraints,
	///          indexes, triggers and comments.</returns>
	internal static IReadOnlyList<string> _FilterScript(IEnumerable<string> statements, string schema, string table)
	{
		string name = Regex.Escape(_ScriptName(schema, table));
		Regex[] patterns =
		[
			new($"^CREATE\\s+(?:[A-Z_]+\\s+)*(?:TABLE|VIEW)\\s+{name}(?:\\s|\\(|$)", RegexOptions.Singleline),
			new($"^ALTER\\s+TABLE\\s+{name}\\s", RegexOptions.Singleline),
			new($"^CREATE\\s+(?:[A-Z_]+\\s+)*INDEX\\s+{_QUOTED_NAME}\\s+ON\\s+{name}\\s*\\(", RegexOptions.Singleline),
			new($"^CREATE\\s+(?:FORCE\\s+)?TRIGGER\\s+{_QUOTED_NAME}\\s+.+?\\s+ON\\s+{name}\\s", RegexOptions.Singleline),
			new($"^COMMENT\\s+ON\\s+(?:TABLE|VIEW|COLUMN)\\s+{name}(?:\\s|\\.)", RegexOptions.Singleline)
		];

		return statements.Select(m => m.Trim()).Where(m => (!m.StartsWith("--", StringComparison.Ordinal)) && patterns.Any(n => n.IsMatch(m))).Select(_Tidy).ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Reads the rows of a query on the catalog connection.</summary>
	/// <param name="sql">Query.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows.</returns>
	internal Task<List<_H2Row>> _QueryAsync(string sql, CancellationToken cancellationToken)
	{
		return UseConnectionAsync((m, n) => _H2Row._ReadAsync(m, sql, n), cancellationToken);
	}


	/// <summary>Reads the current schema of the catalog connection.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the schema, NULL if it cannot be read.</returns>
	internal async Task<string?> _GetCurrentSchemaAsync(CancellationToken cancellationToken)
	{
		try
		{
			return (await _QueryAsync("SELECT CURRENT_SCHEMA AS S", cancellationToken).ConfigureAwait(false)).FirstOrDefault()?._Text("S");
		}
		catch(DbException) { return null; }
	}


	/// <summary>Reads the schemas.</summary>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the schemas with the columns <c>SCHEMA_NAME</c>, <c>SCHEMA_OWNER</c> and <c>REMARKS</c>.</returns>
	internal Task<List<_H2Row>> _GetSchemasAsync(CancellationToken cancellationToken)
	{
		return _QueryAsync("SELECT SCHEMA_NAME, SCHEMA_OWNER, REMARKS FROM INFORMATION_SCHEMA.SCHEMATA ORDER BY SCHEMA_NAME", cancellationToken);
	}


	/// <summary>Reads the tables and views of a schema.</summary>
	/// <param name="schema">Schema name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows of <c>INFORMATION_SCHEMA.TABLES</c>.</returns>
	internal Task<List<_H2Row>> _GetTablesAsync(string schema, CancellationToken cancellationToken)
	{
		return _QueryAsync("SELECT TABLE_NAME, TABLE_TYPE, STORAGE_TYPE, ROW_COUNT_ESTIMATE, REMARKS FROM INFORMATION_SCHEMA.TABLES " +
						   $"WHERE TABLE_SCHEMA = {_Literal(schema)} ORDER BY TABLE_NAME", cancellationToken);
	}


	/// <summary>Reads the sequences of a schema.</summary>
	/// <param name="schema">Schema name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows of <c>INFORMATION_SCHEMA.SEQUENCES</c>.</returns>
	internal Task<List<_H2Row>> _GetSequencesAsync(string schema, CancellationToken cancellationToken)
	{
		return _QueryAsync("SELECT SEQUENCE_NAME, DATA_TYPE, START_VALUE, MINIMUM_VALUE, MAXIMUM_VALUE, INCREMENT, CYCLE_OPTION, BASE_VALUE, CACHE, REMARKS " +
						   $"FROM INFORMATION_SCHEMA.SEQUENCES WHERE SEQUENCE_SCHEMA = {_Literal(schema)} ORDER BY SEQUENCE_NAME", cancellationToken);
	}


	/// <summary>Reads the functions, procedures and aggregates of a schema.</summary>
	/// <param name="schema">Schema name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows of <c>INFORMATION_SCHEMA.ROUTINES</c>, one per overload.</returns>
	internal Task<List<_H2Row>> _GetRoutinesAsync(string schema, CancellationToken cancellationToken)
	{
		return _QueryAsync("SELECT ROUTINE_NAME, ROUTINE_TYPE, DATA_TYPE, EXTERNAL_NAME, IS_DETERMINISTIC, REMARKS FROM INFORMATION_SCHEMA.ROUTINES " +
						   $"WHERE ROUTINE_SCHEMA = {_Literal(schema)} ORDER BY ROUTINE_NAME, SPECIFIC_NAME", cancellationToken);
	}


	/// <summary>Reads the domains of a schema.</summary>
	/// <param name="schema">Schema name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the rows of <c>INFORMATION_SCHEMA.DOMAINS</c> with the data type as written in SQL.</returns>
	internal Task<List<_H2Row>> _GetDomainsAsync(string schema, CancellationToken cancellationToken)
	{
		return _QueryAsync("SELECT DOMAIN_NAME, DATA_TYPE_SQL(DOMAIN_SCHEMA, DOMAIN_NAME, 'DOMAIN', DTD_IDENTIFIER) AS DATA_TYPE, DOMAIN_DEFAULT, REMARKS " +
						   $"FROM INFORMATION_SCHEMA.DOMAINS WHERE DOMAIN_SCHEMA = {_Literal(schema)} ORDER BY DOMAIN_NAME", cancellationToken);
	}


	/// <summary>Gets the statements of the definition of a table or view, from <c>SCRIPT NODATA … TABLE</c>.</summary>
	/// <param name="schema">Schema name.</param>
	/// <param name="table">Table or view name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statements (<see cref="_FilterScript"/>).</returns>
	internal async Task<IReadOnlyList<string>> _ScriptAsync(string schema, string table, CancellationToken cancellationToken)
	{
		List<_H2Row> rows = await _QueryAsync("SCRIPT NODATA NOPASSWORDS NOSETTINGS TABLE " + _ScriptName(schema, table), cancellationToken).ConfigureAwait(false);
		return _FilterScript(rows.Select(m => m._Text("SCRIPT") ?? string.Empty), schema, table);
	}


	/// <summary>Gets the statement that creates an object, from <c>DB_OBJECT_SQL</c>.</summary>
	/// <param name="type">Object type, for example <c>SEQUENCE</c>, <c>ROUTINE</c>, <c>DOMAIN</c>, <c>TRIGGER</c> or
	///                    <c>INDEX</c>.</param>
	/// <param name="schema">Schema name.</param>
	/// <param name="name">Object name.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the statement, tidied (<see cref="_Tidy"/>); NULL if H2 does not return one.</returns>
	internal async Task<string?> _ObjectSqlAsync(string type, string schema, string name, CancellationToken cancellationToken)
	{
		List<_H2Row> rows = await _QueryAsync($"SELECT DB_OBJECT_SQL({_Literal(type)}, {_Literal(schema)}, {_Literal(name)}) AS SQL", cancellationToken).ConfigureAwait(false);
		return ((rows.FirstOrDefault()?._Text("SQL") is string sql) ? _Tidy(sql) : null);
	}


	/// <summary>Gets the qualified name of an object.</summary>
	/// <param name="parts">Name parts, for example schema and table.</param>
	/// <returns>Returns the qualified name, quoted where needed.</returns>
	internal string _Qualify(params string[] parts)
	{
		return H2Language.Instance.QuoteQualifiedName(parts);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the provider: the H2 provider or, if H2 is a guest, the guest.</summary>
	public new RemoteProviderBase Provider
	{
		get { return (RemoteProviderBase) base.Provider; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogBase                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Names are compared case-sensitively, as H2 does for quoted names.</remarks>
	protected override StringComparer _NameComparer
	{
		get { return StringComparer.Ordinal; }
	}


	/// <inheritdoc/>
	protected override IReadOnlyList<ICatalogItem> _CreateItems()
	{
		return [new H2ServerItem(this)];
	}


	/// <inheritdoc/>
	public override void Invalidate()
	{
		_ResetItems();
		base.Invalidate();
	}
}
