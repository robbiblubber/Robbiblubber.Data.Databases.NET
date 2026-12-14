namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>Classes that implement this interface edit options of a provider type or a plug-in (see <see cref="DbOptions"/>).</summary>
/// <remarks><para>An editor provides a control that rqoon places on a tab of its settings window. It edits a copy of the values:
///          nothing is changed until <see cref="SaveTo"/> is called.</para>
///          <para>The settings window calls <see cref="ValidateInput"/> when it is confirmed and does not close for an invalid
///          input.</para>
///          <para>Editors for the options of a provider type are created by <see cref="IDbProviderVisuals.CreateOptionsEditor"/>;
///          <see cref="DefaultOptionsEditor"/> builds the input from the settings of the options.</para></remarks>
[SupportedOSPlatform("windows")]
public interface IOptionsEditor: IDisposable
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public events                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Occurs when the input has been changed by the user or by <see cref="LoadFrom"/>.</summary>
	public event EventHandler? InputChanged;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the control.</summary>
	public Control Control { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Shows options.</summary>
	/// <param name="options">Options.</param>
	public void LoadFrom(DbOptions options);


	/// <summary>Validates the input.</summary>
	/// <param name="message">Returns a message that tells what is wrong, NULL if the input is valid.</param>
	/// <returns>Returns TRUE if the input is valid, otherwise returns FALSE.</returns>
	/// <remarks>The method must not change the focus or show messages.</remarks>
	public bool ValidateInput(out string? message);


	/// <summary>Writes the input to options.</summary>
	/// <param name="options">Options of the type that has been loaded.</param>
	public void SaveTo(DbOptions options);
}
