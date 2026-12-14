namespace Robbiblubber.Data.Databases;

using System.Text;



/// <summary>This class represents a step of an execution plan (<see cref="SqlPlan"/>), for example a scan of a table.</summary>
/// <remarks>A step has a text, the steps it consists of and, depending on the DBMS, further values such as the estimated cost or
///          number of rows.</remarks>
public sealed class SqlPlanNode
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="text">Text, for example <c>SCAN customer</c>.</param>
	/// <param name="children">Steps this step consists of, NULL for none.</param>
	/// <param name="properties">Further values by name, for example <c>Cost</c>, NULL for none.</param>
	/// <param name="warning">Warning about the step, for example that its estimated rows differ much from the actual rows; NULL for
	///                       none.</param>
	public SqlPlanNode(string text, IEnumerable<SqlPlanNode>? children = null, IEnumerable<KeyValuePair<string, object?>>? properties = null, string? warning = null)
	{
		ArgumentNullException.ThrowIfNull(text);

		Text = text;
		Children = (children?.ToList() ?? []);
		Properties = (properties?.ToList() ?? []);
		Warning = (string.IsNullOrWhiteSpace(warning) ? null : warning);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text.</summary>
	public string Text
	{
		get;
	}


	/// <summary>Gets the steps this step consists of.</summary>
	public IReadOnlyList<SqlPlanNode> Children
	{
		get;
	}


	/// <summary>Gets further values by name, for example the estimated cost; empty if the DBMS has none.</summary>
	public IReadOnlyList<KeyValuePair<string, object?>> Properties
	{
		get;
	}


	/// <summary>Gets a warning about the step, for example that its estimated rows differ much from the actual rows.</summary>
	/// <remarks>Clients highlight steps with a warning. NULL if there is none.</remarks>
	public string? Warning
	{
		get;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the text with the further values, for example <c>SCAN customer (Cost: 3)</c>.</summary>
	/// <param name="format">Function that formats a value, NULL for <see cref="object.ToString"/>.</param>
	/// <returns>Returns the text.</returns>
	public string GetDisplayText(Func<object?, string>? format = null)
	{
		if(Properties.Count == 0) { return Text; }

		format ??= (m => (m?.ToString() ?? "NULL"));
		return (Text + " (" + string.Join(", ", Properties.Select(m => m.Key + ": " + format(m.Value))) + ")");
	}


	/// <summary>Writes the step and its children as indented lines.</summary>
	/// <remarks>The warning of a step follows its text after <c>--</c>.</remarks>
	/// <param name="text">Text that receives the lines.</param>
	/// <param name="indent">Indentation of this step.</param>
	/// <param name="format">Function that formats a value, NULL for <see cref="object.ToString"/>.</param>
	public void Write(StringBuilder text, string indent = "", Func<object?, string>? format = null)
	{
		ArgumentNullException.ThrowIfNull(text);

		text.Append(indent).Append(GetDisplayText(format));
		if(Warning is not null) { text.Append(" -- ").Append(Warning); }
		text.AppendLine();
		foreach(SqlPlanNode i in Children) { i.Write(text, indent + "  ", format); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] object                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override string ToString()
	{
		return GetDisplayText();
	}
}
