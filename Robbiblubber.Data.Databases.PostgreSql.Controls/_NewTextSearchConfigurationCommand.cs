namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Text Search Configuration of the PostgreSQL catalog: it opens a script template.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewTextSearchConfigurationCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewTextSearchConfigurationCommand(): base("new.tsconfig", "postgresql:command.new.tsconfig", "Text Search &Configuration…", 50, PostgreSqlKinds.TextSearchConfiguration, false, "postgresql:folder.textsearch")
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("CREATE TEXT SEARCH CONFIGURATION " + schema + ".new_configuration (COPY = pg_catalog.german);\n" +
				"\n" +
				"-- ALTER TEXT SEARCH CONFIGURATION " + schema + ".new_configuration\n" +
				"--     ALTER MAPPING FOR asciiword, word WITH " + schema + ".new_dictionary, german_stem;\n");
	}
}
