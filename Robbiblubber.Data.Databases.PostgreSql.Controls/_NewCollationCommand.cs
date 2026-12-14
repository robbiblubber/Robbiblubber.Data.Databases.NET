namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Collation of the PostgreSQL catalog: it opens a script template.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewCollationCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewCollationCommand(): base("new.collation", "postgresql:command.new.collation", "&Collation…", 43, PostgreSqlKinds.Collation, false)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("CREATE COLLATION " + schema + ".new_collation (provider = icu, locale = 'de-AT');\n" +
				"\n" +
				"-- Case-insensitive comparison (ICU):\n" +
				"-- CREATE COLLATION " + schema + ".case_insensitive (provider = icu, locale = 'und-u-ks-level2', deterministic = false);\n" +
				"-- CREATE COLLATION " + schema + ".new_collation FROM \"C\";\n");
	}
}
