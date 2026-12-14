namespace Robbiblubber.Data.Databases.PlugIns;



/// <summary>This enumeration defines which connection a plug-in works with.</summary>
public enum PlugInConnection
{
	/// <summary>A connection of its own to the database of the window: it does not see the uncommitted changes of the script tabs
	///          and does not take part in their transactions. A bulk insert commits its rows itself.</summary>
	SEPARATE = 0,

	/// <summary>The connection of the selected script tab: it sees its uncommitted changes. Rows of a bulk insert are inserted in
	///          its transaction (a transaction is begun if none is open), recorded in its transaction log and committed or rolled
	///          back by the user, as if a script had inserted them. The tab is connected first if it is not.</summary>
	SCRIPT_TAB = 1
}
