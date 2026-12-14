namespace Robbiblubber.Data.Databases.MariaDb;

using System.Data.Common;

using MySqlConnector;

using Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class provides the settings of MySqlConnector that the provider needs.</summary>
internal static class _MariaDbConnection
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds the keywords every connection needs: no pooling, user variables.</summary>
	/// <param name="builder">Builder.</param>
	internal static void _Configure(DbConnectionStringBuilder builder)
	{
		builder["Pooling"] = false;
		builder["AllowUserVariables"] = true;
	}


	/// <summary>Adds the keywords of the protocol.</summary>
	/// <param name="builder">Builder.</param>
	/// <param name="protocol">Protocol.</param>
	/// <param name="pipeName">Name of the named pipe, empty for the default.</param>
	internal static void _ConfigureProtocol(DbConnectionStringBuilder builder, MySqlBaseProtocol protocol, string pipeName)
	{
		switch(protocol)
		{
			case MySqlBaseProtocol.NAMED_PIPE:
				builder["ConnectionProtocol"] = "Pipe";
				if(pipeName.Trim().Length > 0) { builder["PipeName"] = pipeName.Trim(); }
				break;
			case MySqlBaseProtocol.UNIX_SOCKET:
				builder["ConnectionProtocol"] = "Unix";
				break;
		}
	}


	/// <summary>Observes the messages of a connection.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="add">Function that adds a message.</param>
	/// <returns>Returns the object that ends the observation, NULL if the connection is no connection of MySqlConnector.</returns>
	internal static IDisposable? _Observe(DbConnection connection, Action<SqlMessageSeverity, int, string> add)
	{
		if(connection is not MySqlConnection cn) { return null; }

		void handler(object sender, MySqlInfoMessageEventArgs e)
		{
			foreach(MySqlError i in e.Errors) { add(MySqlBaseInterpreter._GetSeverity(i.Level), (int) i.ErrorCode, i.Message); }
		}

		cn.InfoMessage += handler;
		return new _Observation(() => cn.InfoMessage -= handler);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Observation                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class ends an observation when it is disposed.</summary>
	/// <param name="end">Action that ends the observation.</param>
	private sealed class _Observation(Action end): IDisposable
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// private members                                                                                              //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Action that ends the observation, NULL once it has been called.</summary>
		private Action? _End = end;



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] IDisposable                                                                                      //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public void Dispose()
		{
			Interlocked.Exchange(ref _End, null)?.Invoke();
		}
	}
}
