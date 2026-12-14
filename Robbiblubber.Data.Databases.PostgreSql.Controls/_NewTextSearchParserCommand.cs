namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Text Search Parser of the PostgreSQL catalog: it opens a script template.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewTextSearchParserCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewTextSearchParserCommand(): base("new.tsparser", "postgresql:command.new.tsparser", "Text Search P&arser…", 52, PostgreSqlKinds.TextSearchParser, false, "postgresql:folder.textsearch")
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("-- Parsers need functions written in C; only superusers can create them.\n" +
				"CREATE TEXT SEARCH PARSER " + schema + ".new_parser (\n" +
				"    START = prsd_start,\n" +
				"    GETTOKEN = prsd_nexttoken,\n" +
				"    END = prsd_end,\n" +
				"    LEXTYPES = prsd_lextype,\n" +
				"    HEADLINE = prsd_headline\n" +
				");\n");
	}
}
