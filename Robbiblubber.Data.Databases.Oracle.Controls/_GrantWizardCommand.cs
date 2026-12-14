namespace Robbiblubber.Data.Databases.Oracle.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Grant Wizard… of Oracle schemas, which opens <see cref="_GrantWizardEditor"/>.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(OracleProviderDescriptor.KEY)]
internal sealed class _GrantWizardCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _GrantWizardCommand(): base("grantwizard", CatalogCommandKind.PRIVILEGES, "oracle:command.grantwizard", "&Grant Wizard…", 15)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for user schemas and their folders of tables, views, materialized views, sequences, procedures, functions, packages and types; from a folder, its objects are selected.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_GrantWizardEditor._GetTarget(item) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		return _GrantWizardEditor._ShowAsync(context.Item, context);
	}
}
