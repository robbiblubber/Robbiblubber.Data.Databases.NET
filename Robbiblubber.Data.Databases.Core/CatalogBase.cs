namespace Robbiblubber.Data.Databases;

using System.Data;
using System.Data.Common;



/// <summary>This class provides a base implementation for catalogs.</summary>
/// <remarks><para>The base class manages the catalog connection: it is opened with <see cref="IDbProvider.OpenConnectionAsync"/>
///          on first use, reopened when it is broken, and closed when the catalog is disposed. An ADO.NET connection cannot execute
///          commands concurrently, so <see cref="UseConnectionAsync{T}"/> runs one function at a time.</para>
///          <para>A concrete catalog implements <see cref="_CreateItems"/>; items derive from <see cref="CatalogItemBase"/> and read
///          the database with <see cref="UseConnectionAsync{T}"/>.</para>
///          <para>The provider disposes its catalog when it is closed and creates a new one on the next access.</para></remarks>
/// <example><code>
/// protected override async Task&lt;IReadOnlyList&lt;ICatalogItem&gt;&gt; _LoadChildrenAsync(CancellationToken cancellationToken)
/// {
///     return await Catalog.UseConnectionAsync(async (m, n) =>
///     {
///         List&lt;ICatalogItem&gt; rval = new();
///         ...
///         return rval;
///     }, cancellationToken);
/// }
/// </code></example>
public abstract class CatalogBase: ICatalog, IAsyncDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for the catalog connection.</summary>
	private readonly SemaphoreSlim _ConnectionLock = new(1, 1);

	/// <summary>Lock for the root items.</summary>
	private readonly object _ItemsLock = new();

	/// <summary>Cancellation source that is cancelled when the catalog is disposed.</summary>
	private readonly CancellationTokenSource _Disposal = new();

	/// <summary>Catalog connection, NULL if it is not open.</summary>
	private DbConnection? _Connection = null;

	/// <summary>Root items, NULL if they have not been created.</summary>
	private IReadOnlyList<ICatalogItem>? _Items = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="provider">Provider.</param>
	/// <exception cref="ArgumentNullException">Thrown when the provider is NULL.</exception>
	protected CatalogBase(IDbProvider provider)
	{
		ArgumentNullException.ThrowIfNull(provider);
		Provider = provider;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private properties                                                                                               //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a cancellation token that is cancelled when the catalog is disposed.</summary>
	internal CancellationToken _DisposalToken
	{
		get { return _Disposal.Token; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected properties                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the comparer for qualified names.</summary>
	/// <remarks>The default implementation compares ordinally.</remarks>
	protected virtual StringComparer _NameComparer
	{
		get { return StringComparer.Ordinal; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates the root items.</summary>
	/// <remarks>Called when <see cref="Items"/> is accessed for the first time and after <see cref="_ResetItems"/>. The root items
	///          are created without database access.</remarks>
	/// <returns>Returns the root items in display order.</returns>
	protected abstract IReadOnlyList<ICatalogItem> _CreateItems();


	/// <summary>Discards the root items, so <see cref="Items"/> creates them again.</summary>
	/// <remarks>Implementations call it when the root items change, for example when a database has been attached; they can keep
	///          the instances of the items that have not changed.</remarks>
	protected void _ResetItems()
	{
		lock(_ItemsLock)
		{
			_Items = null;
		}
	}


	/// <summary>Executes statements in one transaction.</summary>
	/// <param name="connection">Catalog connection.</param>
	/// <param name="statements">Statements, not empty.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the transaction has been committed.</returns>
	/// <remarks>Called by <see cref="ExecuteScriptAsync"/> while the connection is in use. The default implementation begins a
	///          transaction, executes the statements one by one and commits; on errors the transaction is rolled back. If the DBMS
	///          does not support transactions (<see cref="ISqlLanguage.SupportsTransactions"/>), the statements are executed one by
	///          one without a transaction; the statements before an error stay executed.</remarks>
	protected virtual async Task _ExecuteScriptAsync(DbConnection connection, IReadOnlyList<string> statements, CancellationToken cancellationToken)
	{
		if(!Provider.Language.SupportsTransactions)
		{
			foreach(string i in statements)
			{
				await using DbCommand cmd = connection.CreateCommand();
				cmd.CommandText = i;
				await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
			}
			return;
		}

		await using DbTransaction transaction = await connection.BeginTransactionAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			foreach(string i in statements)
			{
				await using DbCommand cmd = connection.CreateCommand();
				cmd.Transaction = transaction;
				cmd.CommandText = i;
				await cmd.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
			}
			await transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
		}
		catch(Exception)
		{
			try
			{
				await transaction.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
			}
			catch(Exception) {}
			throw;
		}
	}


	/// <summary>Gets if an item can contain an item with a qualified name, so <see cref="FindAsync"/> loads its children.</summary>
	/// <remarks>The default implementation returns TRUE for items with an empty qualified name, for the object itself (its folders
	///          contain its parts) and for items whose qualified name is a prefix of the name followed by a dot. Implementations
	///          override this method if quoted names can contain dots or if a shorter path is known.</remarks>
	/// <param name="item">Item.</param>
	/// <param name="qualifiedName">Qualified name.</param>
	/// <returns>Returns TRUE if the item is on the path to the qualified name, otherwise returns FALSE.</returns>
	protected virtual bool _IsOnPath(ICatalogItem item, string qualifiedName)
	{
		string name = item.QualifiedName;

		if(name.Length == 0) { return true; }
		if(_NameComparer.Equals(name, qualifiedName)) { return true; }

		return ((qualifiedName.Length > name.Length) && (qualifiedName[name.Length] == '.') &&
				_NameComparer.Equals(name, qualifiedName[..name.Length]));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the catalog has been disposed.</summary>
	public bool IsDisposed
	{
		get { return _Disposal.IsCancellationRequested; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a function on the catalog connection.</summary>
	/// <remarks><para>The connection is opened if necessary. Functions are executed one at a time; the function must not call
	///          this method again, because that would wait for itself.</para>
	///          <para>The cancellation token passed to the function is also cancelled when the catalog is disposed.</para></remarks>
	/// <typeparam name="T">Result type.</typeparam>
	/// <param name="function">Function; it gets the connection and a cancellation token.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result of the function.</returns>
	/// <exception cref="ObjectDisposedException">Thrown when the catalog has been disposed.</exception>
	public async Task<T> UseConnectionAsync<T>(Func<DbConnection, CancellationToken, Task<T>> function, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(function);
		ObjectDisposedException.ThrowIf(IsDisposed, this);

		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _Disposal.Token);

		await _ConnectionLock.WaitAsync(cts.Token).ConfigureAwait(false);
		try
		{
			if((_Connection is not null) && (_Connection.State != ConnectionState.Open))
			{
				await _Connection.DisposeAsync().ConfigureAwait(false);
				_Connection = null;
			}
			_Connection ??= await Provider.OpenConnectionAsync(cts.Token).ConfigureAwait(false);

			return await function(_Connection, cts.Token).ConfigureAwait(false);
		}
		finally { _ConnectionLock.Release(); }
	}


	/// <summary>Executes an action on the catalog connection.</summary>
	/// <remarks>See <see cref="UseConnectionAsync{T}"/>.</remarks>
	/// <param name="action">Action; it gets the connection and a cancellation token.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the action has been executed.</returns>
	/// <exception cref="ObjectDisposedException">Thrown when the catalog has been disposed.</exception>
	public Task UseConnectionAsync(Func<DbConnection, CancellationToken, Task> action, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(action);

		return UseConnectionAsync<bool>(async (m, n) => { await action(m, n).ConfigureAwait(false);
														  return true; }, cancellationToken);
	}


	/// <summary>Executes statements in one transaction on the catalog connection.</summary>
	/// <param name="statements">Statements, without terminating semicolons; empty statements are skipped.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the transaction has been committed.</returns>
	/// <remarks><para>The transaction is rolled back if a statement fails or the operation is cancelled; the exception is passed
	///          on. Explorer commands (creating, changing and renaming objects) use this method.</para>
	///          <para>The catalog is not loaded again. Implementations override <see cref="_ExecuteScriptAsync"/> if the DBMS needs more
	///          than a plain transaction, for example settings that only apply outside of transactions.</para></remarks>
	/// <exception cref="ObjectDisposedException">Thrown when the catalog has been disposed.</exception>
	public Task ExecuteScriptAsync(IEnumerable<string> statements, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(statements);

		List<string> list = statements.Where(m => !string.IsNullOrWhiteSpace(m)).ToList();
		if(list.Count == 0) { return Task.CompletedTask; }

		return UseConnectionAsync((m, n) => _ExecuteScriptAsync(m, list, n), cancellationToken);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ICatalog                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public IDbProvider Provider
	{
		get;
	}


	/// <inheritdoc/>
	public IReadOnlyList<ICatalogItem> Items
	{
		get
		{
			lock(_ItemsLock)
			{
				return (_Items ??= _CreateItems());
			}
		}
	}


	/// <inheritdoc/>
	/// <remarks>The default implementation searches breadth-first and only loads the children of items for which
	///          <see cref="_IsOnPath"/> returns TRUE; items whose children cannot be loaded are skipped. Implementations can override
	///          it with a direct lookup.</remarks>
	public virtual async ValueTask<ICatalogItem?> FindAsync(string qualifiedName, CatalogKind kind, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(qualifiedName);

		Queue<ICatalogItem> queue = new(Items);

		while(queue.TryDequeue(out ICatalogItem? item))
		{
			if((item.Kind == kind) && _NameComparer.Equals(item.QualifiedName, qualifiedName)) { return item; }

			if(item.HasChildren && _IsOnPath(item, qualifiedName))
			{
				IReadOnlyList<ICatalogItem> children;
				try
				{
					children = await item.GetChildrenAsync(cancellationToken).ConfigureAwait(false);
				}
				catch(Exception) when (!cancellationToken.IsCancellationRequested) { continue; }

				foreach(ICatalogItem i in children) { queue.Enqueue(i); }
			}
		}
		return null;
	}


	/// <inheritdoc/>
	public virtual void Invalidate()
	{
		foreach(ICatalogItem i in Items) { i.Invalidate(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IAsyncDisposable                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Cancels running loads and closes the catalog connection.</remarks>
	public virtual async ValueTask DisposeAsync()
	{
		if(IsDisposed) { return; }
		_Disposal.Cancel();

		await _ConnectionLock.WaitAsync().ConfigureAwait(false);
		try
		{
			if(_Connection is not null)
			{
				await _Connection.DisposeAsync().ConfigureAwait(false);
				_Connection = null;
			}
		}
		finally { _ConnectionLock.Release(); }

		GC.SuppressFinalize(this);
	}
}
