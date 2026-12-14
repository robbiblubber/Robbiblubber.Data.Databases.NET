namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class describes a part of a window that can be searched, for example a text box, a table or a tree.</summary>
/// <remarks><para>A target consists of units that are searched one after the other: a text box has one unit, its text; a table has
///          a unit for every cell, a list a unit for every row, a tree a unit for every node.</para>
///          <para>The texts are taken when the target is created. Units that cannot select a part of their text, such as cells,
///          report the whole unit as their current position.</para></remarks>
internal sealed class _SearchTarget
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Function that returns the text of a unit.</summary>
	private readonly Func<int, string> _GetText;

	/// <summary>Function that returns the current position, NULL if there is none.</summary>
	private readonly Func<(int Unit, int Start, int Length)?> _GetCurrent;

	/// <summary>Action that selects a match.</summary>
	private readonly Action<int, int, int> _Select;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="kind">Kind of the target.</param>
	/// <param name="key">Object the target stands for, usually its control.</param>
	/// <param name="count">Number of units.</param>
	/// <param name="getText">Function that returns the text of a unit.</param>
	/// <param name="getCurrent">Function that returns the current position (unit, start and length of the selection), NULL if
	///                          there is none.</param>
	/// <param name="select">Action that selects a match (unit, start and length).</param>
	internal _SearchTarget(_SearchTargets kind, object key, int count, Func<int, string> getText, Func<(int Unit, int Start, int Length)?> getCurrent,
						   Action<int, int, int> select)
	{
		_Kind = kind;
		_Key = key;
		_Count = Math.Max(0, count);
		_GetText = getText;
		_GetCurrent = getCurrent;
		_Select = select;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the kind of the target.</summary>
	internal _SearchTargets _Kind
	{
		get;
	}


	/// <summary>Gets the object the target stands for, usually its control.</summary>
	internal object _Key
	{
		get;
	}


	/// <summary>Gets the number of units.</summary>
	internal int _Count
	{
		get;
	}


	/// <summary>Gets the current position: the unit and the selection in it, NULL if there is none.</summary>
	/// <remarks>Positions outside the units are reported as NULL.</remarks>
	internal (int Unit, int Start, int Length)? _Current
	{
		get
		{
			if(_GetCurrent() is not { } rval) { return null; }
			return (((rval.Unit >= 0) && (rval.Unit < _Count)) ? (rval.Unit, Math.Max(0, rval.Start), Math.Max(0, rval.Length)) : null);
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of a unit.</summary>
	/// <param name="unit">Unit.</param>
	/// <returns>Returns the text.</returns>
	internal string _GetUnitText(int unit)
	{
		return (_GetText(unit) ?? string.Empty);
	}


	/// <summary>Selects a match.</summary>
	/// <param name="match">Match.</param>
	internal void _SelectMatch(_SearchMatch match)
	{
		_Select(match._Unit, match._Index, match._Length);
	}
}
