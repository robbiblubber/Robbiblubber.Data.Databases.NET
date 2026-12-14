namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>Classes that implement this interface edit the settings of a provider.</summary>
/// <remarks><para>An editor provides a control that the client places in a dialog. It edits a copy of the values: nothing is
///          changed until <see cref="SaveTo"/> is called.</para>
///          <para>The client calls <see cref="ValidateInput"/> whenever <see cref="InputChanged"/> occurs and enables its OK button only
///          for a valid input.</para>
///          <para>Editors are created by <see cref="IDbProviderVisuals.CreateEditor"/>; <see cref="DefaultProviderEditor"/> builds
///          the input from the settings of the provider type.</para></remarks>
[SupportedOSPlatform("windows")]
public interface IProviderEditor: IDisposable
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

	/// <summary>Shows the settings of a provider.</summary>
	/// <param name="provider">Provider.</param>
	public void LoadFrom(IDbProvider provider);


	/// <summary>Validates the input.</summary>
	/// <param name="message">Returns a message that tells what is wrong, NULL if the input is valid.</param>
	/// <returns>Returns TRUE if the input is valid, otherwise returns FALSE.</returns>
	/// <remarks>The method is called after each change; it must not change the focus or show messages.</remarks>
	public bool ValidateInput(out string? message);


	/// <summary>Writes the input to a provider.</summary>
	/// <param name="provider">Provider of the type that has been loaded.</param>
	public void SaveTo(IDbProvider provider);
}
