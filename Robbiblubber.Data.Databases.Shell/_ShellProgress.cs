namespace Robbiblubber.Data.Databases.Shell;

using System.Diagnostics;
using System.Globalization;

using Robbiblubber.Localization;
using Robbiblubber.Util.ConsoleToolkit;



/// <summary>This class shows a spinner with the elapsed time of the running statement on the console, while nothing is
///          written.</summary>
/// <remarks><para>The spinner appears when nothing has been written for a moment and disappears before the next output
///          (<see cref="_Hide"/>, called by <see cref="_ProgressWriter"/>). The time starts again with every statement
///          (<see cref="_Restart"/>).</para>
///          <para>The spinner is drawn with <see cref="ConsoleSpinner"/>; it is used only for an interactive console whose output
///          is not redirected.</para></remarks>
internal sealed class _ShellProgress: IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Time without output before the spinner appears, in milliseconds.</summary>
	private const int _DELAY = 400;

	/// <summary>Interval in which the time is updated, in milliseconds.</summary>
	private const int _TICK = 100;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock for showing and hiding the spinner.</summary>
	private readonly object _Lock = new();

	/// <summary>Spinner.</summary>
	private readonly ConsoleSpinner _Spinner = new() { Frames = ConsoleSpinner.DOTS };

	/// <summary>Time since the start of the running statement.</summary>
	private readonly Stopwatch _Statement = Stopwatch.StartNew();

	/// <summary>Time since the last output.</summary>
	private readonly Stopwatch _Quiet = Stopwatch.StartNew();

	/// <summary>Cancellation source that stops the loop.</summary>
	private readonly CancellationTokenSource _Stop = new();

	/// <summary>Loop that shows the spinner and updates the time.</summary>
	private readonly Task _Loop;

	/// <summary>Determines if the spinner is shown.</summary>
	private bool _Shown = false;

	/// <summary>Determines if the instance has been disposed.</summary>
	private bool _Disposed = false;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class and starts measuring.</summary>
	internal _ShellProgress()
	{
		_Loop = Task.Run(_RunAsync);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Starts the time of a new statement.</summary>
	internal void _Restart()
	{
		lock(_Lock) { _Statement.Restart(); }
	}


	/// <summary>Hides the spinner before output is written; it appears again when nothing has been written for a moment.</summary>
	internal void _Hide()
	{
		lock(_Lock)
		{
			if(_Shown)
			{
				_Spinner.Stop(true);
				_Shown = false;
			}
			_Quiet.Restart();
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of the spinner: the elapsed time of the running statement.</summary>
	/// <returns>Returns the text.</returns>
	private string _GetText()
	{
		return "dbshell:text.elapsed".LookUp("$time s", ("time", _Statement.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.CurrentCulture)));
	}


	/// <summary>Shows the spinner when nothing has been written for a moment and updates its time, until the instance is
	///          disposed.</summary>
	/// <returns>Returns a task that completes when the instance has been disposed.</returns>
	private async Task _RunAsync()
	{
		try
		{
			while(true)
			{
				await Task.Delay(_TICK, _Stop.Token).ConfigureAwait(false);

				lock(_Lock)
				{
					if(_Disposed) return;

					if(_Shown)
					{
						_Spinner.Text = _GetText();
					}
					else if(_Quiet.ElapsedMilliseconds >= _DELAY)
					{
						_Spinner.Start(_GetText());
						_Shown = true;
					}
				}
			}
		}
		catch(OperationCanceledException) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDisposable                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Stops the loop and removes the spinner.</summary>
	public void Dispose()
	{
		lock(_Lock)
		{
			if(_Disposed) return;

			_Disposed = true;
			_Stop.Cancel();
			if(_Shown)
			{
				_Spinner.Stop(true);
				_Shown = false;
			}
		}

		try
		{
			_Loop.Wait();
		}
		catch(AggregateException) {}
		_Stop.Dispose();
	}
}
