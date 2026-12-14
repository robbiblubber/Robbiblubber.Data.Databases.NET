namespace Robbiblubber.Data.Databases;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class shares the SSH tunnels of the providers (see <see cref="DbSsh"/>).</summary>
internal static class _SshTunnels
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tunnels by key.</summary>
	private static readonly Dictionary<string, _Entry> _Entries = new(StringComparer.Ordinal);

	/// <summary>Lock object.</summary>
	private static readonly object _Lock = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens the tunnel of an entry.</summary>
	/// <param name="entry">Entry.</param>
	/// <param name="settings">Settings.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the tunnel.</returns>
	private static async Task<IDbSshTunnel> _OpenAsync(_Entry entry, DbSshTunnelSettings settings, CancellationToken cancellationToken)
	{
		IDbSshConnector connector = (DbSsh.Connector ?? throw new DbSshException(DbSshErrorKind.NOT_AVAILABLE,
										"databases:ssh.error.notavailable".LookUp("SSH support is not installed.")));

		IDbSshTunnel rval = await connector.OpenAsync(settings, cancellationToken).ConfigureAwait(false);
		rval.Closed += (s, e) => _Forget(entry);
		if(!rval.IsConnected) { _Forget(entry); }

		return rval;
	}


	/// <summary>Removes an entry whose tunnel has been closed, so the next use opens a new tunnel.</summary>
	/// <param name="entry">Entry.</param>
	private static void _Forget(_Entry entry)
	{
		lock(_Lock)
		{
			if(_Entries.TryGetValue(entry.Key, out _Entry? e) && ReferenceEquals(e, entry)) { _Entries.Remove(entry.Key); }
			entry.Removed = true;
		}
	}


	/// <summary>Closes the tunnel of an entry after <see cref="DbSsh.Linger"/> if it is still unused then.</summary>
	/// <param name="entry">Entry.</param>
	/// <param name="generation">Generation of the entry when it became unused.</param>
	private static async Task _LingerAsync(_Entry entry, int generation)
	{
		TimeSpan delay = DbSsh.Linger;
		if(delay > TimeSpan.Zero) { await Task.Delay(delay).ConfigureAwait(false); }

		lock(_Lock)
		{
			if((entry.Count > 0) || (entry.Generation != generation)) { return; }
			if(_Entries.TryGetValue(entry.Key, out _Entry? e) && ReferenceEquals(e, entry)) { _Entries.Remove(entry.Key); }
			entry.Removed = true;
		}
		await _DisposeAsync(entry).ConfigureAwait(false);
	}


	/// <summary>Disposes the tunnel of an entry, ignoring errors.</summary>
	/// <param name="entry">Entry.</param>
	private static async Task _DisposeAsync(_Entry entry)
	{
		try
		{
			IDbSshTunnel tunnel = await entry.Tunnel.ConfigureAwait(false);
			await tunnel.DisposeAsync().ConfigureAwait(false);
		}
		catch(Exception) {}                                                     // a tunnel that failed to open has nothing to close
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static properties                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the number of tunnels.</summary>
	internal static int _Count
	{
		get { lock(_Lock) { return _Entries.Count; } }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a lease on the tunnel for the settings, opening it if necessary.</summary>
	/// <param name="settings">Settings.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the lease; dispose it when the connection that uses it has been closed.</returns>
	internal static async Task<_SshLease> _AcquireAsync(DbSshTunnelSettings settings, CancellationToken cancellationToken)
	{
		_Entry entry;
		string key = settings.Key;

		lock(_Lock)
		{
			if(_Entries.TryGetValue(key, out _Entry? e) && (!(e.Tunnel.IsCompleted && ((!e.Tunnel.IsCompletedSuccessfully) || (!e.Tunnel.Result.IsConnected)))))
			{
				entry = e;
			}
			else
			{
				entry = new(key);
				entry.Tunnel = Task.Run(() => _OpenAsync(entry, settings, cancellationToken));
				_Entries[key] = entry;
			}
			entry.Count++;
			entry.Generation++;
		}

		try
		{
			IDbSshTunnel tunnel = await entry.Tunnel.WaitAsync(cancellationToken).ConfigureAwait(false);
			return new(entry, tunnel);
		}
		catch(Exception)
		{
			bool dispose = false;
			lock(_Lock)
			{
				entry.Count--;
				if(entry.Tunnel.IsFaulted || entry.Tunnel.IsCanceled)
				{
					if(_Entries.TryGetValue(key, out _Entry? e) && ReferenceEquals(e, entry)) { _Entries.Remove(key); }
					entry.Removed = true;
				}
				else if(entry.Count == 0) { dispose = true; }
			}
			if(dispose) { _LingerAsync(entry, entry.Generation).Forget("SSH tunnel: closing"); }
			throw;
		}
	}


	/// <summary>Releases a lease.</summary>
	/// <param name="entry">Entry of the lease.</param>
	internal static void _Release(_Entry entry)
	{
		int generation;
		lock(_Lock)
		{
			entry.Count--;
			if(entry.Count > 0) { return; }
			generation = entry.Generation;
		}

		if(entry.Removed) { _DisposeAsync(entry).Forget("SSH tunnel: closing"); }
		else { _LingerAsync(entry, generation).Forget("SSH tunnel: closing"); }
	}


	/// <summary>Renews a released lease if its tunnel is still open.</summary>
	/// <param name="entry">Entry of the lease.</param>
	/// <returns>Returns TRUE if the lease has been renewed, otherwise returns FALSE.</returns>
	internal static bool _Renew(_Entry entry)
	{
		lock(_Lock)
		{
			if(entry.Removed) { return false; }
			entry.Count++;
			entry.Generation++;
			return true;
		}
	}


	/// <summary>Closes all tunnels.</summary>
	/// <returns>Returns a task that completes when the tunnels are closed.</returns>
	internal static async Task _CloseAllAsync()
	{
		_Entry[] entries;
		lock(_Lock)
		{
			entries = _Entries.Values.ToArray();
			_Entries.Clear();
			foreach(_Entry i in entries) { i.Removed = true; }
		}
		foreach(_Entry i in entries) { await _DisposeAsync(i).ConfigureAwait(false); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _Entry                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements an entry of the tunnel list.</summary>
	internal sealed class _Entry
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// constructors                                                                                                 //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Creates a new instance of this class.</summary>
		/// <param name="key">Key.</param>
		public _Entry(string key)
		{
			Key = key;
			Tunnel = Task.FromException<IDbSshTunnel>(new InvalidOperationException());
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets the key.</summary>
		public string Key
		{
			get;
		}


		/// <summary>Gets or sets the task that opens the tunnel.</summary>
		public Task<IDbSshTunnel> Tunnel
		{
			get; set;
		}


		/// <summary>Gets or sets the number of leases.</summary>
		public int Count
		{
			get; set;
		}


		/// <summary>Gets or sets the generation; it changes with every new lease, so a pending linger knows it is obsolete.</summary>
		public int Generation
		{
			get; set;
		}


		/// <summary>Gets or sets if the entry has been removed from the list.</summary>
		public bool Removed
		{
			get; set;
		}
	}
}
