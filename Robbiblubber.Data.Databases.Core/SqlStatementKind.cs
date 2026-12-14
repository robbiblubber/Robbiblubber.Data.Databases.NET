namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines the kinds of SQL statements.</summary>
/// <remarks>The kind is used for display and for safety checks only. Whether a statement returns rows is decided by the result of
///          its execution, not by its kind.</remarks>
public enum SqlStatementKind: int
{
	/// <summary>Other statement, for example <c>PRAGMA</c>, <c>VACUUM</c> or <c>EXPLAIN</c>.</summary>
	OTHER = 0,

	/// <summary>Query, for example <c>SELECT</c> or <c>WITH</c>.</summary>
	QUERY = 1,

	/// <summary>Data manipulation, for example <c>INSERT</c>, <c>UPDATE</c> or <c>DELETE</c>.</summary>
	DML = 2,

	/// <summary>Data definition, for example <c>CREATE</c>, <c>ALTER</c> or <c>DROP</c>.</summary>
	DDL = 3,

	/// <summary>Data control, for example <c>GRANT</c> or <c>REVOKE</c>.</summary>
	DCL = 4,

	/// <summary>Transaction control, for example <c>BEGIN</c>, <c>COMMIT</c> or <c>ROLLBACK</c>.</summary>
	TRANSACTION = 5,

	/// <summary>Client command, for example <c>/transactions on</c>; it is executed by the interpreter, not by the database.</summary>
	CLIENT_COMMAND = 6
}
