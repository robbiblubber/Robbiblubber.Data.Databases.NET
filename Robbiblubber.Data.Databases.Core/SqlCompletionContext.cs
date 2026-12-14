namespace Robbiblubber.Data.Databases;



/// <summary>This class describes what is expected at a position of an SQL script; it is created by
///          <see cref="SqlCompletionAnalyzer"/>.</summary>
/// <remarks>The context names the kinds of items that fit (<see cref="Kinds"/>), the text that is replaced when an item is
///          inserted (<see cref="ReplaceStart"/>, <see cref="ReplaceLength"/>) and the tables that are in scope, with their
///          aliases. It does not know the database; the caller looks up tables, columns and other objects in the catalog.</remarks>
public sealed class SqlCompletionContext
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="position">Position in the script.</param>
	internal SqlCompletionContext(int position)
	{
		Position = position;
		ReplaceStart = position;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the position in the script.</summary>
	public int Position
	{
		get;
	}


	/// <summary>Gets the kinds of items that fit.</summary>
	public SqlCompletionKinds Kinds
	{
		get; internal set;
	}


	/// <summary>Gets the statement at the position, NULL if the position starts a new statement.</summary>
	public SqlStatement? Statement
	{
		get; internal set;
	}


	/// <summary>Gets the start of the text that is replaced by an item: the start of the word at the position, including an
	///          opening quote.</summary>
	public int ReplaceStart
	{
		get; internal set;
	}


	/// <summary>Gets the length of the text that is replaced by an item.</summary>
	/// <remarks>Usually the text from <see cref="ReplaceStart"/> to the position; inside a quoted identifier the whole
	///          identifier.</remarks>
	public int ReplaceLength
	{
		get; internal set;
	}


	/// <summary>Gets the text of the word before the position, without quotes.</summary>
	public string Prefix
	{
		get; internal set;
	} = string.Empty;


	/// <summary>Gets if the word starts with an identifier quote.</summary>
	public bool IsQuoted
	{
		get; internal set;
	}


	/// <summary>Gets the parts of the qualifier before the word (<c>schema.</c> or <c>alias.</c>), unquoted; empty if
	///          none.</summary>
	public IReadOnlyList<string> Qualifier
	{
		get; internal set;
	} = [];


	/// <summary>Gets the table in scope that the qualifier refers to, NULL if there is no qualifier or it is no alias or table
	///          name in scope.</summary>
	/// <remarks>If set, only columns of this table fit.</remarks>
	public SqlTableReference? QualifierTable
	{
		get; internal set;
	}


	/// <summary>Gets the tables in scope: those of the query at the position first, then those of enclosing queries
	///          (<see cref="SqlTableReference.IsOuter"/>).</summary>
	public IReadOnlyList<SqlTableReference> Tables
	{
		get; internal set;
	} = [];


	/// <summary>Gets the common table expressions that can be referenced at the position.</summary>
	public IReadOnlyList<SqlTableReference> CommonTables
	{
		get; internal set;
	} = [];


	/// <summary>Gets the table that has just been joined, for join conditions (<see cref="SqlCompletionKinds.JOINS"/>); NULL if
	///          none.</summary>
	public SqlTableReference? JoinTable
	{
		get; internal set;
	}


	/// <summary>Gets if the position is right after JOIN, where the joined table follows; a join with its condition can be
	///          suggested (not after CROSS JOIN or NATURAL JOIN).</summary>
	public bool IsJoinTarget
	{
		get; internal set;
	}


	/// <summary>Gets the names of columns that are already listed and are not suggested again, for example in the column list
	///          of an INSERT statement.</summary>
	public IReadOnlySet<string> ExcludedColumns
	{
		get; internal set;
	} = new HashSet<string>(StringComparer.OrdinalIgnoreCase);


	/// <summary>Gets the keywords that fit, in upper case; an entry can consist of several words, for example
	///          <c>ORDER BY</c>.</summary>
	public IReadOnlyList<string> Keywords
	{
		get; internal set;
	} = [];


	/// <summary>Gets the database that a preceding <c>USE</c> statement selects, NULL if there is none.</summary>
	/// <remarks>Unqualified names of objects belong to this database instead of the default database of the connection.</remarks>
	public string? Database
	{
		get; internal set;
	}


	/// <summary>Gets if nothing fits.</summary>
	public bool IsEmpty
	{
		get { return (Kinds == SqlCompletionKinds.NONE); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Returns a string representation of this instance.</summary>
	/// <returns>Returns a description for diagnostics.</returns>
	public override string ToString()
	{
		return $"{Kinds} prefix '{Prefix}'" + ((Qualifier.Count == 0) ? string.Empty : (" qualifier " + string.Join('.', Qualifier))) +
			   " tables [" + string.Join(", ", Tables) + "]";
	}
}
