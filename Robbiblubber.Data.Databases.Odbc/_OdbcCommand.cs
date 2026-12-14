namespace Robbiblubber.Data.Databases.Odbc;

using System.Data;
using System.Data.Common;
using System.Data.Odbc;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;



/// <summary>This class wraps an ODBC command: it runs on the thread pool and passes named parameters as positional markers.</summary>
/// <remarks><para>ODBC only knows positional parameters (<c>?</c>). Parameters added to the command keep their names; before the
///          command is executed, every reference to a parameter in the text (<c>@name</c>, <c>:name</c>, <c>?name</c> or
///          <c>$name</c>, outside strings, comments and quoted identifiers) is replaced by <c>?</c>, and the parameters are passed to
///          the driver in the order of the references. A parameter that is referenced more than once is passed once for each
///          reference. Names that are no parameter, for example variables of the DBMS such as <c>@total</c>, are not changed.</para>
///          <para>If no parameter has a name or no reference is found, the parameters are passed in the order they have been
///          added, for texts that already contain <c>?</c>.</para></remarks>
internal sealed class _OdbcCommand: DbCommand
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Prefixes of named parameters.</summary>
	private const string _PREFIXES = "@:?$";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Connection.</summary>
	private _OdbcConnection? _Connection;

	/// <summary>Transaction.</summary>
	private _OdbcTransaction? _Transaction = null;

	/// <summary>Parameters as they have been added.</summary>
	private readonly _OdbcParameterCollection _Parameters = new();

	/// <summary>Command text.</summary>
	private string _Text = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="connection">Connection.</param>
	/// <param name="command">Wrapped command.</param>
	public _OdbcCommand(_OdbcConnection connection, OdbcCommand command)
	{
		_Connection = connection;
		_Inner = command;
		_Inner.CommandTimeout = connection._CommandTimeout;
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


	/// <summary>Gets if a token can contain a parameter reference.</summary>
	/// <param name="kind">Token kind.</param>
	/// <returns>Returns TRUE for tokens outside strings, comments and quoted identifiers.</returns>
	private static bool _IsCode(SqlTokenKind kind)
	{
		return (kind is not (SqlTokenKind.WHITESPACE or SqlTokenKind.COMMENT or SqlTokenKind.STRING or SqlTokenKind.QUOTED_IDENTIFIER or SqlTokenKind.BLOB));
	}


	/// <summary>Creates a copy of a parameter for the driver.</summary>
	/// <param name="parameter">Parameter.</param>
	/// <returns>Returns the copy.</returns>
	/// <remarks>System.Data.Odbc has no type for <see cref="DateTimeOffset"/>, sends <see cref="DateTime"/> only with
	///          milliseconds and <see cref="TimeSpan"/> without fractions of seconds; such values are sent as text in the invariant
	///          format (<c>2024-01-02 03:04:05.1234567 +02:00</c>, <c>2024-01-02 03:04:05.1234567</c>, <c>10:11:12.1234567</c>), which
	///          the database converts. Values without finer fractions keep their types; <see cref="DateTime"/> values with
	///          milliseconds get the scale 3, since drivers reject fractions beyond the scale of the parameter.</remarks>
	private static OdbcParameter _Copy(OdbcParameter parameter)
	{
		OdbcParameter rval = (OdbcParameter) ((ICloneable) parameter).Clone();
		string? text = rval.Value switch
		{
			DateTimeOffset dto => dto.ToString("yyyy-MM-dd HH:mm:ss.fffffff zzz", CultureInfo.InvariantCulture),
			DateTime dt when (dt.Ticks % TimeSpan.TicksPerMillisecond != 0) => dt.ToString("yyyy-MM-dd HH:mm:ss.fffffff", CultureInfo.InvariantCulture),
			TimeSpan ts when (ts.Ticks % TimeSpan.TicksPerSecond != 0) && (ts >= TimeSpan.Zero) && (ts < TimeSpan.FromDays(1)) => ts.ToString(@"hh\:mm\:ss\.fffffff", CultureInfo.InvariantCulture),
			_ => null
		};
		if(text is not null)
		{
			rval.ResetOdbcType();
			rval.Value = text;
		}
		else if((rval.Value is DateTime value) && (value.Ticks % TimeSpan.TicksPerSecond != 0) && (rval.Scale < 3)) { rval.Scale = 3; }
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal static methods                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Replaces the references to named parameters by positional markers.</summary>
	/// <param name="text">Command text.</param>
	/// <param name="names">Names of the parameters, without prefix.</param>
	/// <param name="language">Language the text is analyzed with.</param>
	/// <param name="order">Receives the names of the referenced parameters in the order of the markers.</param>
	/// <returns>Returns the text with positional markers; the text itself if no parameter is referenced.</returns>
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
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Passes the text and the parameters to the wrapped command.</summary>
	/// <remarks>A command without transaction runs in the open transaction of the connection.</remarks>
	private void _Prepare()
	{
		_Inner.Transaction = (_Transaction ?? _Connection?._Current)?._Inner;
		_Inner.Parameters.Clear();

		Dictionary<string, OdbcParameter> named = new(StringComparer.OrdinalIgnoreCase);
		foreach(OdbcParameter i in _Parameters._Items)
		{
			if(!string.IsNullOrEmpty(i.ParameterName)) { named.TryAdd(_Normalize(i.ParameterName), i); }
		}

		List<string> order = [];
		string text = ((CommandType == CommandType.Text) ? _Rewrite(_Text, named.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase), _Connection?._Language() ??
																	   OdbcLanguage.Default, order) : _Text);
		_Inner.CommandText = text;

		if(order.Count == 0)
		{
			foreach(OdbcParameter i in _Parameters._Items) { _Inner.Parameters.Add(_Copy(i)); }
		}
		else
		{
			foreach(string i in order) { _Inner.Parameters.Add(_Copy(named[i])); }
		}
	}


	/// <summary>Copies the values of output parameters back.</summary>
	private void _CopyBack()
	{
		foreach(OdbcParameter i in _Inner.Parameters)
		{
			if(i.Direction == ParameterDirection.Input) { continue; }

			OdbcParameter? target = _Parameters._Items.FirstOrDefault(m => string.Equals(_Normalize(m.ParameterName), _Normalize(i.ParameterName), StringComparison.OrdinalIgnoreCase));
			if(target is not null) { target.Value = i.Value; }
		}
	}


	/// <summary>Runs a function of the command on the thread pool; the token cancels the command.</summary>
	/// <typeparam name="T">Result type.</typeparam>
	/// <param name="function">Function.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the result of the function.</returns>
	private async Task<T> _RunAsync<T>(Func<T> function, CancellationToken cancellationToken)
	{
		cancellationToken.ThrowIfCancellationRequested();
		using CancellationTokenRegistration reg = cancellationToken.Register(() =>
		{
			try { _Inner.Cancel(); } catch(Exception) {}
		});
		return await Task.Run(function, CancellationToken.None).ConfigureAwait(false);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the wrapped command.</summary>
	internal OdbcCommand _Inner
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbCommand                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	[AllowNull]
	public override string CommandText
	{
		get { return _Text; }
		set { _Text = (value ?? string.Empty); }
	}


	/// <inheritdoc/>
	public override int CommandTimeout
	{
		get { return _Inner.CommandTimeout; }
		set { _Inner.CommandTimeout = value; }
	}


	/// <inheritdoc/>
	public override CommandType CommandType
	{
		get { return _Inner.CommandType; }
		set { _Inner.CommandType = value; }
	}


	/// <inheritdoc/>
	public override bool DesignTimeVisible
	{
		get { return _Inner.DesignTimeVisible; }
		set { _Inner.DesignTimeVisible = value; }
	}


	/// <inheritdoc/>
	public override UpdateRowSource UpdatedRowSource
	{
		get { return _Inner.UpdatedRowSource; }
		set { _Inner.UpdatedRowSource = value; }
	}


	/// <inheritdoc/>
	protected override DbConnection? DbConnection
	{
		get { return _Connection; }
		set
		{
			_Connection = value switch
			{
				null => null,
				_OdbcConnection cn => cn,
				_ => throw new ArgumentException("The connection is no ODBC connection of the provider.", nameof(value))
			};
			_Inner.Connection = _Connection?._Inner;
		}
	}


	/// <inheritdoc/>
	protected override DbParameterCollection DbParameterCollection
	{
		get { return _Parameters; }
	}


	/// <inheritdoc/>
	protected override DbTransaction? DbTransaction
	{
		get { return _Transaction; }
		set
		{
			_Transaction = value switch
			{
				null => null,
				_OdbcTransaction tx => tx,
				_ => throw new ArgumentException("The transaction is no ODBC transaction of the provider.", nameof(value))
			};
			_Inner.Transaction = _Transaction?._Inner;
		}
	}


	/// <inheritdoc/>
	public override void Cancel()
	{
		_Inner.Cancel();
	}


	/// <inheritdoc/>
	protected override DbParameter CreateDbParameter()
	{
		return new OdbcParameter();
	}


	/// <inheritdoc/>
	public override void Prepare()
	{
		_Prepare();
		_Inner.Prepare();
	}


	/// <inheritdoc/>
	public override int ExecuteNonQuery()
	{
		_Prepare();
		int rval = _OdbcException._Wrap(_Inner.ExecuteNonQuery);
		_CopyBack();
		return rval;
	}


	/// <inheritdoc/>
	public override Task<int> ExecuteNonQueryAsync(CancellationToken cancellationToken)
	{
		return _RunAsync(ExecuteNonQuery, cancellationToken);
	}


	/// <inheritdoc/>
	public override object? ExecuteScalar()
	{
		_Prepare();
		object? rval = _OdbcException._Wrap(_Inner.ExecuteScalar);
		_CopyBack();
		return rval;
	}


	/// <inheritdoc/>
	public override Task<object?> ExecuteScalarAsync(CancellationToken cancellationToken)
	{
		return _RunAsync(ExecuteScalar, cancellationToken);
	}


	/// <inheritdoc/>
	protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
	{
		_Prepare();
		return new _OdbcDataReader(this, _OdbcException._Wrap(() => _Inner.ExecuteReader(behavior)));
	}


	/// <inheritdoc/>
	protected override Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken)
	{
		return _RunAsync(() => ExecuteDbDataReader(behavior), cancellationToken);
	}


	/// <inheritdoc/>
	protected override void Dispose(bool disposing)
	{
		if(disposing) { _Inner.Dispose(); }
		base.Dispose(disposing);
	}
}
