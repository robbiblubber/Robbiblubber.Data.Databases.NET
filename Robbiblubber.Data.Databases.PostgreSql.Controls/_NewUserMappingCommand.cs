namespace Robbiblubber.Data.Databases.PostgreSql.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command New › User Mapping of the PostgreSQL catalog: it opens a script template for a
///          user mapping of a foreign server.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(PostgreSqlProviderDescriptor.KEY)]
internal sealed class _NewUserMappingCommand: _TemplateCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _NewUserMappingCommand(): base("new.usermapping", "postgresql:command.new.usermapping", "&User Mapping…", 17, PostgreSqlKinds.UserMapping, true, "postgresql:folder.foreigndata")
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _TemplateCommand                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override string _GetTemplate(string? schema)
	{
		return ("CREATE USER MAPPING FOR CURRENT_USER\n" +
				"    SERVER server_name\n" +
				"    OPTIONS (user 'remote_user', password 'password');\n");
	}
}
