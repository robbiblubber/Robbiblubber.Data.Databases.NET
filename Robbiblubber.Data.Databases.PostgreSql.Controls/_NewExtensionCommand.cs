namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Extension… for PostgreSQL databases, which opens a template for
///          an extension in the editor.</summary>
/// <remarks>Available for the database and its "Extensions" folder.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewExtensionCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewExtensionCommand(): base("new.extension", "postgresql:command.new.extension", "&Extension…", 11, PostgreSqlKinds.Extension, true)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("-- SELECT name, default_version, comment FROM pg_available_extensions WHERE installed_version IS NULL ORDER BY name;\n" +
				"\n" +
				"CREATE EXTENSION IF NOT EXISTS extension_name;\n");
	}
}
