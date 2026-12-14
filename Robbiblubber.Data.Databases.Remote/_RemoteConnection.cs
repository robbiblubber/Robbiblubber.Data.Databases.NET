namespace Robbiblubber.Data.Databases.Remote;

using System.Data.Common;
using System.Text;

using Robbiblubber.Data.Remote;
using Robbiblubber.Data.Remote.Client;
using Robbiblubber.Data.Remote.Messages;
using Robbiblubber.Data.Remote.Transports;
using Robbiblubber.Localization;



/// <summary>This class implements the connections of the remote providers.</summary>
/// <remarks><para>Named parameter markers (<c>:name</c>, <c>@name</c>, <c>$name</c>, <c>?name</c>) are translated to
///          positional markers (<c>?</c>) before a statement is sent; the parameters are sent in the order of the markers. The
///          statement is tokenized with the current language of the provider, so markers in strings, comments and quoted
///          identifiers are left alone. Statements without named parameters are sent as they are.</para>
///          <para>Notices of the host are raised as <see cref="MessageReceived"/>.</para></remarks>
internal sealed class _RemoteConnection: RemoteConnection, IDbConnectionCapabilities, IDbConnectionMessages
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Parameter prefixes.</summary>
	private const string _PREFIXES = "@:?$";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Host the connection runs on, NULL if the connection has its own transport.</summary>
	private readonly _RemoteHost? _Host;

	/// <summary>1 if the host has been released, otherwise 0.</summary>
	private int _Released = 0;

	/// <summary>Function that returns a hint for an error of the host, NULL for none.</summary>
	private readonly Func<RemoteDbException, string?>? _Hint;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class for a shared host.</summary>
	/// <param name="host">Host; it must have been acquired for the connection and is released when the connection is
	///                    disposed.</param>
	/// <param name="connectionString">Connection string.</param>
	/// <param name="language">Function that returns the current language.</param>
	/// <param name="commandTimeout">Command timeout in seconds, 0 for the default of the host.</param>
	/// <param name="connectTimeout">Time in seconds to wait for the connection, 0 to wait without limit.</param>
	/// <param name="hint">Function that returns a hint for an error of the host when the connection is opened, NULL for
	///                    none.</param>
	public _RemoteConnection(_RemoteHost host, string connectionString, Func<ISqlLanguage> language, int commandTimeout, int connectTimeout,
							 Func<RemoteDbException, string?>? hint = null): base(host._Transport, connectionString)
	{
		_Host = host;
		_Hint = hint;
		_Language = language;
		_ConnectTimeout = connectTimeout;
		CommandTimeout = commandTimeout;
		Notice += _This_Notice;
	}


	/// <summary>Creates a new instance of this class with an own transport.</summary>
	/// <param name="connectionString">Connection string.</param>
	/// <param name="language">Function that returns the current language.</param>
	/// <param name="commandTimeout">Command timeout in seconds, 0 for the default of the host.</param>
	/// <param name="connectTimeout">Time in seconds to wait for the connection, 0 to wait without limit.</param>
	/// <param name="hint">Function that returns a hint for an error of the host when the connection is opened, NULL for
	///                    none.</param>
	public _RemoteConnection(string connectionString, Func<ISqlLanguage> language, int commandTimeout, int connectTimeout,
							 Func<RemoteDbException, string?>? hint = null): base(connectionString)
	{
		_Hint = hint;
		_Language = language;
		_ConnectTimeout = connectTimeout;
		CommandTimeout = commandTimeout;
		Notice += _This_Notice;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Translates the named parameter markers of a text to positional markers.</summary>
	/// <param name="text">Text.</param>
	/// <param name="names">Names of the parameters, without prefix.</param>
	/// <param name="language">Language the text is tokenized with.</param>
	/// <param name="order">Receives the parameter names in the order of the markers.</param>
	/// <returns>Returns the translated text; the text as it is if it contains no named markers.</returns>
	internal static string _Rewrite(string text, IReadOnlySet<string> names, ISqlLanguage language, List<string> order)
	{
		if(names.Count == 0) { return text; }

		SqlToken[] tokens = language.Tokenize(text).ToArray();
		StringBuilder rval = new();
		int pos = 0;

		for(int i = 0; i < tokens.Length; i++)
		{
			if(!_IsCode(tokens[i].Kind)) { continue; }

			string t = tokens[i].GetText(text);
			int start = tokens[i].Start, end = tokens[i].End;
			string? name = null;

			if((t.Length > 1) && (_PREFIXES.IndexOf(t[0]) >= 0) && names.Contains(t[1..]))
			{
				name = t[1..];
			}
			else if((t.Length == 1) && (_PREFIXES.IndexOf(t[0]) >= 0) && (i + 1 < tokens.Length) && (tokens[i + 1].Start == end) &&
					(tokens[i + 1].Kind is SqlTokenKind.IDENTIFIER or SqlTokenKind.KEYWORD) && names.Contains(tokens[i + 1].GetText(text)))
			{
				name = tokens[i + 1].GetText(text);
				end = tokens[++i].End;
			}
			if(name is null) { continue; }

			rval.Append(text, pos, start - pos).Append('?');
			pos = end;
			order.Add(name);
		}

		if(order.Count == 0) { return text; }
		return rval.Append(text, pos, text.Length - pos).ToString();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes the prefix from a parameter name.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name without prefix.</returns>
	private static string _Normalize(string name)
	{
		return (((name.Length > 1) && (_PREFIXES.IndexOf(name[0]) >= 0)) ? name[1..] : name);
	}


	/// <summary>Determines if a token is code, where parameter markers can occur.</summary>
	/// <param name="kind">Token kind.</param>
	/// <returns>Returns TRUE for code, otherwise FALSE.</returns>
	private static bool _IsCode(SqlTokenKind kind)
	{
		return (kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT or SqlTokenKind.STRING or SqlTokenKind.QUOTED_IDENTIFIER or SqlTokenKind.BLOB));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Releases the host once.</summary>
	private void _ReleaseHost()
	{
		if(Interlocked.Exchange(ref _Released, 1) == 0) { _Host?._Release(); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected methods                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Translates named parameter markers to positional markers and sends the parameters without names, so that the host
	///          leaves the text unchanged (for example <c>@x</c> variables).</remarks>
	protected override void _PrepareExec(ExecMessage request)
	{
		Dictionary<string, RemoteParameterValue> named = new(StringComparer.OrdinalIgnoreCase);
		foreach(RemoteParameterValue i in request.Parameters)
		{
			if(!string.IsNullOrEmpty(i.Name)) { named.TryAdd(_Normalize(i.Name), i); }
		}
		if(named.Count == 0) { return; }

		List<string> order = [];
		string text = _Rewrite(request.Sql, named.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase), (_Language() ?? RemoteLanguage.Default), order);
		if(order.Count == 0) { return; }

		request.Sql = text;
		request.Parameters = order.Select(m => named[m]).Select(m => new RemoteParameterValue(null, m.Type, m.Value)
																 { NativeType = m.NativeType, Direction = m.Direction, Size = m.Size })
													 .ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the function that returns the current language.</summary>
	internal Func<ISqlLanguage> _Language
	{
		get;
	}


	/// <summary>Gets the time in seconds to wait for the connection, 0 to wait without limit.</summary>
	internal int _ConnectTimeout
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Prepares a request as it would be prepared before it is sent.</summary>
	/// <param name="request">Request.</param>
	internal void _PrepareExecForTest(ExecMessage request)
	{
		_PrepareExec(request);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbConnectionCapabilities                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns FALSE; statements are sent one at a time.</remarks>
	public bool SupportsMultipleStatements
	{
		get { return false; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbConnectionMessages                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public event EventHandler<DbConnectionMessageEventArgs>? MessageReceived;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// event handlers                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Handles the Notice event of the connection.</summary>
	/// <param name="sender">Sender.</param>
	/// <param name="e">Event arguments.</param>
	private void _This_Notice(object? sender, RemoteNoticeEventArgs e)
	{
		string text = (e.Text ?? string.Empty).Trim();
		if(text.Length > 0) { MessageReceived?.Invoke(this, new DbConnectionMessageEventArgs(e.SqlState, text)); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] RemoteConnection                                                                                      //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Waits at most <see cref="_ConnectTimeout"/> seconds. If the host cannot be reached, the last lines it has written
	///          to its error output are added to the message; for other errors of the host, the hint of the provider.</remarks>
	public override async Task OpenAsync(CancellationToken cancellationToken)
	{
		using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
		if(_ConnectTimeout > 0) { cts.CancelAfter(TimeSpan.FromSeconds(_ConnectTimeout)); }

		try
		{
			await base.OpenAsync(cts.Token).WaitAsync(cts.Token).ConfigureAwait(false);
		}
		catch(OperationCanceledException) when ((!cancellationToken.IsCancellationRequested) && cts.IsCancellationRequested)
		{
			throw new TimeoutException("remote:error.timeout".LookUp("The host did not answer within $SECONDS seconds.", ("SECONDS", _ConnectTimeout)) +
									   _Host?._GetOutputText());
		}
		catch(Exception ex) when ((ex is RemoteDbException { IsTransportFailure: true } or RemoteTransportException) && (_Host?._GetOutputText() is string output))
		{
			throw new RemoteDbException(ex.Message + output, ex);
		}
		catch(RemoteDbException ex) when (_Hint?.Invoke(ex) is string hint)
		{
			throw new RemoteDbException(ex.Message + " " + hint, ex);
		}
	}


	/// <inheritdoc/>
	public override void Open()
	{
		OpenAsync(CancellationToken.None).GetAwaiter().GetResult();
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { Notice -= _This_Notice; }
		base.Dispose(disposing);
		if(disposing) { _ReleaseHost(); }
	}


	/// <inheritdoc/>
	public override async ValueTask DisposeAsync()
	{
		Notice -= _This_Notice;
		await base.DisposeAsync().ConfigureAwait(false);
		_ReleaseHost();
	}
}
