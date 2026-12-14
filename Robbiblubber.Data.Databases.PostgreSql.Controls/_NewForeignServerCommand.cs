namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Foreign Server of the PostgreSQL catalog: it opens a script template for a
///          foreign server.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewForeignServerCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewForeignServerCommand(): base("new.foreignserver", "postgresql:command.new.foreignserver", "Foreign &Server…", 16, PostgreSqlKinds.ForeignServer, true, "postgresql:folder.foreigndata")
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("CREATE SERVER server_name\n" +
				"    FOREIGN DATA WRAPPER postgres_fdw\n" +
				"    OPTIONS (host 'host_name', port '5432', dbname 'database_name');\n");
	}
}
