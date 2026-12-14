namespace Robbiblubber.Data.Databases.Oracle;

using System.Globalization;



/// <summary>This class holds a lock of a session of an Oracle database, as <see cref="OracleActivity"/> has read it from
///          <c>V$LOCK</c>.</summary>
/// <remarks>The snapshot contains the locks of the types <c>TM</c> (tables), <c>TX</c> (transactions) and <c>UL</c> (user
///          locks of <c>DBMS_LOCK</c>), and every lock a session waits for.</remarks>
public sealed class OracleLock
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="sid">Session ID.</param>
	private OracleLock(int sid)
	{
		Sid = sid;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a lock from a row of the query of <see cref="OracleActivity"/>.</summary>
	/// <param name="row">Row.</param>
	/// <returns>Returns the lock.</returns>
	internal static OracleLock _FromRow(object?[] row)
	{
		return new((int) (OracleCatalog._Long(row[0]) ?? 0))
		{
			LockType = (OracleCatalog._String(row[1]) ?? string.Empty),
			HeldMode = (int) (OracleCatalog._Long(row[2]) ?? 0),
			RequestedMode = (int) (OracleCatalog._Long(row[3]) ?? 0),
			Id1 = (OracleCatalog._Long(row[4]) ?? 0),
			Id2 = (OracleCatalog._Long(row[5]) ?? 0),
			Duration = TimeSpan.FromSeconds(Math.Max(0, OracleCatalog._Long(row[6]) ?? 0)),
			IsBlocking = ((OracleCatalog._Long(row[7]) ?? 0) == 1),
			Owner = OracleCatalog._String(row[8]),
			ObjectName = OracleCatalog._String(row[9])
		};
	}


	/// <summary>Gets the name of a lock mode.</summary>
	/// <param name="mode">Mode: 0 to 6.</param>
	/// <returns>Returns the name as Oracle documents it, for example <c>Row-X (SX)</c>.</returns>
	internal static string _ModeName(int mode)
	{
		return mode switch
		{
			0 => "None",
			1 => "Null (N)",
			2 => "Row-S (SS)",
			3 => "Row-X (SX)",
			4 => "Share (S)",
			5 => "S/Row-X (SSX)",
			6 => "Exclusive (X)",
			_ => mode.ToString(CultureInfo.InvariantCulture)
		};
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the session ID of the session that holds or requests the lock.</summary>
	public int Sid
	{
		get;
	}


	/// <summary>Gets the type, for example <c>TM</c> (DML lock of a table) or <c>TX</c> (transaction).</summary>
	public string LockType
	{
		get; private init;
	} = string.Empty;


	/// <summary>Gets the mode in which the lock is held, 0 if it is not held.</summary>
	public int HeldMode
	{
		get; private init;
	}


	/// <summary>Gets the mode in which the lock is requested, 0 if the session does not wait for it.</summary>
	public int RequestedMode
	{
		get; private init;
	}


	/// <summary>Gets if the lock is held, not waited for.</summary>
	public bool Granted
	{
		get { return (RequestedMode == 0); }
	}


	/// <summary>Gets the mode as it is shown: the held mode, or the requested mode of a lock that is waited for.</summary>
	public string Mode
	{
		get { return _ModeName(Granted ? HeldMode : RequestedMode); }
	}


	/// <summary>Gets the first identifier of the lock (<c>ID1</c>), for <c>TM</c> the object ID of the table.</summary>
	public long Id1
	{
		get; private init;
	}


	/// <summary>Gets the second identifier of the lock (<c>ID2</c>).</summary>
	public long Id2
	{
		get; private init;
	}


	/// <summary>Gets how long the lock is held or waited for (<c>CTIME</c>).</summary>
	public TimeSpan Duration
	{
		get; private init;
	}


	/// <summary>Gets if another session waits for the lock.</summary>
	public bool IsBlocking
	{
		get; private init;
	}


	/// <summary>Gets the owner of the table of a <c>TM</c> lock, NULL for other locks or tables the user may not see.</summary>
	public string? Owner
	{
		get; private init;
	}


	/// <summary>Gets the table of a <c>TM</c> lock, NULL for other locks or tables the user may not see.</summary>
	public string? ObjectName
	{
		get; private init;
	}


	/// <summary>Gets what the lock is held on as it is shown: the table of a <c>TM</c> lock, otherwise the type with its
	///          identifiers, for example <c>TX 524318/1492</c>.</summary>
	public string Target
	{
		get
		{
			if(ObjectName is not null) { return ((Owner is null) ? ObjectName : (Owner + "." + ObjectName)); }
			return LockType + " " + Id1.ToString(CultureInfo.InvariantCulture) + "/" + Id2.ToString(CultureInfo.InvariantCulture);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Sid.ToString(CultureInfo.InvariantCulture) + " " + LockType + " " + Mode + (Granted ? string.Empty : " (waiting)") + " " + Target;
	}
}
