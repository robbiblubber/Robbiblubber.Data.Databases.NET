namespace Robbiblubber.Data.Databases.Ssh;

using Renci.SshNet;
using Renci.SshNet.Common;



/// <summary>This class implements an SSH tunnel with SSH.NET: an SSH client with a local port forwarding.</summary>
internal sealed class _SshTunnel: IDbSshTunnel
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>SSH client.</summary>
	private readonly SshClient _Client;

	/// <summary>Forwarded port.</summary>
	private readonly ForwardedPortLocal _Port;

	/// <summary>Determines if the tunnel has been closed.</summary>
	private int _Closed = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="client">Connected SSH client.</param>
	/// <param name="port">Started forwarded port.</param>
	public _SshTunnel(DbSshTunnelSettings settings, SshClient client, ForwardedPortLocal port)
	{
		Settings = settings;
		_Client = client;
		_Port = port;
		LocalEndpoint = new("127.0.0.1", (int) port.BoundPort);

		_Client.ErrorOccurred += _Client_ErrorOccurred;
		_Port.Exception += _Port_Exception;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Marks the tunnel as closed and raises the <see cref="Closed"/> event once.</summary>
	private void _OnClosed()
	{
		if(Interlocked.Exchange(ref _Closed, 1) != 0) { return; }
		Closed?.Invoke(this, EventArgs.Empty);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the ErrorOccurred event of the client.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Client_ErrorOccurred(object? sender, ExceptionEventArgs e)
	{
		LastError = e.Exception;
		if(!_Client.IsConnected) { _OnClosed(); }
	}


	/// <summary>Handles the Exception event of the forwarded port.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Port_Exception(object? sender, ExceptionEventArgs e)
	{
		LastError = e.Exception;
		if(!_Client.IsConnected) { _OnClosed(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbSshTunnel                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler? Closed;


	/// <inheritdoc/>
	public DbSshTunnelSettings Settings
	{
		get;
	}


	/// <inheritdoc/>
	public DbEndpoint LocalEndpoint
	{
		get;
	}


	/// <inheritdoc/>
	public bool IsConnected
	{
		get { return ((_Closed == 0) && _Client.IsConnected && _Port.IsStarted); }
	}


	/// <inheritdoc/>
	public Exception? LastError
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IAsyncDisposable                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public async ValueTask DisposeAsync()
	{
		_Client.ErrorOccurred -= _Client_ErrorOccurred;
		_Port.Exception -= _Port_Exception;

		await Task.Run(() =>
		{
			try { _Port.Stop(); } catch(Exception) {}                        // the connection may be gone already
			try { _Client.Disconnect(); } catch(Exception) {}
			_Port.Dispose();
			_Client.Dispose();
		}).ConfigureAwait(false);

		_OnClosed();
	}
}
