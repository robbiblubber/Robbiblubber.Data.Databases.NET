namespace Robbiblubber.Data.Databases.Sqlite;



/// <summary>This class represents a column of an SQLite index.</summary>
/// <remarks>An index column is a table column or an expression; <see cref="Expression"/> holds it as SQL, so a column name is
///          quoted.</remarks>
public sealed class SqliteIndexColumn
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="expression">Column or expression, as SQL.</param>
	/// <param name="collation">Collation, NULL for the default.</param>
	/// <param name="descending">Determines if the column is sorted in descending order.</param>
	public SqliteIndexColumn(string expression, string? collation = null, bool descending = false)
	{
		Expression = expression;
		Collation = collation;
		IsDescending = descending;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the column or expression, as SQL.</summary>
	public string Expression
	{
		get; set;
	}


	/// <summary>Gets or sets the collation, NULL or empty for the default.</summary>
	public string? Collation
	{
		get; set;
	}


	/// <summary>Gets or sets if the column is sorted in descending order.</summary>
	public bool IsDescending
	{
		get; set;
	}


	/// <summary>Gets the column name, NULL if the column is an expression.</summary>
	public string? ColumnName
	{
		get
		{
			SqlToken[] tokens = _SqliteDdl._Tokens(Expression);
			if((tokens.Length != 1) || (tokens[0].Kind is not (SqlTokenKind.IDENTIFIER or SqlTokenKind.QUOTED_IDENTIFIER or SqlTokenKind.KEYWORD or SqlTokenKind.STRING)))
			{
				return null;
			}
			return _SqliteDdl._Unquote(Expression.Trim());
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates an index column for a table column.</summary>
	/// <param name="name">Column name, unquoted.</param>
	/// <param name="collation">Collation, NULL for the default.</param>
	/// <param name="descending">Determines if the column is sorted in descending order.</param>
	/// <returns>Returns the index column.</returns>
	public static SqliteIndexColumn FromColumn(string name, string? collation = null, bool descending = false)
	{
		ArgumentNullException.ThrowIfNull(name);
		return new(SqliteLanguage.Instance.QuoteIdentifier(name), collation, descending);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the SQL of the column, as it appears in CREATE INDEX.</summary>
	/// <returns>Returns the expression with collation and sort order.</returns>
	public string ToSql()
	{
		string rval = Expression.Trim();
		if(!string.IsNullOrWhiteSpace(Collation)) { rval += " COLLATE " + Collation.Trim(); }
		if(IsDescending) { rval += " DESC"; }

		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return ToSql();
	}
}
