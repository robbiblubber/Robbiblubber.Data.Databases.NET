namespace Robbiblubber.Data.Databases;

using System.Diagnostics;



/// <summary>This class collects the results of the execution of a script, so they can be shown later and more than once.</summary>
/// <remarks><para>The client collects every run immediately: the reader has to be read before the next statement can run. Result sets
///          are read into <see cref="SqlTable"/> objects (up to <see cref="SqlExecutionOptions.MaxRows"/>); all other results are
///          kept as they are. Views render the collected results when they become visible.</para>
///          <para>The shell does not need this class; it writes the stream directly with <see cref="TextResultWriter"/>.</para>
///          <para><see cref="Results"/> can be read while the run is being collected. <see cref="Changed"/> can be raised on any
///          thread.</para>
///          <para>Collecting runs on the thread pool, because some drivers (for example SQLite) execute their asynchronous
///          methods synchronously. Exceptions of the stream are collected as <see cref="SqlError"/>; a cancellation ends the run
///          and sets <see cref="IsCancelled"/>.</para></remarks>
public sealed class SqlRun
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for the results.</summary>
	private readonly object _Lock = new();

	/// <summary>Results.</summary>
	private readonly List<SqlResult> _Results = new();

	/// <summary>Stopwatch.</summary>
	private readonly Stopwatch _Stopwatch = new();

	/// <summary>Determines if the run has been collected, 1 if it has.</summary>
	private int _Collecting = 0;

	/// <summary>Number of errors.</summary>
	private int _ErrorCount = 0;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="script">Script.</param>
	/// <exception cref="ArgumentNullException">Thrown when the script is NULL.</exception>
	public SqlRun(string script)
	{
		ArgumentNullException.ThrowIfNull(script);

		Script = script;
		Time = DateTimeOffset.Now;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Adds a result.</summary>
	/// <param name="result">Result.</param>
	private void _Add(SqlResult result)
	{
		lock(_Lock)
		{
			_Results.Add(result);
			if(result is SqlError) { _ErrorCount++; }
		}
		Changed?.Invoke(this, EventArgs.Empty);
	}


	/// <summary>Collects the results.</summary>
	/// <param name="results">Results.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when all results have been collected.</returns>
	private async Task _CollectAsync(IAsyncEnumerable<SqlResult> results, CancellationToken cancellationToken)
	{
		await foreach(SqlResult i in results.WithCancellation(cancellationToken).ConfigureAwait(false))
		{
			if(i is SqlResultSet rs)
			{
				List<object?[]> rows = new();

				await foreach(object?[] j in rs.Rows.WithCancellation(cancellationToken).ConfigureAwait(false)) { rows.Add(j); }
				_Add(new SqlTable(rs.Statement!, rs.Columns, rows, rs.HasMoreRows));
			}
			else { _Add(i); }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when a result has been added or the run has been completed.</summary>
	public event EventHandler? Changed;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the script.</summary>
	public string Script
	{
		get;
	}


	/// <summary>Gets the start time.</summary>
	/// <remarks>The time the run has been created.</remarks>
	public DateTimeOffset Time
	{
		get;
	}


	/// <summary>Gets the time elapsed so far, or the total time when the run is completed.</summary>
	public TimeSpan Elapsed
	{
		get { return _Stopwatch.Elapsed; }
	}


	/// <summary>Gets if the run is completed.</summary>
	public bool IsCompleted
	{
		get; private set;
	}


	/// <summary>Gets if the run has been cancelled.</summary>
	public bool IsCancelled
	{
		get; private set;
	}


	/// <summary>Gets a snapshot of the results collected so far.</summary>
	public IReadOnlyList<SqlResult> Results
	{
		get
		{
			lock(_Lock) { return _Results.ToArray(); }
		}
	}


	/// <summary>Gets the tables collected so far.</summary>
	public IReadOnlyList<SqlTable> Tables
	{
		get
		{
			lock(_Lock) { return _Results.OfType<SqlTable>().ToArray(); }
		}
	}


	/// <summary>Gets the number of errors collected so far.</summary>
	public int ErrorCount
	{
		get
		{
			lock(_Lock) { return _ErrorCount; }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Collects the results of an execution.</summary>
	/// <param name="results">Results, usually from <see cref="ISqlInterpreter.ExecuteAsync"/>.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when all results have been collected or the run has been cancelled.</returns>
	/// <exception cref="InvalidOperationException">Thrown when the run has already been collected.</exception>
	public async Task CollectAsync(IAsyncEnumerable<SqlResult> results, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(results);
		if(Interlocked.Exchange(ref _Collecting, 1) != 0) { throw new InvalidOperationException("The run has already been collected."); }

		_Stopwatch.Start();
		try
		{
			await Task.Run(() => _CollectAsync(results, cancellationToken), CancellationToken.None).ConfigureAwait(false);
		}
		catch(OperationCanceledException) { IsCancelled = true; }
		catch(Exception) when (cancellationToken.IsCancellationRequested) { IsCancelled = true; }
		catch(Exception ex) { _Add(new SqlError(null, ex)); }
		finally
		{
			_Stopwatch.Stop();
			IsCompleted = true;
		}

		Changed?.Invoke(this, EventArgs.Empty);
	}
}
