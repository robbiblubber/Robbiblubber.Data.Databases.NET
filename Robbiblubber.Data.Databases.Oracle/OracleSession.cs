namespace Robbiblubber.Data.Databases.Oracle;

using System.Globalization;



/// <summary>This class holds a session of an Oracle database, as <see cref="OracleActivity"/> has read it from
///          <c>V$SESSION</c>.</summary>
public sealed class OracleSession
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="sid">Session ID.</param>
	/// <param name="serial">Serial number.</param>
	private OracleSession(int sid, int serial)
	{
		Sid = sid;
		Serial = serial;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a session from a row of the query of <see cref="OracleActivity"/>.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the session.</returns>
	internal static OracleSession _FromRow(object?[] row)
	{
		return new((int) (OracleCatalog._Long(row[0]) ?? 0), (int) (OracleCatalog._Long(row[1]) ?? 0))
		{
			User = OracleCatalog._String(row[2]),
			Schema = OracleCatalog._String(row[3]),
			Status = (OracleCatalog._String(row[4]) ?? string.Empty),
			Type = (OracleCatalog._String(row[5]) ?? string.Empty),
			OsUser = OracleCatalog._String(row[6]),
			Machine = OracleCatalog._String(row[7]),
			Port = (int?) OracleCatalog._Long(row[8]),
			Program = (OracleCatalog._String(row[9]) ?? string.Empty),
			Module = OracleCatalog._String(row[10]),
			Action = OracleCatalog._String(row[11]),
			ClientInfo = OracleCatalog._String(row[12]),
			Service = OracleCatalog._String(row[13]),
			LogonTime = (row[14] as DateTime?),
			StateDuration = _Duration(row[15]),
			SqlId = OracleCatalog._String(row[16]),
			PreviousSqlId = OracleCatalog._String(row[17]),
			Event = OracleCatalog._String(row[18]),
			WaitClass = OracleCatalog._String(row[19]),
			State = OracleCatalog._String(row[20]),
			WaitDuration = ((OracleCatalog._Long(row[21]) is long micro) ? TimeSpan.FromTicks(Math.Max(0, micro) * 10) : null),
			BlockingSession = (int?) OracleCatalog._Long(row[22]),
			FinalBlockingSession = (int?) OracleCatalog._Long(row[23]),
			TransactionStart = (row[24] as DateTime?),
			TransactionDuration = _Duration(row[25]),
			Query = (OracleCatalog._String(row[26]) ?? string.Empty),
			WaitObject = OracleCatalog._String(row[27]),
			Container = OracleCatalog._String(row[28])
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a duration from seconds.</summary>
	/// <param name="value">Value: seconds.</param>
	/// <returns>Returns the duration, never negative; NULL for NULL.</returns>
	private static TimeSpan? _Duration(object? value)
	{
		if(value is null) { return null; }
		return TimeSpan.FromSeconds(Math.Max(0, Math.Round(Convert.ToDouble(value, CultureInfo.InvariantCulture))));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the session ID (<c>SID</c>).</summary>
	public int Sid
	{
		get;
	}


	/// <summary>Gets the serial number (<c>SERIAL#</c>); with the session ID, it names the session for <c>ALTER SYSTEM KILL
	///          SESSION</c>.</summary>
	public int Serial
	{
		get;
	}


	/// <summary>Gets the session as <c>ALTER SYSTEM</c> names it, for example <c>123,4567</c>.</summary>
	public string Key
	{
		get { return Sid.ToString(CultureInfo.InvariantCulture) + "," + Serial.ToString(CultureInfo.InvariantCulture); }
	}


	/// <summary>Gets the user, NULL for background processes.</summary>
	public string? User
	{
		get; private init;
	}


	/// <summary>Gets the current schema.</summary>
	public string? Schema
	{
		get; private init;
	}


	/// <summary>Gets the status: <c>ACTIVE</c> (executing a call), <c>INACTIVE</c>, <c>KILLED</c>, <c>SNIPED</c> or
	///          <c>CACHED</c>.</summary>
	public string Status
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the type: <c>USER</c> or <c>BACKGROUND</c>.</summary>
	public string Type
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets if the session is a user session, not a background process.</summary>
	public bool IsUser
	{
		get { return (Type == "USER"); }
	}


	/// <summary>Gets if the session is executing a call.</summary>
	public bool IsActive
	{
		get { return (Status == "ACTIVE"); }
	}


	/// <summary>Gets the user of the operating system of the client.</summary>
	public string? OsUser
	{
		get; private init;
	}


	/// <summary>Gets the machine of the client.</summary>
	public string? Machine
	{
		get; private init;
	}


	/// <summary>Gets the port of the client, NULL if not known.</summary>
	public int? Port
	{
		get; private init;
	}


	/// <summary>Gets the client as it is shown: machine and port, empty if not known.</summary>
	public string Client
	{
		get
		{
			string machine = (Machine ?? string.Empty);
			return (((machine.Length > 0) && (Port is int port and > 0)) ? (machine + ":" + port.ToString(CultureInfo.InvariantCulture)) : machine);
		}
	}


	/// <summary>Gets the program of the client, for example <c>sqlplus</c>; for background processes the process, for example
	///          <c>oracle@host (PMON)</c>.</summary>
	public string Program
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the module the application has set (<c>DBMS_APPLICATION_INFO</c>).</summary>
	public string? Module
	{
		get; private init;
	}


	/// <summary>Gets the action the application has set.</summary>
	public string? Action
	{
		get; private init;
	}


	/// <summary>Gets the client information the application has set.</summary>
	public string? ClientInfo
	{
		get; private init;
	}


	/// <summary>Gets the application as it is shown: the module, otherwise the program.</summary>
	public string Application
	{
		get { return (string.IsNullOrWhiteSpace(Module) ? Program : Module); }
	}


	/// <summary>Gets the service the session has connected to.</summary>
	public string? Service
	{
		get; private init;
	}


	/// <summary>Gets the container (PDB) of the session, NULL if not known.</summary>
	public string? Container
	{
		get; private init;
	}


	/// <summary>Gets the time of the logon.</summary>
	public DateTime? LogonTime
	{
		get; private init;
	}


	/// <summary>Gets the time since the status changed (<c>LAST_CALL_ET</c>): for active sessions, how long the current call
	///          runs; for inactive sessions, how long they are idle.</summary>
	public TimeSpan? StateDuration
	{
		get; private init;
	}


	/// <summary>Gets the ID of the current statement, NULL if there is none.</summary>
	public string? SqlId
	{
		get; private init;
	}


	/// <summary>Gets the ID of the previous statement.</summary>
	public string? PreviousSqlId
	{
		get; private init;
	}


	/// <summary>Gets the current statement, or the last one of an idle session; empty if it is not known (any more).</summary>
	public string Query
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the event the session waits for or has waited for last, for example <c>enq: TX - row lock
	///          contention</c>.</summary>
	public string? Event
	{
		get; private init;
	}


	/// <summary>Gets the class of the event, for example <c>Application</c> or <c>Idle</c>.</summary>
	public string? WaitClass
	{
		get; private init;
	}


	/// <summary>Gets the wait state: <c>WAITING</c>, or <c>WAITED KNOWN TIME</c>, <c>WAITED SHORT TIME</c> or <c>WAITED UNKNOWN
	///          TIME</c> while the session works.</summary>
	public string? State
	{
		get; private init;
	}


	/// <summary>Gets if the session waits for an event that is not idle.</summary>
	public bool IsWaiting
	{
		get { return ((State == "WAITING") && (WaitClass != "Idle")); }
	}


	/// <summary>Gets the time the session waits or has waited (<c>WAIT_TIME_MICRO</c>).</summary>
	public TimeSpan? WaitDuration
	{
		get; private init;
	}


	/// <summary>Gets the wait as it is shown, for example <c>Application: enq: TX - row lock contention</c>; empty if the
	///          session does not wait or waits for an idle event.</summary>
	public string Wait
	{
		get { return ((IsWaiting && (Event is not null)) ? ((WaitClass is null) ? Event : (WaitClass + ": " + Event)) : string.Empty); }
	}


	/// <summary>Gets the session that blocks this one directly, NULL if it is not blocked.</summary>
	public int? BlockingSession
	{
		get; private init;
	}


	/// <summary>Gets the session at the start of the chain that blocks this one, NULL if it is not blocked.</summary>
	public int? FinalBlockingSession
	{
		get; private init;
	}


	/// <summary>Gets the object whose row the session waits for, for example <c>RQOON.EMP</c>; NULL if it does not wait for a
	///          row.</summary>
	public string? WaitObject
	{
		get; private init;
	}


	/// <summary>Gets the start of the open transaction, NULL if there is none.</summary>
	public DateTime? TransactionStart
	{
		get; private init;
	}


	/// <summary>Gets how long the open transaction runs, NULL if there is none.</summary>
	public TimeSpan? TransactionDuration
	{
		get; private init;
	}


	/// <summary>Gets the number of locks of the session in the snapshot.</summary>
	public int LockCount
	{
		get; internal set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Key + " " + (User ?? Program) + " (" + Status + ")";
	}
}
