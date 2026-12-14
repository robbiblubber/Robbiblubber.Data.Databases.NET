namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Event Trigger of the PostgreSQL catalog: it opens a script template for an
///          event trigger and its function.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewEventTriggerCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewEventTriggerCommand(): base("new.eventtrigger", "postgresql:command.new.eventtrigger", "E&vent Trigger…", 12, PostgreSqlKinds.EventTrigger, true)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("CREATE OR REPLACE FUNCTION public.event_trigger_function() RETURNS event_trigger\n" +
				"    LANGUAGE plpgsql AS\n" +
				"$$\n" +
				"BEGIN\n" +
				"    RAISE NOTICE 'Command: %', tg_tag;\n" +
				"END;\n" +
				"$$;\n" +
				"\n" +
				"-- Events: ddl_command_start, ddl_command_end, sql_drop, table_rewrite (and login in PostgreSQL 17 and later).\n" +
				"CREATE EVENT TRIGGER event_trigger_name ON ddl_command_end\n" +
				"    -- WHEN TAG IN ('CREATE TABLE', 'ALTER TABLE')\n" +
				"    EXECUTE FUNCTION public.event_trigger_function();\n");
	}
}
