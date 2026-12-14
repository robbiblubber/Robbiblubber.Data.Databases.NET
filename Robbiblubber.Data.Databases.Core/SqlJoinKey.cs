namespace Robbiblubber.Data.Databases;



/// <summary>This class describes a foreign key between two tables as it is used to join them: the columns of the referencing
///          table and the columns of the referenced table they refer to.</summary>
/// <remarks><para>The keys are found with <see cref="Find"/> from the columns (<see cref="IColumnItem.ReferencedTable"/>,
///          <see cref="IColumnItem.ReferencedColumn"/>), so they work for every provider.</para>
///          <para>The columns do not tell which foreign key they belong to. Columns that refer to the same table form one key if
///          they refer to all columns of a primary key with several columns; otherwise each column is a key of its own, for
///          example <c>created_by</c> and <c>changed_by</c> referring to <c>user</c>.</para></remarks>
public sealed class SqlJoinKey
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="columns">Columns of the referencing table.</param>
	/// <param name="referencedColumns">Columns of the referenced table, in the order of the columns.</param>
	/// <param name="isOptional">Determines if one of the columns may be NULL, so the referenced row may be missing.</param>
	/// <exception cref="ArgumentNullException">Thrown when an argument is NULL.</exception>
	/// <exception cref="ArgumentException">Thrown when the lists are empty or of different length.</exception>
	public SqlJoinKey(IReadOnlyList<string> columns, IReadOnlyList<string> referencedColumns, bool isOptional)
	{
		ArgumentNullException.ThrowIfNull(columns);
		ArgumentNullException.ThrowIfNull(referencedColumns);
		if((columns.Count == 0) || (columns.Count != referencedColumns.Count)) { throw new ArgumentException("The key needs the same number of columns on both sides.", nameof(referencedColumns)); }

		Columns = columns;
		ReferencedColumns = referencedColumns;
		IsOptional = isOptional;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if a column may be NULL.</summary>
	/// <param name="column">Column.</param>
	/// <returns>Returns TRUE if the column may be NULL, otherwise returns FALSE.</returns>
	private static bool _IsOptional(IColumnItem column)
	{
		return (!(column.Flags.HasFlag(CatalogItemFlag.NOT_NULL) || column.Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the columns of the referencing table.</summary>
	public IReadOnlyList<string> Columns
	{
		get;
	}


	/// <summary>Gets the columns of the referenced table, in the order of <see cref="Columns"/>.</summary>
	public IReadOnlyList<string> ReferencedColumns
	{
		get;
	}


	/// <summary>Gets if one of the columns may be NULL, so a referenced row may be missing (a LEFT JOIN keeps the row).</summary>
	public bool IsOptional
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns if a column refers to a table.</summary>
	/// <param name="column">Column.</param>
	/// <param name="table">Table.</param>
	/// <returns>Returns TRUE if the column is a foreign key to the table, otherwise returns FALSE.</returns>
	/// <remarks>The referenced table is compared with the qualified name of the table and, for providers that only give the name,
	///          with its name; the case is ignored.</remarks>
	public static bool References(IColumnItem column, ICatalogItem table)
	{
		ArgumentNullException.ThrowIfNull(column);
		ArgumentNullException.ThrowIfNull(table);

		string? referenced = column.ReferencedTable;
		if(referenced is null) { return false; }

		return (string.Equals(referenced, table.QualifiedName, StringComparison.OrdinalIgnoreCase) ||
				string.Equals(referenced, table.Name, StringComparison.OrdinalIgnoreCase));
	}


	/// <summary>Finds the foreign keys of a table that refer to another table.</summary>
	/// <param name="columns">Columns of the referencing table.</param>
	/// <param name="table">Referenced table.</param>
	/// <param name="tableColumns">Columns of the referenced table.</param>
	/// <returns>Returns the keys in the order of their first columns, an empty list if no column refers to the table.</returns>
	/// <remarks>A column without <see cref="IColumnItem.ReferencedColumn"/> refers to the primary key; if the referenced table
	///          has no primary key with one column, the column of the same name is assumed.</remarks>
	public static IReadOnlyList<SqlJoinKey> Find(IReadOnlyList<IColumnItem> columns, ICatalogItem table, IReadOnlyList<IColumnItem> tableColumns)
	{
		ArgumentNullException.ThrowIfNull(columns);
		ArgumentNullException.ThrowIfNull(table);
		ArgumentNullException.ThrowIfNull(tableColumns);

		List<IColumnItem> refs = columns.Where(m => References(m, table)).ToList();
		if(refs.Count == 0) { return []; }

		List<string> pk = tableColumns.Where(m => m.Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY)).OrderBy(m => m.Ordinal).Select(m => m.Name).ToList();

		if((pk.Count > 1) && (refs.Count == pk.Count))
		{
			bool implicitPk = refs.All(m => m.ReferencedColumn is null);
			bool explicitPk = (refs.All(m => m.ReferencedColumn is not null) &&
							   new HashSet<string>(refs.Select(m => m.ReferencedColumn!), StringComparer.OrdinalIgnoreCase).SetEquals(pk));
			if(implicitPk || explicitPk)
			{
				return [new SqlJoinKey(refs.Select(m => m.Name).ToArray(), (implicitPk ? pk.ToArray() : refs.Select(m => m.ReferencedColumn!).ToArray()), refs.Any(_IsOptional))];
			}
		}

		List<SqlJoinKey> rval = [];
		foreach(IColumnItem i in refs)
		{
			string target = (i.ReferencedColumn ?? ((pk.Count == 1) ? pk[0] : i.Name));
			rval.Add(new SqlJoinKey([i.Name], [target], _IsOptional(i)));
		}
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the join condition.</summary>
	/// <param name="language">Language.</param>
	/// <param name="qualifier">Alias or name of the referencing table.</param>
	/// <param name="referencedQualifier">Alias or name of the referenced table.</param>
	/// <param name="referencedFirst">Determines if the columns of the referenced table are written first in each comparison.</param>
	/// <param name="scriptNames">Determines if the qualifiers are names that a script defines, for example aliases, which are
	///                           quoted with <see cref="ISqlLanguage.QuoteScriptName"/> instead of
	///                           <see cref="ISqlLanguage.QuoteIdentifier"/>.</param>
	/// <returns>Returns the condition, for example <c>o.customer_id = c.id</c>, with AND between the columns.</returns>
	public string GetCondition(ISqlLanguage language, string qualifier, string referencedQualifier, bool referencedFirst = false, bool scriptNames = false)
	{
		ArgumentNullException.ThrowIfNull(language);
		ArgumentNullException.ThrowIfNull(qualifier);
		ArgumentNullException.ThrowIfNull(referencedQualifier);

		string q = (scriptNames ? language.QuoteScriptName(qualifier) : language.QuoteIdentifier(qualifier));
		string rq = (scriptNames ? language.QuoteScriptName(referencedQualifier) : language.QuoteIdentifier(referencedQualifier));
		IEnumerable<string> parts = Columns.Select((m, n) =>
		{
			string a = (q + "." + language.QuoteIdentifier(m)), b = (rq + "." + language.QuoteIdentifier(ReferencedColumns[n]));
			return (referencedFirst ? (b + " = " + a) : (a + " = " + b));
		});
		return string.Join(" AND ", parts);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns a string representation of this instance.</summary>
	/// <returns>Returns the columns and the referenced columns.</returns>
	public override string ToString()
	{
		return ("(" + string.Join(", ", Columns) + ") → (" + string.Join(", ", ReferencedColumns) + ")");
	}
}
