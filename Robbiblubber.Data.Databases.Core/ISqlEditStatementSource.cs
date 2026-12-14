namespace Robbiblubber.Data.Databases;



/// <summary>Languages that write edited results with statements of their own implement this interface.</summary>
/// <remarks><para><see cref="SqlTableChanges.GetStatements"/> asks the language first: if it implements this interface, it creates
///          the statements that write a row (instead of <c>UPDATE</c>, <c>INSERT</c> and <c>DELETE</c>) and the query that reads
///          a row again for conflicts (<see cref="ISqlInterpreter.ResolveConflictsAsync"/>). Languages whose scripts are not SQL,
///          for example the shell syntax of MongoDB, use it; the SQL languages do not implement it.</para>
///          <para>The statements are executed like the SQL statements: with their parameters, in the transaction of the apply,
///          and each must affect exactly one row. The queries of the statements (<see cref="SqlEditStatement.Query"/>) and the
///          row query must return the columns in the order of <see cref="SqlEditStatement.ReturnOrdinals"/> or
///          <see cref="SqlEditTable.Ordinals"/>.</para></remarks>
public interface ISqlEditStatementSource
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the statement that writes a change of a row.</summary>
	/// <param name="changes">Changes; <see cref="SqlTableChanges.CheckOriginalValues"/> tells if original values are compared.</param>
	/// <param name="row">Row.</param>
	/// <param name="table">Table that is written.</param>
	/// <param name="kind">Kind: <see cref="SqlEditRowState.MODIFIED"/>, <see cref="SqlEditRowState.INSERTED"/> or
	///                    <see cref="SqlEditRowState.DELETED"/>.</param>
	/// <param name="ordinals">Positions of the columns that are written: the changed columns of the table, empty for deletes.</param>
	/// <returns>Returns the statement.</returns>
	public SqlEditStatement CreateEditStatement(SqlTableChanges changes, SqlEditRow row, SqlEditTable table, SqlEditRowState kind, IReadOnlyList<int> ordinals);


	/// <summary>Creates the query that reads a row of a table by its original key values.</summary>
	/// <param name="changes">Changes.</param>
	/// <param name="row">Row.</param>
	/// <param name="table">Table.</param>
	/// <returns>Returns the query, which returns the columns at <see cref="SqlEditTable.Ordinals"/> in their order, and its
	///          parameters; NULL if the row is new or the table has no key.</returns>
	public (string Query, IReadOnlyList<KeyValuePair<string, object?>> Parameters)? CreateRowQuery(SqlTableChanges changes, SqlEditRow row, SqlEditTable table);
}
