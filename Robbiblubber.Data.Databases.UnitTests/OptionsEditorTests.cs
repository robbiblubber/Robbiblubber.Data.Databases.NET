namespace Robbiblubber.Data.Databases.UnitTests;

using System.Runtime.Versioning;

using Robbiblubber.Data.Databases.Controls;



/// <summary>This class tests <see cref="DefaultOptionsEditor"/>.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
public class OptionsEditorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets all controls of a control.</summary>
	/// <param name="control">Control.</param>
	/// <returns>Returns the controls.</returns>
	private static IEnumerable<Control> _All(Control control)
	{
		foreach(Control i in control.Controls)
		{
			yield return i;
			foreach(Control j in _All(i)) { yield return j; }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the default visuals create the default editor.</summary>
	[Test]
	public void Visuals_CreateOptionsEditor()
	{
		using IOptionsEditor editor = DbProviderVisuals.Default.CreateOptionsEditor();
		Assert.That(editor, Is.InstanceOf<DefaultOptionsEditor>());
	}


	/// <summary>Tests loading and saving with the default editor.</summary>
	[Test]
	public void Editor_LoadAndSave()
	{
		TestOptions o = new() { Label = "Text", Enabled = false, Limit = 42, Mode = DbHistoryMode.ENCRYPTED };
		using IOptionsEditor editor = new DefaultOptionsEditor();
		int n = 0;
		editor.InputChanged += (s, e) => n++;

		editor.LoadFrom(o);
		Assert.That(n, Is.EqualTo(1));
		Assert.That(_All(editor.Control).OfType<CheckBox>().Count(), Is.EqualTo(1));
		Assert.That(_All(editor.Control).OfType<ComboBox>().Count(), Is.EqualTo(1));
		Assert.That(_All(editor.Control).OfType<NumericUpDown>().Single().Value, Is.EqualTo(42));
		Assert.That(_All(editor.Control).OfType<Button>().Select(m => m.Text), Does.Contain("▾ More"));

		_All(editor.Control).OfType<NumericUpDown>().Single().Value = 43;
		Assert.That(n, Is.EqualTo(2));

		TestOptions p = new();
		editor.SaveTo(p);
		Assert.That(p.Label, Is.EqualTo("Text"));
		Assert.That(p.Enabled, Is.False);
		Assert.That(p.Limit, Is.EqualTo(43));
		Assert.That(p.Mode, Is.EqualTo(DbHistoryMode.ENCRYPTED));
		Assert.That(o.Limit, Is.EqualTo(42));
	}


	/// <summary>Tests the validation of required settings and options of another type.</summary>
	[Test]
	public void Editor_Validate()
	{
		using IOptionsEditor editor = new DefaultOptionsEditor();

		editor.LoadFrom(new TestOptions() { Label = string.Empty });
		Assert.That(editor.ValidateInput(out string? message), Is.False);
		Assert.That(message, Does.Contain("Label"));

		_All(editor.Control).OfType<TextBox>().First().Text = "x";
		Assert.That(editor.ValidateInput(out message), Is.True);
		Assert.That(message, Is.Null);

		Assert.Throws<ArgumentException>(() => editor.SaveTo(new _OtherOptions()));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _OtherOptions                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements options of another type.</summary>
	private sealed class _OtherOptions: DbOptions
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets or sets a value.</summary>
		public int Value
		{
			get; set;
		}
	}
}
