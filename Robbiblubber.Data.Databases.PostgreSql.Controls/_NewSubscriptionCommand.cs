namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › Subscription of the PostgreSQL catalog: it opens a script template for a
///          subscription of logical replication.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewSubscriptionCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewSubscriptionCommand(): base("new.subscription", "postgresql:command.new.subscription", "Su&bscription…", 14, PostgreSqlKinds.Subscription, true)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("-- The tables must exist in this database; the subscription copies their data and then applies the changes.\n" +
				"CREATE SUBSCRIPTION subscription_name\n" +
				"    CONNECTION 'host=host_name port=5432 dbname=database_name user=user_name password=password'\n" +
				"    PUBLICATION publication_name\n" +
				"    WITH (enabled = true, copy_data = true);\n");
	}
}
