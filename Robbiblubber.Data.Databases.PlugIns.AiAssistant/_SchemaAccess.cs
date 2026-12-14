namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;



/// <summary>This enumeration defines when the assistant sends the structure of the database (tables, columns, keys) to the
///          model.</summary>
internal enum _SchemaAccess
{
	/// <summary>The assistant asks before it sends the structure: once, always for the connection, or not.</summary>
	ASK = 0,

	/// <summary>The structure is sent without asking.</summary>
	ALWAYS = 1,

	/// <summary>The structure is never sent.</summary>
	NEVER = 2
}
