namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class describes a foreign key of a <see cref="MySqlBaseTableDefinition"/>.</summary>
/// <remarks>InnoDB treats <c>RESTRICT</c> and <c>NO ACTION</c> alike; both are the default (NULL).</remarks>
public sealed class MySqlBaseForeignKey: MySqlBaseTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="columns">Columns, unquoted.</param>
	/// <param name="table">Referenced table as it is written in SQL, for example <c>customer</c> or <c>sales.customer</c>.</param>
	/// <param name="referencedColumns">Referenced columns, unquoted.</param>
	/// <param name="name">Name, NULL to let the server choose one.</param>
	public MySqlBaseForeignKey(IEnumerable<string> columns, string table, IEnumerable<string>? referencedColumns = null, string? name = null): base(name)
	{
		Columns = columns.ToList();
		Table = table;
		ReferencedColumns = (referencedColumns?.ToList() ?? []);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Normalizes an action: <c>NO ACTION</c>, <c>RESTRICT</c> and empty texts are NULL, others upper case.</summary>
	/// <param name="action">Action.</param>
	/// <returns>Returns the action, NULL for the default.</returns>
	internal static string? _Normalize(string? action)
	{
		string? rval = action?.Trim().ToUpperInvariant();
		return ((string.IsNullOrEmpty(rval) || (rval == "NO ACTION") || (rval == "RESTRICT")) ? null : rval);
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


	/// <summary>Gets the referenced columns, unquoted; MySQL and MariaDB need them.</summary>
	public List<string> ReferencedColumns
	{
		get; private set;
	}


	/// <summary>Gets or sets the action on delete, for example <c>CASCADE</c> or <c>SET NULL</c>; NULL for the default.</summary>
	public string? OnDelete
	{
		get; set;
	}


	/// <summary>Gets or sets the action on update, for example <c>CASCADE</c> or <c>SET NULL</c>; NULL for the default.</summary>
	public string? OnUpdate
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] MySqlBaseTableConstraint                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected internal override string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns, Func<string, string> quote)
	{
		string rval = ("FOREIGN KEY (" + _Join(columns(Columns), quote) + ") REFERENCES " + Table.Trim() + " (" + _Join(ReferencedColumns, quote) + ")");
		if(_Normalize(OnDelete) is string delete) { rval += (" ON DELETE " + delete); }
		if(_Normalize(OnUpdate) is string update) { rval += (" ON UPDATE " + update); }
		return rval;
	}


	/// <inheritdoc/>
	public override MySqlBaseTableConstraint Clone()
	{
		MySqlBaseForeignKey rval = (MySqlBaseForeignKey) MemberwiseClone();
		rval.Columns = Columns.ToList();
		rval.ReferencedColumns = ReferencedColumns.ToList();
		return rval;
	}
}
