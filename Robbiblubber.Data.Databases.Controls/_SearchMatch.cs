namespace Robbiblubber.Data.Databases.Controls;



/// <summary>This class describes a match found by a <see cref="_TextSearch"/>.</summary>
internal sealed class _SearchMatch
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="target">Target.</param>
	/// <param name="unit">Unit of the target.</param>
	/// <param name="index">Position of the match in the text of the unit.</param>
	/// <param name="length">Length of the match.</param>
	/// <param name="wrapped">Determines if the search has passed the end (or, searching backwards, the beginning) and continued at
	///                       the other end.</param>
	internal _SearchMatch(_SearchTarget target, int unit, int index, int length, bool wrapped)
	{
		_Target = target;
		_Unit = unit;
		_Index = index;
		_Length = length;
		_Wrapped = wrapped;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the target.</summary>
	internal _SearchTarget _Target
	{
		get;
	}


	/// <summary>Gets the unit of the target.</summary>
	internal int _Unit
	{
		get;
	}


	/// <summary>Gets the position of the match in the text of the unit.</summary>
	internal int _Index
	{
		get;
	}


	/// <summary>Gets the length of the match.</summary>
	internal int _Length
	{
		get;
	}


	/// <summary>Gets if the search has passed the end (or, searching backwards, the beginning) and continued at the other
	///          end.</summary>
	internal bool _Wrapped
	{
		get;
	}
}
