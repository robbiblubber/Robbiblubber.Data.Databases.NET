namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class implements a set of text ranges, for example the ranges that have been formatted already.</summary>
/// <remarks>Ranges are half-open (<c>[Start, End)</c>), sorted and do not overlap; adjacent ranges are merged.</remarks>
[SupportedOSPlatform("windows")]
internal sealed class _RangeSet
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Ranges.</summary>
	private readonly List<(int Start, int End)> _Ranges = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the ranges.</summary>
	internal IReadOnlyList<(int Start, int End)> _Items
	{
		get { return _Ranges; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal methods                                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Removes all ranges.</summary>
	internal void _Clear()
	{
		_Ranges.Clear();
	}


	/// <summary>Adds a range.</summary>
	/// <param name="start">Start position.</param>
	/// <param name="end">End position.</param>
	internal void _Add(int start, int end)
	{
		if(end <= start) return;

		int i = 0;
		while((i < _Ranges.Count) && (_Ranges[i].End < start)) { i++; }

		while((i < _Ranges.Count) && (_Ranges[i].Start <= end))
		{
			start = Math.Min(start, _Ranges[i].Start);
			end = Math.Max(end, _Ranges[i].End);
			_Ranges.RemoveAt(i);
		}
		_Ranges.Insert(i, (start, end));
	}


	/// <summary>Removes a range.</summary>
	/// <param name="start">Start position.</param>
	/// <param name="end">End position.</param>
	internal void _Remove(int start, int end)
	{
		if(end <= start) return;

		for(int i = _Ranges.Count - 1; i >= 0; i--)
		{
			(int s, int e) = _Ranges[i];
			if((e <= start) || (s >= end)) { continue; }

			_Ranges.RemoveAt(i);
			if(e > end) { _Ranges.Insert(i, (end, e)); }
			if(s < start) { _Ranges.Insert(i, (s, start)); }
		}
	}


	/// <summary>Adjusts the ranges to a change of the text: the removed part is removed, ranges after it are moved.</summary>
	/// <param name="change">Change.</param>
	internal void _Apply(SqlDocumentChange change)
	{
		_Remove(change.Position, change.Position + change.RemovedLength);

		for(int i = 0; i < _Ranges.Count; i++)
		{
			(int s, int e) = _Ranges[i];
			_Ranges[i] = (change.Map(s), change.Map(e));
		}
		_Ranges.RemoveAll(m => m.End <= m.Start);
	}


	/// <summary>Gets the first part of a range that is not in the set.</summary>
	/// <param name="start">Start position.</param>
	/// <param name="end">End position.</param>
	/// <returns>Returns the first gap, NULL if the range is covered completely.</returns>
	internal (int Start, int End)? _GetFirstGap(int start, int end)
	{
		foreach((int s, int e) in _Ranges)
		{
			if(e <= start) { continue; }
			if(s > start) { return (start, Math.Min(s, end)); }

			start = e;
			if(start >= end) { return null; }
		}
		return ((start < end) ? (start, end) : null);
	}
}
