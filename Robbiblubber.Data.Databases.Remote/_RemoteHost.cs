namespace Robbiblubber.Data.Databases.Remote;

using Robbiblubber.Data.Remote.Codecs;
using Robbiblubber.Data.Remote.Transports;
using Robbiblubber.Spellbook;



/// <summary>This class holds a host process that connections share.</summary>
/// <remarks><para>The host is started with the first request and serves all connections with the same command line in the
///          application, also those of different provider instances (the explorer and SQL windows have their own instances): each
///          connection is a session of its own. Embedded databases such as Derby or H2 can only be opened by one process, so
///          they work only with one shared host. Connections acquire the host when they are created and release it when they are disposed; when
///          the last connection releases it, the host process is ended. The last lines the host writes to its error output are
///          kept, so the reason can be shown when the host cannot be reached.</para>
///          <para>A host that has been ended or whose process has failed cannot be used again; <see cref="_Acquire"/> returns
///          FALSE then, and <see cref="_Get"/> creates a new one.</para></remarks>
internal sealed class _RemoteHost: IAsyncDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Number of output lines that are kept.</summary>
	private const int _OUTPUT_LINES = 12;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Hosts by key.</summary>
	private static readonly Dictionary<string, _RemoteHost> _Hosts = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Last lines of the error output.</summary>
	private readonly Queue<string> _Output = new();

	/// <summary>Lock for the use count.</summary>
	private readonly object _Lock = new();

	/// <summary>Number of connections that use the host.</summary>
	private int _Count = 0;

	/// <summary>Determines if the host has been ended.</summary>
	private bool _Ended = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="command">Command.</param>
	/// <param name="arguments">Arguments.</param>
	/// <param name="codec">Codec, NULL for the default.</param>
	public _RemoteHost(string command, IReadOnlyList<string> arguments, IRemoteCodec? codec)
	{
		_Key = _GetKey(command, arguments, codec);
		_Transport = new StdioClientTransport(command, arguments, codec);
		_Transport.HostOutput += _Transport_HostOutput;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key of a host.</summary>
	/// <param name="command">Command.</param>
	/// <param name="arguments">Arguments.</param>
	/// <param name="codec">Codec, NULL for the default.</param>
	/// <returns>Returns the key.</returns>
	internal static string _GetKey(string command, IReadOnlyList<string> arguments, IRemoteCodec? codec)
	{
		return (command + "\u0001" + string.Join("\u0001", arguments) + "\u0001" + (codec?.Name ?? string.Empty));
	}


	/// <summary>Gets the shared host for a command line and acquires it for a connection.</summary>
	/// <remarks>A new host is created if there is none or if the host has been ended or has failed.</remarks>
	/// <param name="command">Command.</param>
	/// <param name="arguments">Arguments.</param>
	/// <param name="codec">Codec, NULL for the default.</param>
	/// <returns>Returns the acquired host.</returns>
	internal static _RemoteHost _Get(string command, IReadOnlyList<string> arguments, IRemoteCodec? codec)
	{
		string key = _GetKey(command, arguments, codec);

		lock(_Hosts)
		{
			if(_Hosts.TryGetValue(key, out _RemoteHost? rval) && rval._Acquire()) { return rval; }

			rval = new(command, arguments, codec);
			rval._Acquire();
			_Hosts[key] = rval;
			return rval;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the key of the host: command, arguments and codec.</summary>
	internal string _Key
	{
		get;
	}


	/// <summary>Gets the transport.</summary>
	internal StdioClientTransport _Transport
	{
		get;
	}


	/// <summary>Gets if the process of the host has been started and has ended or failed.</summary>
	internal bool _IsBroken
	{
		get { return ((_Transport.ProcessId is not null) && (!_Transport.IsConnected)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Acquires the host for a connection.</summary>
	/// <returns>Returns TRUE if the host has been acquired, FALSE if it has been ended or its process has failed.</returns>
	internal bool _Acquire()
	{
		lock(_Lock)
		{
			if(_Ended || _IsBroken) { return false; }

			_Count++;
			return true;
		}
	}


	/// <summary>Releases the host; ends the host process when the last connection has released it.</summary>
	internal void _Release()
	{
		lock(_Lock)
		{
			if(_Count == 0) { return; }
			if(--_Count > 0) { return; }
			_Ended = true;
		}
		_ = DisposeAsync().AsTask().ContinueWith(m => ErrorLog.Write(m.Exception!, "remote host: ending"), TaskContinuationOptions.OnlyOnFaulted);
	}


	/// <summary>Gets the last lines of the error output as text to append to a message.</summary>
	/// <returns>Returns the text, starting with a line break; NULL if the host has written nothing.</returns>
	internal string? _GetOutputText()
	{
		lock(_Output)
		{
			if(_Output.Count == 0) { return null; }
			return (Environment.NewLine + string.Join(Environment.NewLine, _Output));
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the HostOutput event of the transport.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _Transport_HostOutput(object? sender, RemoteOutputEventArgs e)
	{
		lock(_Output)
		{
			_Output.Enqueue(e.Line);
			while(_Output.Count > _OUTPUT_LINES) { _Output.Dequeue(); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IAsyncDisposable                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Ends the host process.</remarks>
	public async ValueTask DisposeAsync()
	{
		lock(_Lock) { _Ended = true; }
		lock(_Hosts)
		{
			if(_Hosts.TryGetValue(_Key, out _RemoteHost? h) && ReferenceEquals(h, this)) { _Hosts.Remove(_Key); }
		}

		_Transport.HostOutput -= _Transport_HostOutput;
		try { await _Transport.DisposeAsync().ConfigureAwait(false); }
		catch(Exception) {}
	}
}
