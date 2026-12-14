namespace Robbiblubber.Data.Databases;

using System.Text;



/// <summary>This class represents the execution plan of a statement, the result of an explanation
///          (<see cref="SqlExecutionOptions.Explain"/>).</summary>
/// <remarks>The plan is a tree of steps (<see cref="SqlPlanNode"/>); the steps at the top level are executed one after the other.</remarks>
public sealed class SqlPlan: SqlResult
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="statement">Statement.</param>
	/// <param name="nodes">Steps at the top level.</param>
	public SqlPlan(SqlStatement? statement, IEnumerable<SqlPlanNode> nodes): base(statement)
	{
		ArgumentNullException.ThrowIfNull(nodes);
		Nodes = nodes.ToList();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the steps at the top level.</summary>
	public IReadOnlyList<SqlPlanNode> Nodes
	{
		get;
	}


	/// <summary>Gets or sets the plan as the DBMS has written it, for its own tools; NULL if the DBMS has no such format.</summary>
	/// <remarks>Clients offer to save it, for example as <c>.sqlplan</c> file for SQL Server Management Studio.</remarks>
	public SqlPlanDocument? Document
	{
		get; init;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the plan as indented lines, two spaces per level.</summary>
	/// <param name="format">Function that formats the further values of the steps, NULL for <see cref="object.ToString"/>.</param>
	/// <returns>Returns the text, with a line break after each step.</returns>
	public string ToText(Func<object?, string>? format = null)
	{
		StringBuilder rval = new();
		foreach(SqlPlanNode i in Nodes) { i.Write(rval, string.Empty, format); }

		return rval.ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return ToText();
	}
}
