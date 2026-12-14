namespace Robbiblubber.Data.Databases;



/// <summary>Connections, or wrappers of connections, implement this interface to say what their driver cannot do, so that
///          code that works with any <see cref="System.Data.Common.DbConnection"/> can adapt.</summary>
/// <remarks>A connection that does not implement the interface is assumed to support everything listed here, as the native
///          drivers of the providers do.</remarks>
public interface IDbConnectionCapabilities
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if a command may contain several statements separated by semicolons, with one result set each.</summary>
	/// <remarks>Over ODBC, the MariaDB and MySQL drivers reject this unless the DSN allows it.</remarks>
	public bool SupportsMultipleStatements { get; }
}
