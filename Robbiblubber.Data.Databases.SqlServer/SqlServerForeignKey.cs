namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class describes a foreign key of a <see cref="SqlServerTableDefinition"/>.</summary>
public sealed class SqlServerForeignKey: SqlServerTableConstraint
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public constants                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Action that changes the referencing rows in the same way.</summary>
	public const string CASCADE = "CASCADE";

	/// <summary>Action that sets the referencing columns to NULL.</summary>
	public const string SET_NULL = "SET NULL";

	/// <summary>Action that sets the referencing columns to their defaults.</summary>
	public const string SET_DEFAULT = "SET DEFAULT";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="columns">Columns, unquoted.</param>
	/// <param name="table">Referenced table as it is written in SQL, for example <c>dbo.Kunden</c>.</param>
	/// <param name="referencedColumns">Referenced columns, unquoted; empty for the primary key of the referenced table.</param>
	/// <param name="name">Name, NULL to let SQL Server choose one.</param>
	public SqlServerForeignKey(IEnumerable<string> columns, string table, IEnumerable<string>? referencedColumns = null, string? name = null): base(name)
	{
		Columns = columns.ToList();
		Table = table;
		ReferencedColumns = (referencedColumns?.ToList() ?? []);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the actions on delete and update, besides <c>NO ACTION</c>.</summary>
	public static IReadOnlyList<string> Actions
	{
		get;
	} = [CASCADE, SET_NULL, SET_DEFAULT];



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


	/// <summary>Gets or sets the action on delete, for example <see cref="CASCADE"/>; NULL for <c>NO ACTION</c>.</summary>
	public string? OnDelete
	{
		get; set;
	}


	/// <summary>Gets or sets the action on update, for example <see cref="CASCADE"/>; NULL for <c>NO ACTION</c>.</summary>
	public string? OnUpdate
	{
		get; set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Normalizes an action: <c>NO ACTION</c> and empty texts are NULL, others upper case with single spaces.</summary>
	/// <param name="action">Action, for example <c>set_null</c> as <c>sys.foreign_keys</c> has it.</param>
	/// <returns>Returns the action, NULL for <c>NO ACTION</c>.</returns>
	internal static string? _Normalize(string? action)
	{
		string? rval = action?.Replace('_', ' ').Trim().ToUpperInvariant();
		if(rval is not null) { rval = string.Join(' ', rval.Split(' ', StringSplitOptions.RemoveEmptyEntries)); }
		return ((string.IsNullOrEmpty(rval) || (rval == "NO ACTION")) ? null : rval);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlServerTableConstraint                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	internal override string _GetBody(Func<string, string> columns)
	{
		string rval = ("FOREIGN KEY (" + _Join(Columns.Select(columns)) + ") REFERENCES " + Table.Trim());
		if(ReferencedColumns.Count > 0) { rval += (" (" + _Join(ReferencedColumns) + ")"); }
		if(_Normalize(OnDelete) is string delete) { rval += (" ON DELETE " + delete); }
		if(_Normalize(OnUpdate) is string update) { rval += (" ON UPDATE " + update); }
		return rval;
	}


	/// <inheritdoc/>
	public override SqlServerTableConstraint Clone()
	{
		SqlServerForeignKey rval = (SqlServerForeignKey) MemberwiseClone();
		rval.Columns = Columns.ToList();
		rval.ReferencedColumns = ReferencedColumns.ToList();
		return rval;
	}
}
