namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.CompilerServices;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class keeps the changes of the connection of an SQL window, for example attached databases, and applies them to
///          the clones of the connection (<see cref="CatalogCommandContext.ConfigureConnections"/>).</summary>
/// <remarks>The changes are applied in the order they have been made. A clone gets the changes it does not have yet when it is
///          idle: at once if it is not running a script, otherwise before its next script. Clones with an open transaction wait
///          until it has ended.</remarks>
internal sealed class _ConnectionChanges
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Changes.</summary>
	private readonly List<Func<IDbProvider, CancellationToken, Task>> _Changes = new();

	/// <summary>Number of changes applied to each clone.</summary>
	private readonly ConditionalWeakTable<IDbProvider, StrongBox<int>> _Applied = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the number of changes.</summary>
	internal int _Count
	{
		get { return _Changes.Count; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes all changes, for example when the window uses another connection.</summary>
	internal void _Clear()
	{
		_Changes.Clear();
		_Applied.Clear();
	}


	/// <summary>Applies the changes that a clone does not have yet.</summary>
	/// <param name="provider">Clone, NULL for none.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns TRUE if changes have been applied, FALSE if the clone has all changes or has an open transaction.</returns>
	/// <remarks>A change that fails is not applied again; the exception is thrown.</remarks>
	internal async Task<bool> _ApplyAsync(IDbProvider? provider, CancellationToken cancellationToken = default)
	{
		if((provider is null) || (provider.Transaction is not null)) { return false; }

		StrongBox<int> applied = _Applied.GetValue(provider, m => new StrongBox<int>(0));
		bool rval = false;
		while(applied.Value < _Changes.Count)
		{
			Func<IDbProvider, CancellationToken, Task> change = _Changes[applied.Value++];
			await change(provider, cancellationToken);
			rval = true;
		}
		return rval;
	}


	/// <summary>Adds a change and applies it to a clone at once.</summary>
	/// <param name="change">Change.</param>
	/// <param name="provider">Clone, for example the clone of the explorer.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the change has been applied.</returns>
	/// <remarks>If the change fails, it is removed and the exception is thrown.</remarks>
	/// <exception cref="InvalidOperationException">Thrown when the clone has an open transaction.</exception>
	internal async Task _AddAsync(Func<IDbProvider, CancellationToken, Task> change, IDbProvider provider, CancellationToken cancellationToken = default)
	{
		await _ApplyAsync(provider, cancellationToken);

		StrongBox<int> applied = _Applied.GetValue(provider, m => new StrongBox<int>(0));
		_Changes.Add(change);
		try
		{
			await change(provider, cancellationToken);
			applied.Value = _Changes.Count;
		}
		catch(Exception)
		{
			_Changes.RemoveAt(_Changes.Count - 1);
			throw;
		}
	}
}
