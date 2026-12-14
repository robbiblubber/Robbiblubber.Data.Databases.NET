namespace Robbiblubber.Data.Databases.Oracle;



/// <summary>This record describes an error or warning of the compilation of a stored object, as <c>ALL_ERRORS</c> reports it.</summary>
/// <param name="Type">Type of the object, for example <c>PACKAGE BODY</c>.</param>
/// <param name="Line">Line in the stored source, starting with 1; 0 if the error has no position (views).</param>
/// <param name="Column">Column in the line, starting with 1; 0 if the error has no position.</param>
/// <param name="Text">Text, for example <c>PLS-00201: identifier 'X' must be declared</c>.</param>
/// <param name="IsWarning">Determines if this is a warning (<c>PLW-</c>), which does not make the object invalid.</param>
public sealed record class OracleCompilationError(string Type, int Line, int Column, string Text, bool IsWarning)
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	/// <remarks>Returns the position and the text, for example <c>3/5 PLS-00201: identifier 'X' must be declared</c>.</remarks>
	public override string ToString()
	{
		return ((Line > 0) ? (Line.ToString(System.Globalization.CultureInfo.InvariantCulture) + "/" + Column.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + Text) : Text);
	}
}
