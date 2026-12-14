namespace Robbiblubber.Data.Databases.SqlServer.Controls;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class implements the command Permissions… of SQL Server: the permissions on tables, views, procedures,
///          functions, sequences, synonyms, schemas, databases and the server.</summary>
[SupportedOSPlatform("windows")]
[CatalogCommand(SqlServerProviderDescriptor.KEY)]
internal sealed class _PermissionsCommand: _EditorCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public _PermissionsCommand(): base("permissions", CatalogCommandKind.PRIVILEGES, "sqlserver:command.permissions", "Pe&rmissions…", 10)
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the securable of an item.</summary>
	/// <param name="item">Item.</param>
	/// <returns>Returns the securable and its name for the title, NULL if the item has no permissions that the editor can
	///          change.</returns>
	internal static (SqlServerPermissionSet Securable, string Name)? _GetTarget(ICatalogItem item)
	{
		static SqlServerPermissionSet object_(SqlServerDatabaseItem database, string schema, string name, CatalogKind kind, string? type = null)
		{
			return new(_SqlServerEditors._Database(database), SqlServerPermissionSet.OBJECT, schema, name, kind, type);
		}

		switch(item)
		{
			case SqlServerTableItem t when ((t.Kind == CatalogKind.Table) || (t.Kind == CatalogKind.View)) && _SqlServerEditors._IsUserObject(t, t.Kind):
				return (object_(t.Database, t.Schema.Name, t.Name, t.Kind), t.QualifiedName);
			case SqlServerSynonymItem y when _SqlServerEditors._IsUserObject(y, CatalogKind.Synonym):
				return (object_(y.Database, y.Schema.Name, y.Name, CatalogKind.Synonym), y.QualifiedName);
			case SqlServerObjectItem { Database: not null, Schema: not null } o when ((o.Kind == CatalogKind.Procedure) || (o.Kind == CatalogKind.Function) || (o.Kind == CatalogKind.Sequence)) &&
																					   _SqlServerEditors._IsUserObject(o, o.Kind):
				return (object_(o.Database, o.Schema, o.Name, o.Kind, o.ObjectType), o.QualifiedName);
			case SqlServerSchemaItem s when _IsUserSchema(s):
				return (new SqlServerPermissionSet(_SqlServerEditors._Database(s.Database), SqlServerPermissionSet.SCHEMA, s.Name, null, CatalogKind.Schema), s.QualifiedName);
			case SqlServerDatabaseItem { IsAccessible: true } d:
				return (new SqlServerPermissionSet(_SqlServerEditors._Database(d), SqlServerPermissionSet.DATABASE, null, null, CatalogKind.Database), d.Name);
			case SqlServerServerItem v:
				return (new SqlServerPermissionSet(null, SqlServerPermissionSet.SERVER, null, null, CatalogKind.Server), v.Name);
		}
		return null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] _EditorCommand                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Available for the tables, views, procedures, functions, sequences, synonyms and schemas of users, for the
	///          databases that can be accessed and for the server.</remarks>
	public override bool IsAvailable(ICatalogItem item)
	{
		return (_GetTarget(item) is not null);
	}


	/// <inheritdoc/>
	public override Task<CatalogCommandResult> ExecuteAsync(CatalogCommandContext context)
	{
		ArgumentNullException.ThrowIfNull(context);
		if(_GetTarget(context.Item) is not { } target) { return Task.FromResult(CatalogCommandResult.None); }

		return _PermissionsEditor._EditAsync(context.Item.Catalog, target.Name, target.Securable, context);
	}
}
