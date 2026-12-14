namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This class is the base of the constraints of an <see cref="OracleTableDefinition"/>: UNIQUE, CHECK and foreign
///          keys.</summary>
/// <remarks>Constraints that have been read from the database remember their name in the database, so the table editor changes,
///          renames, enables or disables them instead of creating new ones.</remarks>
public abstract class OracleTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="name">Name as the data dictionary stores it, NULL to let Oracle choose one.</param>
	protected OracleTableConstraint(string? name)
	{
		Name = name;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the deferrable state as it is written in SQL, for example <c>DEFERRABLE INITIALLY DEFERRED</c>; NULL
	///          for constraints that are not deferrable.</summary>
	/// <remarks>The editor does not change it; it is kept when the constraint is created again.</remarks>
	internal string? _Deferrable
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the name as the data dictionary stores it; NULL to let Oracle choose one.</summary>
	public string? Name
	{
		get; set;
	}


	/// <summary>Gets or sets if the constraint is enabled.</summary>
	public bool Enabled
	{
		get; set;
	} = true;


	/// <summary>Gets the name in the database, NULL for a new constraint.</summary>
	public string? OriginalName
	{
		get; internal set;
	}


	/// <summary>Gets if the constraint has been read from the database.</summary>
	public bool IsExisting
	{
		get { return (OriginalName is not null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the constraint without its name, as it is written after <c>CONSTRAINT name</c>.</summary>
	/// <param name="columns">Function that maps column names, for example to their new names.</param>
	/// <returns>Returns the SQL.</returns>
	protected internal abstract string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns);


	/// <summary>Gets a list of columns as it is written in SQL.</summary>
	/// <param name="columns">Columns as the data dictionary stores them.</param>
	/// <returns>Returns the list in parentheses.</returns>
	protected static string _Columns(IEnumerable<string> columns)
	{
		return ("(" + string.Join(", ", columns.Select(_OracleDefinitions._Quote)) + ")");
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a copy of the constraint.</summary>
	/// <returns>Returns the copy; it refers to the same constraint in the database.</returns>
	public abstract OracleTableConstraint Clone();


	/// <summary>Gets the constraint as it is written in CREATE TABLE and ADD.</summary>
	/// <returns>Returns the SQL; a disabled constraint ends with <c>DISABLE</c>.</returns>
	public string ToSql()
	{
		string body = _GetBody(m => m);
		return ((string.IsNullOrWhiteSpace(Name) ? body : ("CONSTRAINT " + _OracleDefinitions._Quote(Name.Trim()) + " " + body)) +
				((_Deferrable is null) ? string.Empty : (" " + _Deferrable)) + (Enabled ? string.Empty : " DISABLE"));
	}
}



/// <summary>This class describes a UNIQUE constraint of an <see cref="OracleTableDefinition"/>.</summary>
public sealed class OracleUniqueConstraint: OracleTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="columns">Columns as the data dictionary stores them.</param>
	/// <param name="name">Name, NULL to let Oracle choose one.</param>
	public OracleUniqueConstraint(IEnumerable<string> columns, string? name = null): base(name)
	{
		Columns = columns.ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the columns as the data dictionary stores them.</summary>
	public List<string> Columns
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] OracleTableConstraint                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected internal override string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns)
	{
		return ("UNIQUE " + _Columns(columns(Columns)));
	}


	/// <inheritdoc/>
	public override OracleTableConstraint Clone()
	{
		OracleUniqueConstraint rval = (OracleUniqueConstraint) MemberwiseClone();
		rval.Columns = [.. Columns];
		return rval;
	}
}



/// <summary>This class describes a CHECK constraint of an <see cref="OracleTableDefinition"/>.</summary>
public sealed class OracleCheckConstraint: OracleTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="expression">Condition.</param>
	/// <param name="name">Name, NULL to let Oracle choose one.</param>
	public OracleCheckConstraint(string expression, string? name = null): base(name)
	{
		Expression = expression;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the condition, without parentheses around it.</summary>
	public string Expression
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] OracleTableConstraint                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Oracle changes the conditions itself when a column is renamed, so the columns are not mapped.</remarks>
	protected internal override string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns)
	{
		return ("CHECK (" + Expression.Trim() + ")");
	}


	/// <inheritdoc/>
	public override OracleTableConstraint Clone()
	{
		return (OracleCheckConstraint) MemberwiseClone();
	}
}



/// <summary>This class describes a foreign key of an <see cref="OracleTableDefinition"/>.</summary>
public sealed class OracleForeignKey: OracleTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Rows that refer to a deleted row are deleted.</summary>
	public const string CASCADE = "CASCADE";

	/// <summary>The columns of rows that refer to a deleted row are set to NULL.</summary>
	public const string SET_NULL = "SET NULL";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="columns">Columns as the data dictionary stores them.</param>
	/// <param name="table">Referenced table as it is written in SQL, for example <c>HR.DEPT</c>.</param>
	/// <param name="referencedColumns">Referenced columns as the data dictionary stores them; empty for the primary key.</param>
	/// <param name="name">Name, NULL to let Oracle choose one.</param>
	public OracleForeignKey(IEnumerable<string> columns, string table, IEnumerable<string>? referencedColumns = null, string? name = null): base(name)
	{
		Columns = columns.ToList();
		Table = table;
		ReferencedColumns = (referencedColumns?.ToList() ?? []);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets or sets the columns as the data dictionary stores them.</summary>
	public List<string> Columns
	{
		get; set;
	}


	/// <summary>Gets or sets the referenced table as it is written in SQL.</summary>
	public string Table
	{
		get; set;
	}


	/// <summary>Gets or sets the referenced columns as the data dictionary stores them; empty for the primary key.</summary>
	public List<string> ReferencedColumns
	{
		get; set;
	}


	/// <summary>Gets or sets what happens when a referenced row is deleted: <see cref="CASCADE"/> or <see cref="SET_NULL"/>; NULL
	///          to prevent it.</summary>
	public string? OnDelete
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] OracleTableConstraint                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected internal override string _GetBody(Func<IEnumerable<string>, IEnumerable<string>> columns)
	{
		return ("FOREIGN KEY " + _Columns(columns(Columns)) + " REFERENCES " + Table.Trim() + ((ReferencedColumns.Count == 0) ? string.Empty : (" " + _Columns(ReferencedColumns))) +
				((OnDelete is null) ? string.Empty : (" ON DELETE " + OnDelete)));
	}


	/// <inheritdoc/>
	public override OracleTableConstraint Clone()
	{
		OracleForeignKey rval = (OracleForeignKey) MemberwiseClone();
		rval.Columns = [.. Columns];
		rval.ReferencedColumns = [.. ReferencedColumns];
		return rval;
	}
}
