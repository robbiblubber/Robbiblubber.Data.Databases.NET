namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.CompilerServices;
using System.Runtime.Versioning;



/// <summary>This structure implements an awaiter that continues on the thread of a control.</summary>
/// <remarks><para>Awaiting it on another thread posts the continuation to the control with <see cref="Control.BeginInvoke(Action)"/>;
///          on the thread of the control, or if the control has no handle, the continuation runs at once.</para>
///          <para>Unlike awaiting a task that is completed on the thread of the control, this does not depend on the
///          synchronization context of the caller.</para></remarks>
[SupportedOSPlatform("windows")]
internal readonly struct _ControlThreadAwaiter: INotifyCompletion
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Control.</summary>
	private readonly Control _Control;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this structure.</summary>
	/// <param name="control">Control.</param>
	public _ControlThreadAwaiter(Control control)
	{
		_Control = control;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the caller can continue at once.</summary>
	public bool IsCompleted
	{
		get { return (_Control.IsDisposed || (!_Control.IsHandleCreated) || (!_Control.InvokeRequired)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the awaiter.</summary>
	/// <returns>Returns this instance.</returns>
	public _ControlThreadAwaiter GetAwaiter()
	{
		return this;
	}


	/// <summary>Ends the await.</summary>
	public void GetResult()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] INotifyCompletion                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Posts the continuation to the thread of the control.</summary>
	/// <param name="continuation">Continuation.</param>
	/// <remarks>If the control cannot take it, because its handle has been destroyed meanwhile, the continuation runs at once;
	///          the caller has to check that the control has not been disposed.</remarks>
	public void OnCompleted(Action continuation)
	{
		try
		{
			_Control.BeginInvoke(continuation);
		}
		catch(Exception) { continuation(); }
	}
}
