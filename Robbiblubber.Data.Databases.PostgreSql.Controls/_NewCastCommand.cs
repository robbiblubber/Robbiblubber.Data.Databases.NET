namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Cast of the PostgreSQL catalog: it opens a script template for a cast between
///          two data types.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewCastCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewCastCommand(): base("new.cast", "postgresql:command.new.cast", "C&ast…", 18, PostgreSqlKinds.Cast, true)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("-- The function takes the source type and returns the target type.\n" +
				"CREATE CAST (source_type AS target_type)\n" +
				"    WITH FUNCTION public.cast_function(source_type)\n" +
				"    -- WITHOUT FUNCTION (the types are binary coercible)\n" +
				"    -- WITH INOUT (through the text output and input of the types)\n" +
				"    AS ASSIGNMENT;\n" +
				"    -- AS IMPLICIT, or nothing for an explicit cast\n");
	}
}
