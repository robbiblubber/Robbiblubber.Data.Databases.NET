namespace Robbiblubber.Data.Databases;



/// <summary>Classes that implement this interface are constraint items: primary keys, foreign keys, UNIQUE and CHECK constraints
///          of a table.</summary>
/// <remarks><para>Constraints have the kind <see cref="CatalogKind.Constraint"/>. Tables show them in a folder of their own, also
///          those that are declared with a column.</para>
///          <para>Constraints without a name have a short text as their name, for example <c>CHECK (total &gt; 0)</c>
///          (<see cref="IsNamed"/>).</para></remarks>
public interface IConstraintItem: ICatalogItem
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the type of the constraint.</summary>
	public CatalogConstraintType ConstraintType { get; }


	/// <summary>Gets if the constraint has a name; otherwise <see cref="ICatalogItem.Name"/> is a short text of the constraint.</summary>
	public bool IsNamed { get; }


	/// <summary>Gets the columns of the constraint, empty for a CHECK constraint.</summary>
	public IReadOnlyList<string> Columns { get; }


	/// <summary>Gets the qualified name of the referenced table of a foreign key, NULL for other constraints.</summary>
	/// <remarks>The name is written like <see cref="IColumnItem.ReferencedTable"/>, so it can be found with
	///          <see cref="ICatalog.FindAsync"/>.</remarks>
	public string? ReferencedTable { get; }


	/// <summary>Gets the referenced columns of a foreign key, empty for other constraints and for a foreign key that refers to the
	///          primary key.</summary>
	public IReadOnlyList<string> ReferencedColumns { get; }


	/// <summary>Gets the condition of a CHECK constraint, NULL for other constraints.</summary>
	public string? Expression { get; }
}
