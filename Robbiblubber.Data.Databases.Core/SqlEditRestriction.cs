namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines why a column of a result, or a table behind a result, cannot be edited.</summary>
public enum SqlEditRestriction
{
	/// <summary>The column can be edited.</summary>
	NONE = 0,

	/// <summary>The column is computed by an expression or has no base table.</summary>
	EXPRESSION = 1,

	/// <summary>The statement reads from a view; views are not edited, even if the driver reports the tables behind them.</summary>
	VIEW = 2,

	/// <summary>The base table has not been found in the catalog, or its name is ambiguous.</summary>
	UNKNOWN_TABLE = 3,

	/// <summary>The base table cannot be updated (see <see cref="ITableItem.IsUpdatable"/>).</summary>
	READ_ONLY = 4,

	/// <summary>The result does not contain all key columns of the base table, or the table has no key.</summary>
	NO_KEY = 5,

	/// <summary>The base column appears in an earlier column of the result, which is the one that can be edited.</summary>
	DUPLICATE = 6,

	/// <summary>The base column is no column of the table in the catalog, for example a row identifier like <c>rowid</c>; it
	///          can be a key but not be edited.</summary>
	SYSTEM_COLUMN = 7,

	/// <summary>The database generates the value of the column, for example an identity that is always generated or a computed
	///          column; the value is read back after inserts and updates.</summary>
	GENERATED = 8
}
