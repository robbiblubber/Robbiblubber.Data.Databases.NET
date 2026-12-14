namespace Robbiblubber.Data.Databases.H2;



/// <summary>This class describes a foreign key of an H2 table.</summary>
/// <remarks>H2 treats <c>NO ACTION</c> like <c>RESTRICT</c>, the default; both are kept as NULL.</remarks>
public sealed class H2ForeignKey: H2TableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="columns">Columns, unquoted.</param>
	/// <param name="table">Referenced table, as SQL (qualified and quoted where needed).</param>
	/// <param name="referencedColumns">Referenced columns, unquoted; NULL or empty for the primary key.</param>
	/// <param name="name">Name, NULL to let H2 choose one.</param>
	public H2ForeignKey(IEnumerable<string> columns, string table, IEnumerable<string>? referencedColumns = null, string? name = null): base(name)
	{
		Columns = columns.ToList();
		Table = table;
		ReferencedColumns = (referencedColumns?.ToList() ?? []);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Normalizes an action.</summary>
	/// <param name="action">Action.</param>
	/// <returns>Returns the action in upper case, NULL for none, <c>RESTRICT</c> and <c>NO ACTION</c>.</returns>
	internal static string? _Normalize(string? action)
	{
		string? rval = action?.Trim().ToUpperInvariant();
		return ((string.IsNullOrEmpty(rval) || (rval == "NO ACTION") || (rval == "RESTRICT")) ? null : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the referenced table for SQL.</summary>
	/// <returns>Returns the table as entered, qualified with <see cref="_DefaultSchema"/> if it has no schema.</returns>
	private string _GetTable()
	{
		string rval = Table.Trim();
		if((_DefaultSchema is null) || (rval.Length == 0)) { return rval; }

		bool quoted = false;
		foreach(char i in rval)
		{
			if(i == '"') { quoted = (!quoted); }
			else if((i == '.') && (!quoted)) { return rval; }
		}
		return (H2Language.Instance.QuoteIdentifier(_DefaultSchema) + "." + rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the schema of the table the key belongs to, NULL if unknown; a referenced table without schema is
	///          qualified with it, as H2 would otherwise look for it in the schema of the session.</summary>
	internal string? _DefaultSchema
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the columns, unquoted.</summary>
	public List<string> Columns
	{
		get; private set;
	}


	/// <summary>Gets or sets the referenced table, as SQL.</summary>
	public string Table
	{
		get; set;
	}


	/// <summary>Gets the referenced columns, unquoted; empty for the primary key.</summary>
	public List<string> ReferencedColumns
	{
		get; private set;
	}


	/// <summary>Gets or sets the action on delete: <c>CASCADE</c>, <c>SET NULL</c> or <c>SET DEFAULT</c>; NULL for
	///          <c>RESTRICT</c>.</summary>
	public string? OnDelete
	{
		get; set;
	}


	/// <summary>Gets or sets the action on update: <c>CASCADE</c>, <c>SET NULL</c> or <c>SET DEFAULT</c>; NULL for
	///          <c>RESTRICT</c>.</summary>
	public string? OnUpdate
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] H2TableConstraint                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected internal override string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns)
	{
		string rval = ("FOREIGN KEY (" + _Join(columns(Columns)) + ") REFERENCES " + _GetTable());
		if(ReferencedColumns.Count > 0) { rval += (" (" + _Join(ReferencedColumns) + ")"); }
		if(_Normalize(OnDelete) is string delete) { rval += (" ON DELETE " + delete); }
		if(_Normalize(OnUpdate) is string update) { rval += (" ON UPDATE " + update); }
		return rval;
	}


	/// <inheritdoc/>
	public override H2TableConstraint Clone()
	{
		H2ForeignKey rval = (H2ForeignKey) MemberwiseClone();
		rval.Columns = Columns.ToList();
		rval.ReferencedColumns = ReferencedColumns.ToList();
		return rval;
	}
}
