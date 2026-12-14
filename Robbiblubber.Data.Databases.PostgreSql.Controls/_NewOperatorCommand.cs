namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Operator of the PostgreSQL catalog: it opens a script template.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewOperatorCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewOperatorCommand(): base("new.operator", "postgresql:command.new.operator", "Ope&rator…", 44, PostgreSqlKinds.Operator, false)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("-- The function must exist and take the operands.\n" +
				"CREATE OPERATOR " + schema + ".=== (\n" +
				"    LEFTARG = text,\n" +
				"    RIGHTARG = text,\n" +
				"    FUNCTION = texteq,\n" +
				"    COMMUTATOR = OPERATOR(" + schema + ".===)\n" +
				");\n");
	}
}
