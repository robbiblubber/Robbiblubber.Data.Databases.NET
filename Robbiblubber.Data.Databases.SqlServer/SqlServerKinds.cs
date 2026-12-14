namespace Robbiblubber.Data.Databases.SqlServer;



/// <summary>This class provides the kinds of catalog items that only SQL Server has.</summary>
public static class SqlServerKinds
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static members                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Login of the server.</summary>
	public static readonly CatalogKind Login = new("sqlserver.login", "Login");

	/// <summary>Server role.</summary>
	public static readonly CatalogKind ServerRole = new("sqlserver.serverrole", "Server Role", CatalogKind.Role);

	/// <summary>Application role of a database.</summary>
	public static readonly CatalogKind ApplicationRole = new("sqlserver.approle", "Application Role", CatalogKind.Role);

	/// <summary>Credential of the server.</summary>
	public static readonly CatalogKind Credential = new("sqlserver.credential", "Credential");

	/// <summary>Linked server.</summary>
	public static readonly CatalogKind LinkedServer = new("sqlserver.linkedserver", "Linked Server");

	/// <summary>Job of the SQL Server Agent.</summary>
	public static readonly CatalogKind AgentJob = new("sqlserver.job", "Job");

	/// <summary>Default constraint of a column.</summary>
	public static readonly CatalogKind DefaultConstraint = new("sqlserver.default", "Default Constraint");

	/// <summary>Statistics of a table or view.</summary>
	public static readonly CatalogKind Statistic = new("sqlserver.statistic", "Statistics");

	/// <summary>Partition of a table.</summary>
	public static readonly CatalogKind Partition = new("sqlserver.partition", "Partition");

	/// <summary>Filegroup of a database.</summary>
	public static readonly CatalogKind Filegroup = new("sqlserver.filegroup", "Filegroup");

	/// <summary>Data or log file of a database.</summary>
	public static readonly CatalogKind DatabaseFile = new("sqlserver.file", "File");

	/// <summary>Partition function.</summary>
	public static readonly CatalogKind PartitionFunction = new("sqlserver.partitionfunction", "Partition Function");

	/// <summary>Partition scheme.</summary>
	public static readonly CatalogKind PartitionScheme = new("sqlserver.partitionscheme", "Partition Scheme");

	/// <summary>Full-text catalog.</summary>
	public static readonly CatalogKind FullTextCatalog = new("sqlserver.fulltextcatalog", "Full-Text Catalog");

	/// <summary>Object of a kind that the catalog only shows with its properties and definition, for example a rule, a queue
	///          or an XML schema collection.</summary>
	public static readonly CatalogKind Object = new("sqlserver.object", "Object");
}
