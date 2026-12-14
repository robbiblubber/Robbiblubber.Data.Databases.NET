namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class describes the dialect of Oracle for the auto completion: hierarchical queries, <c>FETCH FIRST</c>
///          instead of <c>LIMIT</c>, <c>MINUS</c>, PL/SQL blocks, sequences and the DDL statements of Oracle.</summary>
internal sealed class _OracleCompletionDialect: SqlCompletionDialect
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Keywords that follow a table in the FROM clause.</summary>
	private static readonly IReadOnlyList<string> _FromFollow =
	[
		"WHERE", "JOIN", "INNER JOIN", "LEFT JOIN", "LEFT OUTER JOIN", "RIGHT JOIN", "RIGHT OUTER JOIN", "FULL OUTER JOIN", "CROSS JOIN",
		"NATURAL JOIN", "CROSS APPLY", "OUTER APPLY", "PARTITION", "SAMPLE", "PIVOT", "UNPIVOT"
	];

	/// <summary>Keywords that combine queries.</summary>
	private static readonly IReadOnlyList<string> _QueryEnd = ["UNION", "UNION ALL", "MINUS", "INTERSECT", "EXCEPT"];

	/// <summary>Keywords that limit the rows of a query.</summary>
	private static readonly IReadOnlyList<string> _RowLimit = ["FETCH FIRST", "OFFSET"];

	/// <summary>Pseudo columns and other words that start an expression.</summary>
	private static readonly IReadOnlyList<string> _ExpressionStart =
	[
		"ROWNUM", "ROWID", "LEVEL", "ORA_ROWSCN", "CONNECT_BY_ROOT", "CONNECT_BY_ISLEAF", "CONNECT_BY_ISCYCLE", "TRUE", "FALSE"
	];

	/// <summary>Date and time fields of <c>EXTRACT</c>.</summary>
	private static readonly IReadOnlyList<string> _DateTimeFields =
	[
		"YEAR", "MONTH", "DAY", "HOUR", "MINUTE", "SECOND", "TIMEZONE_HOUR", "TIMEZONE_MINUTE", "TIMEZONE_REGION", "TIMEZONE_ABBR"
	];

	/// <summary>Keywords that are always followed by certain keywords.</summary>
	private static readonly IReadOnlyDictionary<string, string[]> _Following = new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
	{
		["WITHIN"] = ["GROUP"],
		["CONNECT"] = ["BY"],
		["START"] = ["WITH"],
		["SIBLINGS"] = ["BY"],
		["ORDER"] = ["BY", "SIBLINGS BY"],
		["FETCH"] = ["FIRST", "NEXT"],
		["MINUS"] = ["SELECT", "ALL"],
		["MERGE"] = ["INTO"],
		["PURGE"] = ["TABLE", "INDEX", "RECYCLEBIN", "USER_RECYCLEBIN"],
		["FLASHBACK"] = ["TABLE"]
	};

	/// <summary>Kinds of objects after <c>CREATE</c>.</summary>
	private static readonly IReadOnlyList<string> _CreateKinds =
	[
		"TABLE", "GLOBAL TEMPORARY TABLE", "VIEW", "MATERIALIZED VIEW", "INDEX", "UNIQUE INDEX", "BITMAP INDEX", "SEQUENCE", "SYNONYM",
		"PUBLIC SYNONYM", "PROCEDURE", "FUNCTION", "PACKAGE", "PACKAGE BODY", "TRIGGER", "TYPE", "TYPE BODY", "USER", "ROLE", "DIRECTORY",
		"DATABASE LINK", "OR REPLACE"
	];

	/// <summary>Kinds of objects after <c>CREATE OR REPLACE</c>.</summary>
	private static readonly IReadOnlyList<string> _CreateOrReplaceKinds =
	[
		"VIEW", "FORCE VIEW", "PROCEDURE", "FUNCTION", "PACKAGE", "PACKAGE BODY", "TRIGGER", "TYPE", "TYPE BODY", "SYNONYM", "PUBLIC SYNONYM",
		"DIRECTORY", "EDITIONABLE", "NONEDITIONABLE"
	];

	/// <summary>Kinds of objects after <c>DROP</c>.</summary>
	private static readonly IReadOnlyList<string> _DropKinds =
	[
		"TABLE", "VIEW", "MATERIALIZED VIEW", "INDEX", "SEQUENCE", "SYNONYM", "PUBLIC SYNONYM", "PROCEDURE", "FUNCTION", "PACKAGE",
		"PACKAGE BODY", "TRIGGER", "TYPE", "TYPE BODY", "USER", "ROLE", "DIRECTORY", "DATABASE LINK"
	];

	/// <summary>Kinds of objects after <c>ALTER</c>.</summary>
	private static readonly IReadOnlyList<string> _AlterKinds =
	[
		"TABLE", "VIEW", "MATERIALIZED VIEW", "INDEX", "SEQUENCE", "PROCEDURE", "FUNCTION", "PACKAGE", "TRIGGER", "TYPE", "SYNONYM", "USER",
		"SESSION", "SYSTEM"
	];

	/// <summary>Actions after <c>ALTER TABLE name</c>.</summary>
	private static readonly IReadOnlyList<string> _AlterTableActions =
	[
		"ADD", "MODIFY", "DROP COLUMN", "DROP CONSTRAINT", "DROP PRIMARY KEY", "RENAME COLUMN", "RENAME CONSTRAINT", "RENAME TO",
		"ENABLE CONSTRAINT", "DISABLE CONSTRAINT", "ENABLE ALL TRIGGERS", "DISABLE ALL TRIGGERS", "READ ONLY", "READ WRITE", "MOVE",
		"ADD PARTITION", "DROP PARTITION", "TRUNCATE PARTITION", "SHRINK SPACE"
	];

	/// <summary>Keywords after <c>ALTER TABLE name ADD</c>.</summary>
	private static readonly IReadOnlyList<string> _AlterTableAddKeywords = ["CONSTRAINT", "PRIMARY KEY", "FOREIGN KEY", "UNIQUE", "CHECK", "PARTITION"];

	/// <summary>Keywords after the data type of a column in <c>ALTER TABLE name MODIFY column</c>.</summary>
	private static readonly IReadOnlyList<string> _ModifyColumnKeywords = ["NULL", "NOT NULL", "DEFAULT", "INVISIBLE", "VISIBLE"];

	/// <summary>Keywords after <c>DROP TABLE name</c>.</summary>
	private static readonly IReadOnlyList<string> _DropTableKeywords = ["CASCADE CONSTRAINTS", "PURGE"];

	/// <summary>Privileges after <c>GRANT</c> and <c>REVOKE</c>.</summary>
	private static readonly IReadOnlyList<string> _Privileges =
	[
		"SELECT", "INSERT", "UPDATE", "DELETE", "EXECUTE", "ALL", "ALL PRIVILEGES", "ALTER", "INDEX", "REFERENCES", "READ", "DEBUG",
		"CREATE SESSION", "CREATE TABLE", "CREATE VIEW", "CREATE PROCEDURE", "CREATE SEQUENCE", "CREATE SYNONYM", "CREATE TRIGGER",
		"CREATE TYPE", "CREATE MATERIALIZED VIEW", "UNLIMITED TABLESPACE"
	];

	/// <summary>Kinds of objects after <c>COMMENT ON</c>.</summary>
	private static readonly IReadOnlyList<string> _CommentKinds = ["TABLE", "COLUMN", "MATERIALIZED VIEW"];

	/// <summary>Verbs that call a procedure.</summary>
	private static readonly IReadOnlyList<string> _CallVerbs = ["EXEC", "EXECUTE", "CALL"];

	/// <summary>Pseudo columns of sequences.</summary>
	private static readonly IReadOnlyList<string> _SequenceMembers = ["NEXTVAL", "CURRVAL"];

	/// <summary>Schemas whose objects are used without a qualifier.</summary>
	private static readonly IReadOnlySet<string> _ImplicitSchemas = new HashSet<string>(["PUBLIC"], StringComparer.OrdinalIgnoreCase);

	/// <summary>Words that are offered although they are no keywords of the language.</summary>
	private static readonly IReadOnlySet<string> _Words = new HashSet<string>(
	[
		"WITHIN", "NEXTVAL", "CURRVAL", "ROWTYPE", "CONNECT_BY_ROOT", "CONNECT_BY_ISLEAF", "CONNECT_BY_ISCYCLE", "ORA_ROWSCN", "SIBLINGS",
		"TIES", "PERCENT", "PIVOT", "UNPIVOT", "SAMPLE", "SCN", "EXCEPT", "BITMAP", "LINK", "DATABASE", "DIRECTORY", "FOUND", "NOTFOUND",
		"ROWCOUNT", "ISOPEN", "BULK_ROWCOUNT", "EXCEPTION_INIT", "SERIALLY_REUSABLE", "UDF", "CONSTRAINTS", "COMPILE", "REBUILD", "MOVE",
		"READ", "WRITE", "SPECIFICATION", "DEBUG", "APPLY", "VARRAY", "PRIVATE", "FORCE", "NOFORCE", "CURRENT_USER", "PARALLEL_ENABLE",
		"TRUE", "FALSE", "RECYCLEBIN", "USER_RECYCLEBIN", "REFRESH", "UNUSABLE", "COALESCE", "RESTART", "TABLESPACE", "QUOTA", "ACCOUNT",
		"UNLOCK", "PASSWORD", "EXPIRE", "TRIGGERS", "SHRINK", "SPACE", "UNLIMITED", "CURRENT_SCHEMA", "NLS_DATE_FORMAT",
		"NLS_TIMESTAMP_FORMAT", "NLS_LANGUAGE", "NLS_TERRITORY", "TIME_ZONE", "EDITION"
	], StringComparer.OrdinalIgnoreCase);



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the instance.</summary>
	internal static _OracleCompletionDialect Instance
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
	public override IReadOnlyList<string> CreateOrReplaceKinds
	{
		get { return _CreateOrReplaceKinds; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> DropKinds
	{
		get { return _DropKinds; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> DropTableKeywords
	{
		get { return _DropTableKeywords; }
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
	public override IReadOnlyList<string> ModifyColumnKeywords
	{
		get { return _ModifyColumnKeywords; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> BeginKeywords
	{
		get { return []; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> CallVerbs
	{
		get { return _CallVerbs; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> SequenceMembers
	{
		get { return _SequenceMembers; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> Privileges
	{
		get { return _Privileges; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> CommentKinds
	{
		get { return _CommentKinds; }
	}


	/// <inheritdoc/>
	public override IReadOnlySet<string> Words
	{
		get { return _Words; }
	}


	/// <inheritdoc/>
	/// <remarks>Oracle does not allow <c>AS</c> before table aliases; <c>AS OF</c> starts a flashback query.</remarks>
	public override bool HasTableAliasAs
	{
		get { return false; }
	}


	/// <inheritdoc/>
	public override bool HasHierarchicalQueries
	{
		get { return true; }
	}


	/// <inheritdoc/>
	public override bool HasBlocks
	{
		get { return true; }
	}


	/// <inheritdoc/>
	public override IReadOnlySet<string> ImplicitSchemas
	{
		get { return _ImplicitSchemas; }
	}


	/// <inheritdoc/>
	public override string TriggerRowPrefix
	{
		get { return ":"; }
	}


	/// <inheritdoc/>
	public override IReadOnlyList<string> DateTimeFields
	{
		get { return _DateTimeFields; }
	}
}
