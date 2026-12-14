namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Privileges… of Oracle objects, which opens <see cref="_ObjectPrivilegesEditor"/>.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
internal sealed class _ObjectPrivilegesCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _ObjectPrivilegesCommand(): base("privileges", CatalogCommandKind.PRIVILEGES, "oracle:command.privileges", "Pri&vileges…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for tables, views, materialized views, sequences, procedures, functions, packages and types of user schemas, and for directories.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_ObjectPrivilegesEditor._GetTarget(item) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		return _ObjectPrivilegesEditor._EditAsync(context.Item, context);
	}
}
