namespace Robbiblubber.Data.Databases.Sqlite;

using Robbiblubber.Localization;



/// <summary>This class implements the action Drop of SQLite constraints: the table is rebuilt without the constraint.</summary>
/// <remarks>The statements shown for confirmation are those of the definition the constraint has been read from; the action reads
///          the definition again and changes the table with <see cref="SqliteCatalog.ApplyTableAsync"/>. The object that contains
///          the constraint, its table, is reloaded afterwards, so the flags of the columns are updated as well.</remarks>
internal sealed class _SqliteConstraintDropAction: CatalogSqlAction
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	internal _SqliteConstraintDropAction(): base("drop", "databases:action.drop", "Drop",
												 (CatalogActionOption.CONFIRM | CatalogActionOption.DESTRUCTIVE | CatalogActionOption.REFRESH_OWNER), _GetScript)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the statements that drop a constraint as a script.</summary>
	/// <param name="item">Constraint.</param>
	/// <returns>Returns the script.</returns>
	private static string _GetScript(ICatalogItem item)
	{
		return string.Join(";\n", ((item as SqliteConstraintItem)?._GetDropStatements() ?? [])) + ";";
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] CatalogSqlAction                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <exception cref="ArgumentException">Thrown when the item is no SQLite constraint.</exception>
	/// <exception cref="InvalidOperationException">Thrown when the table does not have the constraint any more or the change is
	///                                              invalid.</exception>
	public override async ValueTask ExecuteAsync(ICatalogItem item, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(item);
		if(item is not SqliteConstraintItem constraint) { throw new ArgumentException("The item is no SQLite constraint.", nameof(item)); }

		SqliteTableDefinition original = await constraint.Table.GetTableDefinitionAsync(cancellationToken).ConfigureAwait(false);
		SqliteTableDefinition target = (constraint._GetTargetDefinition(original) ??
										throw new InvalidOperationException("sqlite:constraint.error.missing".LookUp("The table $TABLE does not have the constraint $NAME any more.",
																													 ("TABLE", constraint.Table.Name), ("NAME", constraint.Name))));

		await ((SqliteCatalog) constraint.Catalog).ApplyTableAsync(original, target, cancellationToken).ConfigureAwait(false);
		CatalogSqlAction.GetOwner(item)?.Invalidate();
	}
}
