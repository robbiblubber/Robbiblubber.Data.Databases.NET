namespace Robbiblubber.Data.Databases;



/// <summary>This class represents a row of a result while it is edited (see <see cref="SqlTableChanges"/>).</summary>
public sealed class SqlEditRow
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Original values, NULL for a new row.</summary>
	private readonly object?[]? _Original;

	/// <summary>Number of columns.</summary>
	private readonly int _Count;

	/// <summary>Current values, NULL as long as an existing row is unchanged.</summary>
	private object?[]? _Values = null;

	/// <summary>Flags of the changed values, NULL as long as an existing row is unchanged.</summary>
	private bool[]? _Changed = null;

	/// <summary>Error of the last apply, NULL if there is none.</summary>
	private string? _Error = null;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="original">Original values, NULL for a new row.</param>
	/// <param name="count">Number of columns.</param>
	internal SqlEditRow(object?[]? original, int count)
	{
		_Original = original;
		_Count = count;
		if(original is null)
		{
			_Values = new object?[count];
			_Changed = new bool[count];
			State = SqlEditRowState.INSERTED;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets a value.</summary>
	/// <remarks>In a new row, setting a value marks it as set even if it is NULL: the <c>INSERT</c> writes it instead of the
	///          default.</remarks>
	/// <param name="ordinal">Position of the column.</param>
	/// <param name="value">Value.</param>
	/// <returns>Returns TRUE if the row has changed, otherwise returns FALSE.</returns>
	internal bool _Set(int ordinal, object? value)
	{
		if(SqlTableChanges.AreEqual(this[ordinal], value) && ((_Original is not null) || _Changed![ordinal])) { return false; }

		if(_Values is null)
		{
			_Values = (object?[]) _Original!.Clone();
			_Changed = new bool[_Count];
		}
		_Values[ordinal] = value;
		_Changed![ordinal] = ((_Original is null) || (!SqlTableChanges.AreEqual(_Original[ordinal], value)));

		if(_Original is not null)
		{
			if(_Changed.Contains(true))
			{
				if(State == SqlEditRowState.UNCHANGED) { State = SqlEditRowState.MODIFIED; }
			}
			else
			{
				_Values = null;
				_Changed = null;
				if(State == SqlEditRowState.MODIFIED) { State = SqlEditRowState.UNCHANGED; }
			}
		}
		Error = null;
		return true;
	}


	/// <summary>Reverts a value to the original value; in a new row, the value is no longer set.</summary>
	/// <param name="ordinal">Position of the column.</param>
	/// <returns>Returns TRUE if the row has changed, otherwise returns FALSE.</returns>
	internal bool _RevertValue(int ordinal)
	{
		if((_Changed is null) || (!_Changed[ordinal])) { return false; }
		if(_Original is not null) { return _Set(ordinal, _Original[ordinal]); }

		_Values![ordinal] = null;
		_Changed[ordinal] = false;
		Error = null;
		return true;
	}


	/// <summary>Reverts all values of an existing row and clears the deletion mark.</summary>
	internal void _Revert()
	{
		_Values = null;
		_Changed = null;
		State = SqlEditRowState.UNCHANGED;
		Error = null;
	}


	/// <summary>Marks an existing row as deleted or clears the mark.</summary>
	/// <param name="deleted">Determines if the row is deleted.</param>
	internal void _SetDeleted(bool deleted)
	{
		if(deleted) { State = SqlEditRowState.DELETED; }
		else { State = ((_Changed is not null) ? SqlEditRowState.MODIFIED : SqlEditRowState.UNCHANGED); }
		Error = null;
	}


	/// <summary>Takes over the current values of columns from the database as original values, for example after a conflict.</summary>
	/// <param name="current">Current values, by the positions of the result.</param>
	/// <param name="ordinals">Positions of the columns that are taken over.</param>
	/// <param name="keep">Determines if changed values are kept (the next apply overwrites the row); otherwise the changes of these
	///                    columns are discarded and a deletion mark is cleared.</param>
	/// <remarks>The original values are the row of the result, so the result shows the current values as well.</remarks>
	internal void _Rebase(object?[] current, IReadOnlyList<int> ordinals, bool keep)
	{
		if(_Original is null) return;

		foreach(int i in ordinals)
		{
			_Original[i] = current[i];
			if(_Values is null) continue;

			if(keep && _Changed![i]) { _Changed[i] = (!SqlTableChanges.AreEqual(current[i], _Values[i])); }
			else
			{
				_Values[i] = current[i];
				_Changed![i] = false;
			}
		}
		if((_Changed is not null) && (!_Changed.Contains(true)))
		{
			_Values = null;
			_Changed = null;
		}
		if((!keep) || (State != SqlEditRowState.DELETED)) { State = ((_Changed is not null) ? SqlEditRowState.MODIFIED : SqlEditRowState.UNCHANGED); }
		Error = null;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the state.</summary>
	public SqlEditRowState State
	{
		get; private set;
	} = SqlEditRowState.UNCHANGED;


	/// <summary>Gets the original values, NULL for a new row.</summary>
	public IReadOnlyList<object?>? Original
	{
		get { return _Original; }
	}


	/// <summary>Gets the current value of a column.</summary>
	/// <param name="ordinal">Position of the column.</param>
	/// <returns>Returns the value.</returns>
	public object? this[int ordinal]
	{
		get { return ((_Values is null) ? _Original![ordinal] : _Values[ordinal]); }
	}


	/// <summary>Gets the number of columns.</summary>
	public int Count
	{
		get { return _Count; }
	}


	/// <summary>Gets the error of the last apply, NULL if there is none. The error is cleared when the row is changed.</summary>
	public string? Error
	{
		get { return _Error; }
		internal set
		{
			_Error = value;
			if(value is null) { IsConflict = false; }
		}
	}


	/// <summary>Gets if the last apply has failed because the row has been changed or deleted in the database since it has been read
	///          (see <see cref="SqlTableChanges.CheckOriginalValues"/>); <see cref="ISqlInterpreter.ResolveConflictsAsync"/> resolves
	///          it. It is cleared with <see cref="Error"/>.</summary>
	public bool IsConflict
	{
		get; internal set;
	}


	/// <summary>Gets if the row has pending changes.</summary>
	public bool HasChanges
	{
		get { return (State != SqlEditRowState.UNCHANGED); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if the value of a column has been changed (or set, in a new row).</summary>
	/// <param name="ordinal">Position of the column.</param>
	/// <returns>Returns TRUE if the value has been changed, otherwise returns FALSE.</returns>
	public bool IsChanged(int ordinal)
	{
		return ((_Changed is not null) && _Changed[ordinal]);
	}


	/// <summary>Gets the current values.</summary>
	/// <returns>Returns a copy of the values.</returns>
	public object?[] GetValues()
	{
		return (object?[]) ((_Values ?? _Original)!.Clone());
	}
}
