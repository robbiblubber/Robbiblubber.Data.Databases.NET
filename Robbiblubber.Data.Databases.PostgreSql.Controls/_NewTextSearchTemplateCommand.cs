namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Text Search Template of the PostgreSQL catalog: it opens a script template.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewTextSearchTemplateCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewTextSearchTemplateCommand(): base("new.tstemplate", "postgresql:command.new.tstemplate", "Text Search T&emplate…", 53, PostgreSqlKinds.TextSearchTemplate, false, "postgresql:folder.textsearch")
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("-- Templates need functions written in C; only superusers can create them.\n" +
				"CREATE TEXT SEARCH TEMPLATE " + schema + ".new_template (\n" +
				"    INIT = dsimple_init,\n" +
				"    LEXIZE = dsimple_lexize\n" +
				");\n");
	}
}
