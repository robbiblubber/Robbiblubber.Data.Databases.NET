namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Localization;



/// <summary>This class implements the command Properties… for PostgreSQL constraints: the table properties with the constraint selected.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _ConstraintPropertiesCommand: ICatalogCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalogCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string Key
	{
		get { return "properties.constraint"; }
	}


	/// <inheritdoc/>
	public CatalogCommandKind Kind
	{
		get { return CatalogCommandKind.PROPERTIES; }
	}


	/// <inheritdoc/>
	public string Text
	{
		get { return "dbclient:command.properties".LookUp("Properties…"); }
	}


	/// <inheritdoc/>
	public int Order
	{
		get { return 20; }
	}


	/// <inheritdoc/>
	/// <remarks>Available for constraints of tables the table editor shows. The primary key is shown on the "Columns" page, UNIQUE and CHECK constraints on the "Constraints" page, foreign keys on the "Foreign Keys" page.</remarks>
	public bool IsAvailable(ICatalogItem item)
	{
		return ((item is PostgreSqlConstraintItem constraint) && _PostgreSqlEditors._IsTable(constraint.Table));
	}


	/// <inheritdoc/>
	public Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		PostgreSqlConstraintItem constraint = ((context.Item as PostgreSqlConstraintItem) ?? throw new InvalidOperationException("The item is no constraint."));
		if(constraint.ConstraintType == CatalogConstraintType.PRIMARY_KEY) { return _TableEditor._EditAsync(constraint.Table, context, column: constraint.Columns.FirstOrDefault()); }
		return _TableEditor._EditAsync(constraint.Table, context, constraint: constraint.Name);
	}
}
