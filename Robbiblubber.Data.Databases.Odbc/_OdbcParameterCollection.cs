namespace Robbiblubber.Data.Databases.Odbc;

using System.Collections;
using System.Data.Common;
using System.Data.Odbc;



/// <summary>This class implements the parameters of a <see cref="_OdbcCommand"/>.</summary>
/// <remarks><para>The collection keeps the parameters as they have been added; the command passes copies to the driver in the order of
///          the references in its text. Names are compared case-insensitively, with or without prefix.</para>
///          <para>Parameters of other drivers, which code written for any <see cref="DbConnection"/> may create, are converted to
///          ODBC parameters with name, value, direction and size; the data type is taken from the value. Such a parameter is found
///          again by its name.</para></remarks>
internal sealed class _OdbcParameterCollection: DbParameterCollection
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Lock object for <see cref="SyncRoot"/>.</summary>
	private readonly object _Sync = new();



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Casts a value to a parameter.</summary>
	/// <param name="value">Value.</param>
	/// <returns>Returns the parameter.</returns>
	/// <exception cref="ArgumentException">Thrown when the value is no <see cref="DbParameter"/>.</exception>
	private static OdbcParameter _Cast(object? value)
	{
		return value switch
		{
			OdbcParameter p => p,
			DbParameter p => new OdbcParameter { ParameterName = p.ParameterName, Value = p.Value, Direction = p.Direction, Size = p.Size,
												 IsNullable = p.IsNullable, SourceColumn = p.SourceColumn },
			_ => throw new ArgumentException("The value is no parameter.", nameof(value))
		};
	}


	/// <summary>Removes the prefix from a parameter name.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the name without prefix.</returns>
	private static string _Normalize(string? name)
	{
		name ??= string.Empty;
		return (((name.Length > 1) && ("@:?$".IndexOf(name[0]) >= 0)) ? name[1..] : name);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the parameters.</summary>
	internal List<OdbcParameter> _Items
	{
		get;
	} = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbParameterCollection                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override int Count
	{
		get { return _Items.Count; }
	}


	/// <inheritdoc/>
	public override object SyncRoot
	{
		get { return _Sync; }
	}


	/// <inheritdoc/>
	public override int Add(object value)
	{
		_Items.Add(_Cast(value));
		return (_Items.Count - 1);
	}


	/// <inheritdoc/>
	public override void AddRange(Array values)
	{
		foreach(object? i in values) { Add(i!); }
	}


	/// <inheritdoc/>
	public override void Clear()
	{
		_Items.Clear();
	}


	/// <inheritdoc/>
	public override bool Contains(object value)
	{
		return (IndexOf(value) >= 0);
	}


	/// <inheritdoc/>
	public override bool Contains(string value)
	{
		return (IndexOf(value) >= 0);
	}


	/// <inheritdoc/>
	public override void CopyTo(Array array, int index)
	{
		((ICollection) _Items).CopyTo(array, index);
	}


	/// <inheritdoc/>
	public override IEnumerator GetEnumerator()
	{
		return _Items.GetEnumerator();
	}


	/// <inheritdoc/>
	protected override DbParameter GetParameter(int index)
	{
		return _Items[index];
	}


	/// <inheritdoc/>
	protected override DbParameter GetParameter(string parameterName)
	{
		int n = IndexOf(parameterName);
		if(n < 0) { throw new IndexOutOfRangeException($"Parameter \"{parameterName}\" not found."); }
		return _Items[n];
	}


	/// <inheritdoc/>
	public override int IndexOf(object value)
	{
		return value switch
		{
			OdbcParameter p => _Items.IndexOf(p),
			DbParameter p => IndexOf(p.ParameterName),
			_ => -1
		};
	}


	/// <inheritdoc/>
	public override int IndexOf(string parameterName)
	{
		string name = _Normalize(parameterName);
		return _Items.FindIndex(m => string.Equals(_Normalize(m.ParameterName), name, StringComparison.OrdinalIgnoreCase));
	}


	/// <inheritdoc/>
	public override void Insert(int index, object value)
	{
		_Items.Insert(index, _Cast(value));
	}


	/// <inheritdoc/>
	public override void Remove(object value)
	{
		int n = IndexOf(value);
		if(n >= 0) { _Items.RemoveAt(n); }
	}


	/// <inheritdoc/>
	public override void RemoveAt(int index)
	{
		_Items.RemoveAt(index);
	}


	/// <inheritdoc/>
	public override void RemoveAt(string parameterName)
	{
		int n = IndexOf(parameterName);
		if(n >= 0) { _Items.RemoveAt(n); }
	}


	/// <inheritdoc/>
	protected override void SetParameter(int index, DbParameter value)
	{
		_Items[index] = _Cast(value);
	}


	/// <inheritdoc/>
	protected override void SetParameter(string parameterName, DbParameter value)
	{
		int n = IndexOf(parameterName);
		if(n < 0) { _Items.Add(_Cast(value)); } else { _Items[n] = _Cast(value); }
	}
}
