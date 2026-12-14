namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;



/// <summary>This enumeration defines what Joey does with a table or view of the explorer.</summary>
internal enum _CatalogAction
{
	/// <summary>Describe what the table is for: its columns, keys and relations.</summary>
	DESCRIBE = 0,

	/// <summary>Write example queries for the table.</summary>
	QUERIES = 1,

	/// <summary>Write documentation of the table in Markdown.</summary>
	DOCUMENT = 2
}
