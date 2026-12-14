namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Schema… for PostgreSQL databases, which opens a template for
///          a schema in the editor.</summary>
/// <remarks>Available for the database and its "Schemas" folder.</remarks>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewSchemaCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewSchemaCommand(): base("new.schema", "postgresql:command.new.schema", "Sc&hema…", 10, CatalogKind.Schema, true)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("CREATE SCHEMA new_schema AUTHORIZATION CURRENT_USER;\n" +
				"\n" +
				"-- COMMENT ON SCHEMA new_schema IS 'Description';\n");
	}
}
