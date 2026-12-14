namespace Robbiblubber.Data.Databases;



/// <summary>This class represents a statement that writes a change of <see cref="SqlTableChanges"/>.</summary>
/// <remarks>Statements are created by <see cref="SqlTableChanges.GetStatements"/>, or by the language if it writes changes with
///          statements of its own (<see cref="ISqlEditStatementSource"/>). They are executed with parameters
///          (<see cref="Text"/>, <see cref="Parameters"/>); <see cref="Script"/> contains the same statement with literals for
///          previews.</remarks>
public sealed class SqlEditStatement
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="row">Row.</param>
	/// <param name="table">Table that is written.</param>
	/// <param name="kind">Kind: <see cref="SqlEditRowState.MODIFIED"/> for <c>UPDATE</c>, <see cref="SqlEditRowState.INSERTED"/>
	///                    for <c>INSERT</c>, <see cref="SqlEditRowState.DELETED"/> for <c>DELETE</c>.</param>
	/// <param name="text">Text with parameters.</param>
	/// <param name="parameters">Parameters, names with prefix.</param>
	/// <param name="script">Text with literals.</param>
	/// <param name="returning">Determines if the statement returns the written row (<c>RETURNING</c>).</param>
	/// <param name="returnOrdinals">Positions of the result columns that the statement or the query returns.</param>
	/// <param name="query">Query that reads the written row again, NULL if there is none.</param>
	/// <param name="queryParameters">Parameters of the query.</param>
	/// <param name="checksOriginalValues">Determines if the <c>WHERE</c> clause also compares original values.</param>
	/// <param name="queryAtOnce">Determines if the query is executed right after the statement, because it reads the key of
	///                          the inserted row from the session (<see cref="SqlEditTable.InsertedKeyExpression"/>).</param>
	/// <param name="returnColumns">Quoted names of the columns at <paramref name="returnOrdinals"/>, NULL for none.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument other than the query and the return columns is NULL.</exception>
	public SqlEditStatement(SqlEditRow row, SqlEditTable table, SqlEditRowState kind, string text, IReadOnlyList<KeyValuePair<string, object?>> parameters,
							  string script, bool returning, IReadOnlyList<int> returnOrdinals, string? query,
							  IReadOnlyList<KeyValuePair<string, object?>> queryParameters, bool checksOriginalValues = false, bool queryAtOnce = false,
							  IReadOnlyList<string>? returnColumns = null)
	{
		ArgumentNullException.ThrowIfNull(row);
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(text);
		ArgumentNullException.ThrowIfNull(parameters);
		ArgumentNullException.ThrowIfNull(script);
		ArgumentNullException.ThrowIfNull(returnOrdinals);
		ArgumentNullException.ThrowIfNull(queryParameters);

		ChecksOriginalValues = checksOriginalValues;
		_QueryAtOnce = queryAtOnce;
		Row = row;
		Table = table;
		Kind = kind;
		Text = text;
		Parameters = parameters;
		Script = script;
		Returning = returning;
		ReturnOrdinals = returnOrdinals;
		ReturnColumns = (returnColumns ?? []);
		Query = query;
		QueryParameters = queryParameters;

		string verb = kind switch { SqlEditRowState.INSERTED => "INSERT", SqlEditRowState.DELETED => "DELETE", _ => "UPDATE" };
		_Statement = new SqlStatement(text, 0, text.Length, SqlStatementKind.DML, verb);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statement as executed.</summary>
	internal SqlStatement _Statement
	{
		get;
	}


	/// <summary>Gets if the query is executed right after the statement, because it reads the key of the inserted row from the
	///          session.</summary>
	internal bool _QueryAtOnce
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the <c>WHERE</c> clause of an <c>UPDATE</c> or <c>DELETE</c> also compares original values (see
	///          <see cref="SqlTableChanges.CheckOriginalValues"/>); if no row is affected, the row has been changed or deleted since
	///          it has been read.</summary>
	public bool ChecksOriginalValues
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the row.</summary>
	public SqlEditRow Row
	{
		get;
	}


	/// <summary>Gets the table that is written.</summary>
	public SqlEditTable Table
	{
		get;
	}


	/// <summary>Gets the kind: <see cref="SqlEditRowState.MODIFIED"/> for <c>UPDATE</c>, <see cref="SqlEditRowState.INSERTED"/>
	///          for <c>INSERT</c>, <see cref="SqlEditRowState.DELETED"/> for <c>DELETE</c>.</summary>
	public SqlEditRowState Kind
	{
		get;
	}


	/// <summary>Gets the text with parameters.</summary>
	public string Text
	{
		get;
	}


	/// <summary>Gets the parameters; names include the prefix.</summary>
	public IReadOnlyList<KeyValuePair<string, object?>> Parameters
	{
		get;
	}


	/// <summary>Gets the text with literals instead of parameters.</summary>
	public string Script
	{
		get;
	}


	/// <summary>Gets if the statement returns the written row (<c>RETURNING</c>).</summary>
	public bool Returning
	{
		get;
	}


	/// <summary>Gets the positions of the result columns that <c>RETURNING</c> or <see cref="Query"/> return, in their
	///          order.</summary>
	public IReadOnlyList<int> ReturnOrdinals
	{
		get;
	}


	/// <summary>Gets the quoted names of the columns at <see cref="ReturnOrdinals"/>, in their order.</summary>
	/// <remarks>Interpreters use them to read the written row in a way of their own, for example Oracle by its <c>ROWID</c>.</remarks>
	public IReadOnlyList<string> ReturnColumns
	{
		get;
	}


	/// <summary>Gets the query that reads the written row again if the statement does not return it, NULL if there is
	///          none.</summary>
	public string? Query
	{
		get;
	}


	/// <summary>Gets the parameters of <see cref="Query"/>.</summary>
	public IReadOnlyList<KeyValuePair<string, object?>> QueryParameters
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Script;
	}
}
