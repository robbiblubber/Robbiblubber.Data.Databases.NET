namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;
using System.Runtime.Versioning;



/// <summary>This class implements a single-line <see cref="SqlEditor"/> for names and expressions in dialogs, for example the
///          columns of a constraint or the condition of a trigger.</summary>
/// <remarks><para>It looks like a text box: it has the font of the dialog and the height of a text box, Tab moves the focus
///          and Enter is not inserted. Auto completion and syntax highlighting work as in the editor; the part of the statement
///          before the field is set with <see cref="SqlEditor.CompletionPrefix"/> or
///          <see cref="SqlEditor.CompletionPrefixProvider"/>, for example <c>SELECT * FROM t WHERE </c> for a condition on the
///          table <c>t</c>.</para>
///          <para><see cref="Configure"/> takes the language and the catalog cache from the context of a command.</para></remarks>
/// <example><code>
/// SqlTextField field = new();
/// field.Configure(context);
/// field.CompletionPrefix = "SELECT * FROM HR.EMP WHERE ";
/// </code></example>
[SupportedOSPlatform("windows")]
[ToolboxBitmap(typeof(TextBox))]
public class SqlTextField: SqlEditor
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public SqlTextField(): base()
	{
		Multiline = false;
		WordWrap = false;
		AcceptsTab = false;
		ScrollBars = RichTextBoxScrollBars.None;
		HighlightCurrentStatement = false;
		Font = DefaultFont;
		_AdjustHeight();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Takes the language, the catalog cache and the settings of the application from the context of a command.</summary>
	/// <param name="context">Context, NULL for none.</param>
	/// <remarks>The field keeps its font and stays single-line.</remarks>
	public void Configure(CatalogCommandContext? context)
	{
		if(context is null) { return; }

		Font font = Font;
		context.Configure(this);
		Multiline = false;
		WordWrap = false;
		AcceptsTab = false;
		HighlightCurrentStatement = false;
		Font = font;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Sets the height of a text box with the font.</summary>
	private void _AdjustHeight()
	{
		using TextBox box = new() { Font = Font, BorderStyle = BorderStyle };
		Height = box.PreferredHeight;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] SqlEditor                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	protected override void OnFontChanged(EventArgs e)
	{
		base.OnFontChanged(e);
		_AdjustHeight();
	}


	/// <inheritdoc/>
	/// <remarks>Enter is not inserted; the dialog gets it, unless it accepts an auto completion item.</remarks>
	protected override bool IsInputKey(Keys keyData)
	{
		if((keyData & Keys.KeyCode) is Keys.Enter or Keys.Tab) { return ((_CompletionProvider.ActiveControl == this) && base.IsInputKey(keyData)); }
		return base.IsInputKey(keyData);
	}
}
