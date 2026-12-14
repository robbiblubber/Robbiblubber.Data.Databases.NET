namespace Robbiblubber.Data.Databases;



/// <summary>This enum defines how a transaction in a <see cref="SqlTransactionLog"/> has ended.</summary>
public enum SqlTransactionEnd
{
	/// <summary>The transaction has been committed.</summary>
	COMMITTED = 0,

	/// <summary>The transaction has been rolled back.</summary>
	ROLLED_BACK = 1,

	/// <summary>A DDL statement has committed the transaction implicitly (<see cref="ISqlLanguage.DdlCommitsTransaction"/>).</summary>
	DDL_COMMITTED = 2,

	/// <summary>The connection has been closed or lost; the transaction has been rolled back.</summary>
	CONNECTION_CLOSED = 3
}
