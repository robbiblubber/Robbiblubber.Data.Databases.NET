namespace Robbiblubber.Data.Databases;

using System.ComponentModel;
using System.Data;
using System.Data.Common;



/// <summary>This class implements a lease on a shared SSH tunnel (see <see cref="_SshTunnels"/>).</summary>
/// <remarks>A lease is bound to the connection that uses the tunnel (<see cref="_Bind"/>): it is released when the connection is
///          closed or disposed, and renewed when the connection is opened again while the tunnel is still open.</remarks>
internal sealed class _SshLease: IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Entry of the tunnel.</summary>
	private readonly _SshTunnels._Entry _Entry;

	/// <summary>Determines if the lease is held.</summary>
	private bool _Held = true;

	/// <summary>Lock object.</summary>
	private readonly object _Lock = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="entry">Entry of the tunnel.</param>
	/// <param name="tunnel">Tunnel.</param>
	public _SshLease(_SshTunnels._Entry entry, IDbSshTunnel tunnel)
	{
		_Entry = entry;
		Tunnel = tunnel;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the StateChange event of the connection.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Connection_StateChange(object sender, StateChangeEventArgs e)
	{
		if(e.CurrentState == ConnectionState.Closed) { Dispose(); }
		else if((e.OriginalState == ConnectionState.Closed) && (e.CurrentState != ConnectionState.Closed))
		{
			lock(_Lock)
			{
				if(!_Held) { _Held = _SshTunnels._Renew(_Entry); }
			}
		}
	}


	/// <summary>Handles the Disposed event of the connection.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Connection_Disposed(object? sender, EventArgs e)
	{
		if(sender is DbConnection cn)
		{
			cn.StateChange -= _Connection_StateChange;
			cn.Disposed -= _Connection_Disposed;
		}
		Dispose();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the tunnel.</summary>
	internal IDbSshTunnel Tunnel
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Binds the lease to a connection.</summary>
	/// <param name="connection">Connection.</param>
	internal void _Bind(DbConnection connection)
	{
		connection.StateChange += _Connection_StateChange;
		((Component) connection).Disposed += _Connection_Disposed;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDisposable                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public void Dispose()
	{
		lock(_Lock)
		{
			if(!_Held) { return; }
			_Held = false;
		}
		_SshTunnels._Release(_Entry);
	}
}
