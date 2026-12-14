namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Publication of the PostgreSQL catalog: it opens a script template for a
///          publication of logical replication.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewPublicationCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewPublicationCommand(): base("new.publication", "postgresql:command.new.publication", "P&ublication…", 13, PostgreSqlKinds.Publication, true)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("-- Logical replication needs wal_level = logical on the server.\n" +
				"CREATE PUBLICATION publication_name\n" +
				"    FOR TABLE schema_name.table_name\n" +
				"    -- FOR ALL TABLES\n" +
				"    -- FOR TABLES IN SCHEMA schema_name (PostgreSQL 15 and later)\n" +
				"    WITH (publish = 'insert, update, delete, truncate');\n");
	}
}
