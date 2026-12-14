namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Foreign Table of the PostgreSQL catalog: it opens a script template.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewForeignTableCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewForeignTableCommand(): base("new.foreigntable", "postgresql:command.new.foreigntable", "F&oreign Table…", 8, PostgreSqlKinds.ForeignTable, false)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("-- The foreign server must exist (Foreign Data › Foreign Servers).\n" +
				"CREATE FOREIGN TABLE " + schema + ".new_foreign_table (\n" +
				"    id integer NOT NULL,\n" +
				"    name text\n" +
				")\n" +
				"    SERVER server_name\n" +
				"    OPTIONS (schema_name 'public', table_name 'remote_table');\n" +
				"\n" +
				"-- IMPORT FOREIGN SCHEMA public FROM SERVER server_name INTO " + schema + ";\n");
	}
}
