namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Text Search Dictionary of the PostgreSQL catalog: it opens a script template.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewTextSearchDictionaryCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewTextSearchDictionaryCommand(): base("new.tsdictionary", "postgresql:command.new.tsdictionary", "Text Search &Dictionary…", 51, PostgreSqlKinds.TextSearchDictionary, false, "postgresql:folder.textsearch")
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("CREATE TEXT SEARCH DICTIONARY " + schema + ".new_dictionary (\n" +
				"    TEMPLATE = pg_catalog.simple,\n" +
				"    STOPWORDS = german\n" +
				");\n");
	}
}
