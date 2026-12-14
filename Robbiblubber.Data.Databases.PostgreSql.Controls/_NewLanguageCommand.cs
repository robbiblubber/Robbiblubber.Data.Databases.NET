namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Language of the PostgreSQL catalog: it opens a script template for a procedural
///          language.</summary>
/// <remarks>Most procedural languages are installed as extensions, so the template installs one and shows
///          <c>CREATE LANGUAGE</c> as a comment.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewLanguageCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewLanguageCommand(): base("new.language", "postgresql:command.new.language", "&Language…", 19, PostgreSqlKinds.Language, true)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("-- Procedural languages are installed as extensions, for example plperl, plpython3u or pltcl.\n" +
				"-- Untrusted languages (ending in u) can only be installed by superusers.\n" +
				"CREATE EXTENSION IF NOT EXISTS plperl;\n" +
				"\n" +
				"-- A language with handler functions of its own:\n" +
				"-- CREATE TRUSTED LANGUAGE language_name\n" +
				"--     HANDLER public.language_handler\n" +
				"--     INLINE public.language_inline\n" +
				"--     VALIDATOR public.language_validator;\n");
	}
}
