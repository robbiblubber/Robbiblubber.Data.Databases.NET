namespace Robbiblubber.Data.Databases.PlugIns.AiAssistant;



/// <summary>This enumeration defines what Joey does with an entry of the run log.</summary>
internal enum _LogAction
{
	/// <summary>Explain what the statement does.</summary>
	EXPLAIN = 0,

	/// <summary>Improve the statement.</summary>
	IMPROVE = 1,

	/// <summary>Explain the error of the statement.</summary>
	ERROR = 2,

	/// <summary>Analyze the execution plan of the statement; a statement that has not been explained is explained first.</summary>
	PLAN = 3
}
