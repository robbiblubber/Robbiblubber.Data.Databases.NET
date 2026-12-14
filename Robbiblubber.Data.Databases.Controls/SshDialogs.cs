namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class answers the questions of SSH tunnels with dialogs (<see cref="SshHostKeyDialog"/>,
///          <see cref="SshSecretDialog"/>, <see cref="SshPromptDialog"/>).</summary>
/// <remarks><para><see cref="Install"/> sets the handlers of <see cref="DbSsh"/>. Tunnels are opened in the background; the
///          handlers show the dialogs on the thread of the owner window and wait for them. Questions are asked one after the
///          other, so connections opened at the same time do not show several dialogs at once.</para>
///          <para>Without an owner window, for example while the application starts or ends, questions are not asked: host keys
///          are rejected and passwords are missing.</para></remarks>
/// <example><code>
/// SshDialogs.Install(() => Application.OpenForms.Cast&lt;Form&gt;().LastOrDefault(m => m.Visible));
/// </code></example>
[SupportedOSPlatform("windows")]
public static class SshDialogs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static members                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock that lets questions be asked one after the other.</summary>
	private static readonly SemaphoreSlim _Lock = new(1, 1);

	/// <summary>Function that returns the owner window, NULL if not installed.</summary>
	private static Func<Form?>? _Owner = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows a dialog on the thread of the owner window and waits for it.</summary>
	/// <typeparam name="T">Type of the result.</typeparam>
	/// <param name="ask">Function that shows the dialog for an owner window and returns the result.</param>
	/// <param name="none">Result if there is no owner window.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result.</returns>
	private static async Task<T> _AskAsync<T>(Func<IWin32Window, T> ask, T none, CancellationToken cancellationToken)
	{
		await _Lock.WaitAsync(cancellationToken).ConfigureAwait(false);
		try
		{
			Form? owner = _Owner?.Invoke();
			if((owner is null) || owner.IsDisposed || (!owner.IsHandleCreated)) { return none; }

			TaskCompletionSource<T> rval = new(TaskCreationOptions.RunContinuationsAsynchronously);
			owner.BeginInvoke(() =>
			{
				try
				{
					rval.TrySetResult(owner.IsDisposed ? none : ask(owner));
				}
				catch(Exception ex) { rval.TrySetException(ex); }
			});
			return await rval.Task.ConfigureAwait(false);
		}
		catch(InvalidOperationException) { return none; }                      // the owner has been closed meanwhile
		finally { _Lock.Release(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static properties                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the dialogs are installed.</summary>
	public static bool IsInstalled
	{
		get { return (_Owner is not null); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the handlers of <see cref="DbSsh"/> so that SSH questions are asked with dialogs.</summary>
	/// <param name="owner">Function that returns the owner window for a question, NULL if no window can ask now. It is called on
	///                     a background thread.</param>
	/// <exception cref="ArgumentNullException">Thrown when the function is NULL.</exception>
	public static void Install(Func<Form?> owner)
	{
		ArgumentNullException.ThrowIfNull(owner);

		_Owner = owner;
		DbSsh.HostKeyHandler = AskHostKeyAsync;
		DbSsh.SecretHandler = AskSecretAsync;
		DbSsh.PromptHandler = AskPromptsAsync;
	}


	/// <summary>Removes the handlers set by <see cref="Install"/>.</summary>
	public static void Uninstall()
	{
		if(_Owner is null) { return; }

		_Owner = null;
		DbSsh.HostKeyHandler = null;
		DbSsh.SecretHandler = null;
		DbSsh.PromptHandler = null;
	}


	/// <summary>Asks if a host key is trusted (see <see cref="DbSsh.HostKeyHandler"/>).</summary>
	/// <param name="request">Question.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the decision; <see cref="DbSshHostKeyDecision.REJECT"/> without an owner window.</returns>
	public static Task<DbSshHostKeyDecision> AskHostKeyAsync(DbSshHostKeyRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		return _AskAsync(m => SshHostKeyDialog.Ask(m, request), DbSshHostKeyDecision.REJECT, cancellationToken);
	}


	/// <summary>Asks for a password or a passphrase (see <see cref="DbSsh.SecretHandler"/>).</summary>
	/// <param name="request">Question.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the input, NULL if the dialog has been cancelled or there is no owner window.</returns>
	public static Task<string?> AskSecretAsync(DbSshSecretRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		return _AskAsync(m => SshSecretDialog.Ask(m, request), null, cancellationToken);
	}


	/// <summary>Asks the questions of an SSH server (see <see cref="DbSsh.PromptHandler"/>).</summary>
	/// <param name="request">Questions.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns one answer per question, NULL if the dialog has been cancelled or there is no owner window.</returns>
	public static Task<IReadOnlyList<string>?> AskPromptsAsync(DbSshPromptRequest request, CancellationToken cancellationToken)
	{
		ArgumentNullException.ThrowIfNull(request);
		return _AskAsync(m => SshPromptDialog.Ask(m, request), null, cancellationToken);
	}
}
