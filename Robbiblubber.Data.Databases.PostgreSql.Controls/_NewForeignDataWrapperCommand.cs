namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Foreign Data Wrapper of the PostgreSQL catalog: it opens a script template
///          for a foreign data wrapper.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewForeignDataWrapperCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewForeignDataWrapperCommand(): base("new.fdw", "postgresql:command.new.fdw", "Foreign &Data Wrapper…", 15, PostgreSqlKinds.ForeignDataWrapper, true, "postgresql:folder.foreigndata")
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("-- Foreign data wrappers are usually installed with an extension, for example:\n" +
				"-- CREATE EXTENSION IF NOT EXISTS postgres_fdw;\n" +
				"\n" +
				"CREATE FOREIGN DATA WRAPPER wrapper_name\n" +
				"    HANDLER handler_function\n" +
				"    VALIDATOR validator_function;\n");
	}
}
