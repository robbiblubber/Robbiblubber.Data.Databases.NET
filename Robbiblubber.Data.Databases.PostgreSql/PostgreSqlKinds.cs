namespace Robbiblubber.Data.Databases.PostgreSql;



/// <summary>This class defines the PostgreSQL-specific kinds of catalog items.</summary>
/// <remarks>Kinds with a common base (<see cref="CatalogKind.Base"/>) are shown with the image of the base kind if the visuals
///          have none of their own; texts are looked up with <c>postgresql:kind.</c> and the part of the key after the dot.</remarks>
public static class PostgreSqlKinds
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Foreign table.</summary>
	public static readonly CatalogKind ForeignTable = new("postgresql.foreigntable", "Foreign Table", CatalogKind.Table);

	/// <summary>Trigger function: a function that returns <c>trigger</c> or <c>event_trigger</c>.</summary>
	public static readonly CatalogKind TriggerFunction = new("postgresql.triggerfunction", "Trigger Function", CatalogKind.Function);

	/// <summary>Aggregate function.</summary>
	public static readonly CatalogKind Aggregate = new("postgresql.aggregate", "Aggregate", CatalogKind.Function);

	/// <summary>Operator.</summary>
	public static readonly CatalogKind Operator = new("postgresql.operator", "Operator", CatalogKind.Function);

	/// <summary>Domain.</summary>
	public static readonly CatalogKind Domain = new("postgresql.domain", "Domain", CatalogKind.UserDefinedType);

	/// <summary>Collation.</summary>
	public static readonly CatalogKind Collation = new("postgresql.collation", "Collation");

	/// <summary>Text search configuration.</summary>
	public static readonly CatalogKind TextSearchConfiguration = new("postgresql.tsconfig", "Text Search Configuration");

	/// <summary>Text search dictionary.</summary>
	public static readonly CatalogKind TextSearchDictionary = new("postgresql.tsdictionary", "Text Search Dictionary");

	/// <summary>Text search parser.</summary>
	public static readonly CatalogKind TextSearchParser = new("postgresql.tsparser", "Text Search Parser");

	/// <summary>Text search template.</summary>
	public static readonly CatalogKind TextSearchTemplate = new("postgresql.tstemplate", "Text Search Template");

	/// <summary>Extension.</summary>
	public static readonly CatalogKind Extension = new("postgresql.extension", "Extension");

	/// <summary>Rule of a table or view (<c>CREATE RULE</c>); shown like a trigger.</summary>
	public static readonly CatalogKind Rule = new("postgresql.rule", "Rule", CatalogKind.Trigger);

	/// <summary>Row level security policy of a table (<c>CREATE POLICY</c>); shown like a privilege.</summary>
	public static readonly CatalogKind Policy = new("postgresql.policy", "Policy", CatalogKind.Privilege);

	/// <summary>Database of the server in the folder "Databases" (<see cref="PostgreSqlServerDatabaseItem"/>); the database of the
	///          connection, the root of the catalog, is a <see cref="CatalogKind.Database"/>.</summary>
	/// <remarks>It has no base kind, so it is not taken for a container of objects, as databases in qualified names are.</remarks>
	public static readonly CatalogKind Database = new("postgresql.database", "Database");

	/// <summary>Tablespace of the server (<see cref="PostgreSqlTablespaceItem"/>).</summary>
	public static readonly CatalogKind Tablespace = new("postgresql.tablespace", "Tablespace");

	/// <summary>Event trigger of the database (<c>CREATE EVENT TRIGGER</c>); shown like a trigger.</summary>
	public static readonly CatalogKind EventTrigger = new("postgresql.eventtrigger", "Event Trigger", CatalogKind.Trigger);

	/// <summary>Publication of logical replication (<c>CREATE PUBLICATION</c>).</summary>
	public static readonly CatalogKind Publication = new("postgresql.publication", "Publication");

	/// <summary>Subscription of logical replication (<c>CREATE SUBSCRIPTION</c>).</summary>
	public static readonly CatalogKind Subscription = new("postgresql.subscription", "Subscription");

	/// <summary>Foreign data wrapper (<c>CREATE FOREIGN DATA WRAPPER</c>).</summary>
	/// <remarks>It has no base kind, so it is not taken for a package; the visuals show it with the image of packages.</remarks>
	public static readonly CatalogKind ForeignDataWrapper = new("postgresql.fdw", "Foreign Data Wrapper");

	/// <summary>Foreign server (<c>CREATE SERVER</c>).</summary>
	/// <remarks>It has no base kind, so it is not taken for a container of objects, as servers in qualified names are; the visuals
	///          show it with the image of servers.</remarks>
	public static readonly CatalogKind ForeignServer = new("postgresql.foreignserver", "Foreign Server");

	/// <summary>User mapping of a foreign server (<c>CREATE USER MAPPING</c>).</summary>
	public static readonly CatalogKind UserMapping = new("postgresql.usermapping", "User Mapping");

	/// <summary>Cast between two data types (<c>CREATE CAST</c>).</summary>
	/// <remarks>It has no base kind, so it is not taken for a function; the visuals show it with the image of functions.</remarks>
	public static readonly CatalogKind Cast = new("postgresql.cast", "Cast");

	/// <summary>Procedural language (<c>CREATE LANGUAGE</c>).</summary>
	/// <remarks>It has no base kind; the visuals show it with the image of packages.</remarks>
	public static readonly CatalogKind Language = new("postgresql.language", "Language");
}
