namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class describes a foreign key of a <see cref="PostgreSqlTableDefinition"/>.</summary>
public sealed class PostgreSqlForeignKey: PostgreSqlTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="columns">Columns, unquoted.</param>
	/// <param name="table">Referenced table as it is written in SQL, for example <c>public.customer</c>.</param>
	/// <param name="referencedColumns">Referenced columns, unquoted; empty for the primary key of the referenced table.</param>
	/// <param name="name">Name, NULL to let PostgreSQL choose one.</param>
	public PostgreSqlForeignKey(IEnumerable<string> columns, string table, IEnumerable<string>? referencedColumns = null, string? name = null): base(name)
	{
		Columns = columns.ToList();
		Table = table;
		ReferencedColumns = (referencedColumns?.ToList() ?? []);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the columns, unquoted.</summary>
	public List<string> Columns
	{
		get; private set;
	}


	/// <summary>Gets or sets the referenced table as it is written in SQL.</summary>
	public string Table
	{
		get; set;
	}


	/// <summary>Gets the referenced columns, unquoted; empty for the primary key of the referenced table.</summary>
	public List<string> ReferencedColumns
	{
		get; private set;
	}


	/// <summary>Gets or sets the action on delete, for example <c>CASCADE</c>; NULL for <c>NO ACTION</c>.</summary>
	public string? OnDelete
	{
		get; set;
	}


	/// <summary>Gets or sets the action on update, for example <c>CASCADE</c>; NULL for <c>NO ACTION</c>.</summary>
	public string? OnUpdate
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Normalizes an action: <c>NO ACTION</c> and empty texts are NULL, others upper case.</summary>
	/// <param name="action">Action.</param>
	/// <returns>Returns the action, NULL for <c>NO ACTION</c>.</returns>
	internal static string? _Normalize(string? action)
	{
		string? rval = action?.Trim().ToUpperInvariant();
		return ((string.IsNullOrEmpty(rval) || (rval == "NO ACTION")) ? null : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] PostgreSqlTableConstraint                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected internal override string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns)
	{
		string rval = ("FOREIGN KEY (" + _Join(columns(Columns)) + ") REFERENCES " + Table.Trim());
		if(ReferencedColumns.Count > 0) { rval += (" (" + _Join(ReferencedColumns) + ")"); }
		if(_Normalize(OnDelete) is string delete) { rval += (" ON DELETE " + delete); }
		if(_Normalize(OnUpdate) is string update) { rval += (" ON UPDATE " + update); }
		return rval;
	}


	/// <inheritdoc/>
	public override PostgreSqlTableConstraint Clone()
	{
		PostgreSqlForeignKey rval = (PostgreSqlForeignKey) MemberwiseClone();
		rval.Columns = Columns.ToList();
		rval.ReferencedColumns = ReferencedColumns.ToList();
		return rval;
	}
}
