namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class describes the dialect of Transact-SQL for the auto completion: <c>APPLY</c> and <c>PIVOT</c>,
///          <c>OFFSET … FETCH NEXT</c> instead of <c>LIMIT</c>, <c>EXEC</c>, <c>BEGIN TRAN</c> and the DDL statements of SQL
///          Server.</summary>
internal sealed class _SqlServerCompletionDialect: SqlCompletionDialect
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords that follow a table in the FROM clause.</summary>
	private static readonly IReadOnlyList<string> _FromFollow =
	[
		"WHERE", "JOIN", "INNER JOIN", "LEFT JOIN", "LEFT OUTER JOIN", "RIGHT JOIN", "RIGHT OUTER JOIN", "FULL OUTER JOIN", "CROSS JOIN",
		"CROSS APPLY", "OUTER APPLY", "PIVOT", "UNPIVOT", "WITH", "TABLESAMPLE", "FOR SYSTEM_TIME", "GROUP BY", "HAVING", "ORDER BY", "OPTION"
	];

	/// <summary>Keywords that combine queries.</summary>
	private static readonly IReadOnlyList<string> _QueryEnd = ["UNION", "UNION ALL", "EXCEPT", "INTERSECT"];

	/// <summary>Keywords that limit the rows of a query.</summary>
	private static readonly IReadOnlyList<string> _RowLimit = ["OFFSET", "FETCH NEXT"];

	/// <summary>Words that start an expression.</summary>
	private static readonly IReadOnlyList<string> _ExpressionStart = ["INSERTED", "DELETED", "IDENTITYCOL", "ROWGUIDCOL"];

	/// <summary>Keywords that are always followed by certain keywords.</summary>
	private static readonly IReadOnlyDictionary<string, string[]> _Following = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
	{
		["WITHIN"] = ["GROUP"],
		["FETCH"] = ["NEXT", "FIRST"],
		["MERGE"] = ["INTO"],
		["APPLY"] = [],
		["WAITFOR"] = ["DELAY", "TIME"]
	};

	/// <summary>Kinds of objects after <c>CREATE</c>.</summary>
	private static readonly IReadOnlyList<string> _CreateKinds =
	[
		"TABLE", "VIEW", "INDEX", "UNIQUE INDEX", "CLUSTERED INDEX", "NONCLUSTERED INDEX", "UNIQUE CLUSTERED INDEX", "UNIQUE NONCLUSTERED INDEX",
		"CLUSTERED COLUMNSTORE INDEX", "NONCLUSTERED COLUMNSTORE INDEX", "XML INDEX", "PRIMARY XML INDEX", "SPATIAL INDEX", "FULLTEXT INDEX",
		"PROCEDURE", "PROC", "FUNCTION", "TRIGGER", "SCHEMA", "SEQUENCE", "SYNONYM", "TYPE", "STATISTICS", "DATABASE", "LOGIN", "USER", "ROLE",
		"APPLICATION ROLE", "SERVER ROLE", "CREDENTIAL", "DATABASE SCOPED CREDENTIAL", "PARTITION FUNCTION", "PARTITION SCHEME",
		"FULLTEXT CATALOG", "XML SCHEMA COLLECTION", "ASSEMBLY", "MASTER KEY", "CERTIFICATE", "SYMMETRIC KEY", "ASYMMETRIC KEY",
		"SECURITY POLICY", "EXTERNAL TABLE", "EXTERNAL DATA SOURCE", "EXTERNAL FILE FORMAT", "OR ALTER"
	];

	/// <summary>Kinds of objects after <c>CREATE OR ALTER</c>.</summary>
	private static readonly IReadOnlyList<string> _CreateOrAlterKinds = ["VIEW", "PROCEDURE", "PROC", "FUNCTION", "TRIGGER"];

	/// <summary>Kinds of objects after <c>DROP</c>.</summary>
	private static readonly IReadOnlyList<string> _DropKinds =
	[
		"TABLE", "TABLE IF EXISTS", "VIEW", "VIEW IF EXISTS", "INDEX", "INDEX IF EXISTS", "PROCEDURE", "PROCEDURE IF EXISTS", "PROC",
		"FUNCTION", "FUNCTION IF EXISTS", "TRIGGER", "TRIGGER IF EXISTS", "SCHEMA", "SEQUENCE", "SYNONYM", "TYPE", "STATISTICS", "DATABASE",
		"LOGIN", "USER", "ROLE", "APPLICATION ROLE", "SERVER ROLE", "CREDENTIAL", "DATABASE SCOPED CREDENTIAL", "PARTITION FUNCTION",
		"PARTITION SCHEME", "FULLTEXT CATALOG", "FULLTEXT INDEX ON", "XML SCHEMA COLLECTION", "ASSEMBLY", "MASTER KEY", "CERTIFICATE",
		"SYMMETRIC KEY", "ASYMMETRIC KEY", "SECURITY POLICY", "EXTERNAL TABLE", "EXTERNAL DATA SOURCE", "EXTERNAL FILE FORMAT"
	];

	/// <summary>Kinds of objects after <c>ALTER</c>.</summary>
	private static readonly IReadOnlyList<string> _AlterKinds =
	[
		"TABLE", "VIEW", "INDEX", "INDEX ALL ON", "PROCEDURE", "PROC", "FUNCTION", "TRIGGER", "SCHEMA", "SEQUENCE", "DATABASE", "LOGIN",
		"USER", "ROLE", "APPLICATION ROLE", "SERVER ROLE", "AUTHORIZATION ON", "PARTITION FUNCTION", "PARTITION SCHEME", "FULLTEXT CATALOG",
		"FULLTEXT INDEX ON", "XML SCHEMA COLLECTION", "ASSEMBLY", "MASTER KEY", "CERTIFICATE", "SECURITY POLICY", "DATABASE SCOPED CONFIGURATION"
	];

	/// <summary>Actions after <c>ALTER TABLE name</c>.</summary>
	private static readonly IReadOnlyList<string> _AlterTableActions =
	[
		"ADD", "ALTER COLUMN", "DROP COLUMN", "DROP CONSTRAINT", "DROP PERIOD FOR SYSTEM_TIME", "ADD PERIOD FOR SYSTEM_TIME",
		"WITH CHECK ADD", "WITH NOCHECK ADD", "CHECK CONSTRAINT", "NOCHECK CONSTRAINT", "WITH CHECK CHECK CONSTRAINT", "ENABLE TRIGGER",
		"DISABLE TRIGGER", "SWITCH TO", "SWITCH PARTITION", "REBUILD", "REBUILD PARTITION", "SET"
	];

	/// <summary>Keywords after <c>ALTER TABLE name ADD</c>.</summary>
	private static readonly IReadOnlyList<string> _AlterTableAddKeywords = ["CONSTRAINT", "PRIMARY KEY", "UNIQUE", "FOREIGN KEY", "CHECK", "DEFAULT", "INDEX", "PERIOD FOR SYSTEM_TIME"];

	/// <summary>Keywords after <c>BEGIN</c>.</summary>
	private static readonly IReadOnlyList<string> _BeginKeywords = ["TRAN", "TRANSACTION", "DISTRIBUTED TRANSACTION", "TRY", "CATCH"];

	/// <summary>Verbs that call a procedure.</summary>
	private static readonly IReadOnlyList<string> _CallVerbs = ["EXEC", "EXECUTE"];

	/// <summary>Privileges after <c>GRANT</c>, <c>DENY</c> and <c>REVOKE</c>.</summary>
	private static readonly IReadOnlyList<string> _Privileges =
	[
		"SELECT", "INSERT", "UPDATE", "DELETE", "EXECUTE", "REFERENCES", "ALTER", "CONTROL", "TAKE OWNERSHIP", "VIEW DEFINITION",
		"VIEW CHANGE TRACKING", "ALL", "CONNECT", "CREATE TABLE", "CREATE VIEW", "CREATE PROCEDURE", "CREATE FUNCTION", "CREATE SCHEMA",
		"CREATE TYPE", "CREATE SEQUENCE", "CREATE SYNONYM", "SHOWPLAN", "VIEW DATABASE STATE", "VIEW SERVER STATE", "ALTER ANY SCHEMA",
		"IMPERSONATE"
	];

	/// <summary>Words that are offered although they are no keywords of the language.</summary>
	private static readonly IReadOnlySet<string> _Words = new HashSet<string>(
	[
		"COLUMNSTORE", "XML", "SPATIAL", "FULLTEXT", "CATALOG", "COLLECTION", "ASSEMBLY", "MASTER", "CERTIFICATE", "SYMMETRIC",
		"ASYMMETRIC", "SECURITY", "POLICY", "SCOPED", "CREDENTIAL", "SERVER", "APPLICATION", "SCHEME", "DATA", "FORMAT", "CONFIGURATION",
		"SWITCH", "REBUILD", "CONTROL", "OWNERSHIP", "TAKE", "DEFINITION", "TRACKING", "CHANGE", "SHOWPLAN", "STATE", "IMPERSONATE",
		"CONNECT", "TIME"
	], StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the instance.</summary>
	internal static _SqlServerCompletionDialect Instance
	{
		get;
	} = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlCompletionDialect                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override IReadOnlyList<string> FromFollow
	{
		get { return _FromFollow; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> QueryEnd
	{
		get { return _QueryEnd; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> RowLimit
	{
		get { return _RowLimit; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> ExpressionStart
	{
		get { return _ExpressionStart; }
	}


	/// <inheritdoc/>
	public override IReadOnlyDictionary<string, string[]> Following
	{
		get { return _Following; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> CreateKinds
	{
		get { return _CreateKinds; }
	}


	/// <inheritdoc/>
	/// <remarks>Transact-SQL has <c>CREATE OR ALTER</c> instead of <c>CREATE OR REPLACE</c>.</remarks>
	public override IReadOnlyList<string> CreateOrReplaceKinds
	{
		get { return _CreateOrAlterKinds; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> DropKinds
	{
		get { return _DropKinds; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> AlterKinds
	{
		get { return _AlterKinds; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> AlterTableActions
	{
		get { return _AlterTableActions; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> AlterTableAddKeywords
	{
		get { return _AlterTableAddKeywords; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> BeginKeywords
	{
		get { return _BeginKeywords; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> CallVerbs
	{
		get { return _CallVerbs; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> Privileges
	{
		get { return _Privileges; }
	}


	/// <inheritdoc/>
	public override IReadOnlySet<string> Words
	{
		get { return _Words; }
	}
}
