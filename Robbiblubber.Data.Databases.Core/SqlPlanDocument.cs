namespace Robbiblubber.Data.Databases;



/// <summary>This class holds a plan as the DBMS has written it, in a format that its own tools open, for example the XML of a
///          SQL Server plan that SQL Server Management Studio shows (<see cref="SqlPlan.Document"/>).</summary>
public sealed class SqlPlanDocument
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="text">Text of the document.</param>
	/// <param name="extension">File extension with the dot, for example <c>.sqlplan</c>.</param>
	/// <param name="description">Description of the format for file dialogs, for example <c>SQL Server execution plan</c>.</param>
	/// <exception cref="ArgumentException">Thrown when the text or the extension is empty.</exception>
	public SqlPlanDocument(string text, string extension, string description)
	{
		ArgumentException.ThrowIfNullOrEmpty(text);
		ArgumentException.ThrowIfNullOrWhiteSpace(extension);
		ArgumentNullException.ThrowIfNull(description);

		Text = text;
		Extension = (extension.StartsWith('.') ? extension : ("." + extension));
		Description = description;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text of the document.</summary>
	public string Text
	{
		get;
	}


	/// <summary>Gets the file extension with the dot, for example <c>.sqlplan</c>.</summary>
	public string Extension
	{
		get;
	}


	/// <summary>Gets the description of the format for file dialogs.</summary>
	public string Description
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return Text;
	}
}
