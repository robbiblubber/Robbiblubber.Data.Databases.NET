namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command "Privileges…" of PostgreSQL objects, which opens <see cref="_PrivilegesEditor"/>.</summary>
/// <remarks>It is available for the database, user schemas, relations and their columns, sequences, routines, types and domains
///          outside the system schemas (<see cref="PostgreSqlPrivileges.HasPrivileges"/>).</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _PrivilegesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _PrivilegesCommand(): base("privileges", CatalogCommandKind.PRIVILEGES, "postgresql:command.privileges", "Pri&vileges…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override bool IsAvailable(ICatalogItem item)
	{
		return PostgreSqlPrivileges.HasPrivileges(item);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		return _PrivilegesEditor._EditAsync(context.Item, context);
	}
}
