namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;
using System.Runtime.Versioning;

using Microsoft.Data.Sqlite;

using Robbiblubber.Data.Databases.Controls;
using Robbiblubber.Data.Databases.Sqlite;

using static Robbiblubber.Data.Databases.UnitTests.DbSettingConditionTests;



/// <summary>This class tests how <see cref="DefaultProviderEditor"/> and <see cref="DefaultOptionsEditor"/> show settings that
///          depend on others, the switch of the connection string and the groups that can be folded in.</summary>
[TestFixture]
[Apartment(ApartmentState.STA)]
[SupportedOSPlatform("windows")]
[NonParallelizable]
public class SettingsLayoutTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Group "Advanced".</summary>
	private const string _ADVANCED = "databases:group.advanced";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the test providers.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new _ConditionProviderDescriptor());
		DbProviders.Register(new _LayoutProviderDescriptor());
	}


	/// <summary>Folds the group "Advanced" in again, as it is at the start of a session.</summary>
	[TearDown]
	public void TearDownTest()
	{
		using DefaultProviderEditor editor = new();
		editor._SettingsLayout.SetCollapsed(_ADVANCED, true);
	}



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


	/// <summary>Gets the option of the switch for the connection string.</summary>
	/// <param name="editor">Editor.</param>
	/// <param name="connectionString">Determines if the option for the connection string is returned, otherwise the option for the
	///                                single settings.</param>
	/// <returns>Returns the option.</returns>
	private static RadioButton _Option(IProviderEditor editor, bool connectionString)
	{
		RadioButton[] options = _All(editor.Control).OfType<RadioButton>().ToArray();

		Assert.That(options, Has.Length.EqualTo(2));
		return options[connectionString ? 1 : 0];
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that only the inputs of settings that apply are shown, also after a change of the input.</summary>
	[Test]
	public void Editor_HidesSettingsThatDoNotApply()
	{
		using DefaultProviderEditor editor = new();

		editor.LoadFrom(new _ConditionProvider() { Name = "x", Mode = _Mode.FILE });
		Assert.That(editor._IsInputVisible("FileName"), Is.True);
		Assert.That(editor._IsInputVisible("Host"), Is.False);
		Assert.That(editor._IsInputVisible("CaFile"), Is.False);

		ComboBox mode = _All(editor.Control).OfType<ComboBox>().First();
		mode.SelectedIndex = (int) _Mode.SERVER;
		Assert.That(editor._IsInputVisible("FileName"), Is.False);
		Assert.That(editor._IsInputVisible("Host"), Is.True);
		Assert.That(editor._IsInputVisible("CaFile"), Is.False, "Secure is off.");

		_All(editor.Control).OfType<CheckBox>().First(m => m.Text == "Secure").Checked = true;
		Assert.That(editor._IsInputVisible("CaFile"), Is.True);
	}


	/// <summary>Tests that hidden inputs keep their values and are saved to the provider.</summary>
	[Test]
	public void Editor_HiddenInputsKeepValues()
	{
		using DefaultProviderEditor editor = new();

		editor.LoadFrom(new _ConditionProvider() { Name = "x", Mode = _Mode.FILE, Host = "db" });
		Assert.That(editor._IsInputVisible("Host"), Is.False);

		_ConditionProvider q = new();
		editor.SaveTo(q);
		Assert.That(q.Host, Is.EqualTo("db"));
	}


	/// <summary>Tests the switch between the single settings and the connection string.</summary>
	[Test]
	public void Editor_ConnectionStringMode()
	{
		using DefaultProviderEditor editor = new();

		editor.LoadFrom(new _ConditionProvider() { Name = "x", Mode = _Mode.FILE, FileName = "a.db", EnhancedConnectionString = "Data Source=b.db" });
		Assert.That(_Option(editor, true).Checked, Is.True);
		Assert.That(editor._IsInputVisible("EnhancedConnectionString"), Is.True);
		Assert.That(editor._IsInputVisible("Mode"), Is.False);
		Assert.That(editor._IsInputVisible("FileName"), Is.False);
		Assert.That(editor._IsInputVisible("Name"), Is.True);
		Assert.That(editor._IsInputVisible("ServerOutput"), Is.True, "Not a setting of the connection.");

		_Option(editor, false).Checked = true;
		Assert.That(editor._IsInputVisible("EnhancedConnectionString"), Is.False);
		Assert.That(editor._IsInputVisible("FileName"), Is.True);

		_ConditionProvider q = new();
		editor.SaveTo(q);
		Assert.That(q.EnhancedConnectionString, Is.Empty);
		Assert.That(q.FileName, Is.EqualTo("a.db"));

		_Option(editor, true).Checked = true;
		editor.SaveTo(q);
		Assert.That(q.EnhancedConnectionString, Is.EqualTo("Data Source=b.db"), "The text is kept while the single settings are chosen.");
	}


	/// <summary>Tests that the connection string is required in its mode and the single settings outside of it.</summary>
	[Test]
	public void Editor_ConnectionStringRequired()
	{
		using DefaultProviderEditor editor = new();

		editor.LoadFrom(new _ConditionProvider() { Name = "x", Mode = _Mode.FILE });
		Assert.That(_Option(editor, false).Checked, Is.True);
		Assert.That(editor.ValidateInput(out string? message), Is.False, "The file is missing.");
		Assert.That(message, Is.Not.Empty);

		_Option(editor, true).Checked = true;
		Assert.That(editor.ValidateInput(out message), Is.False, "The connection string is missing.");

		_All(editor.Control).OfType<TextBox>().First(m => m.Multiline).Text = "Data Source=:memory:";
		Assert.That(editor.ValidateInput(out message), Is.True, "The file does not apply.");
		Assert.That(message, Is.Null);
	}


	/// <summary>Tests that warnings do not make the input invalid, but are returned as message.</summary>
	[Test]
	public void Editor_Warning()
	{
		using DefaultProviderEditor editor = new();

		editor.LoadFrom(new _ConditionProvider() { Name = "x", Mode = _Mode.CLOUD, Host = "db", Token = "t", Secure = false });
		Assert.That(editor.ValidateInput(out string? message), Is.True);
		Assert.That(message, Is.EqualTo("Not secure."));
	}


	/// <summary>Tests that the group "Advanced" is folded in at first and is folded out for an error in it.</summary>
	[Test]
	public void Editor_AdvancedGroup()
	{
		using DefaultProviderEditor editor = new();

		editor.LoadFrom(new _LayoutProvider() { Name = "x", Schema = "s" });
		Assert.That(editor._SettingsLayout.IsCollapsed(_ADVANCED), Is.True);
		Assert.That(editor._IsInputVisible("Schema"), Is.True, "A folded-in group does not hide the input.");

		Button header = _All(editor.Control).OfType<Button>().Single();
		Assert.That(header.Text, Does.StartWith("▸"));

		editor.LoadFrom(new _LayoutProvider() { Name = "x" });
		Assert.That(editor.ValidateInput(out _), Is.False);
		Assert.That(editor._SettingsLayout.IsCollapsed(_ADVANCED), Is.False);
		Assert.That(header.Text, Does.StartWith("▾"));
	}


	/// <summary>Tests that a group whose settings do not apply is hidden with its header.</summary>
	[Test]
	public void Editor_EmptyGroupHidden()
	{
		using DefaultProviderEditor editor = new();

		editor.LoadFrom(new _LayoutProvider() { Name = "x", Schema = "s", Tls = false });
		Assert.That(editor._IsInputVisible("TlsFile"), Is.False);
		Assert.That(editor._SettingsLayout.IsGroupVisible(_ADVANCED), Is.True);

		editor.LoadFrom(new _LayoutProvider() { Name = "x", EnhancedConnectionString = "Data Source=:memory:" });
		Assert.That(editor._IsInputVisible("Schema"), Is.False);
		Assert.That(editor._IsInputVisible("Tls"), Is.False);
		Assert.That(editor._IsInputVisible("SaveSecrets"), Is.True, "Settings outside the connection stay visible.");
		Assert.That(editor._SettingsLayout.IsGroupVisible(_ADVANCED), Is.True);

		editor._SettingsLayout.SetVisible("SaveSecrets", false);
		editor._SettingsLayout.SetVisible("HistoryMode", false);
		Assert.That(editor._SettingsLayout.IsGroupVisible(_ADVANCED), Is.False, "No input of the group is shown.");
		Assert.That(_All(editor.Control).OfType<Button>().Single().Visible, Is.False);
	}


	/// <summary>Tests that the options editor shows settings by their conditions.</summary>
	[Test]
	public void OptionsEditor_Conditions()
	{
		using DefaultOptionsEditor editor = new();

		editor.LoadFrom(new _LayoutOptions() { Enabled = false });
		Assert.That(editor._SettingsLayout.IsVisible("Limit"), Is.False);

		_All(editor.Control).OfType<CheckBox>().Single().Checked = true;
		Assert.That(editor._SettingsLayout.IsVisible("Limit"), Is.True);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _LayoutProvider                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a provider with a required setting in the group "Advanced".</summary>
	public sealed class _LayoutProvider: DbProviderBase
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets or sets the schema.</summary>
		[DbSetting("unittest:setting.schema", "Schema", Order = 800, Required = true, Group = _ADVANCED, GroupText = "Advanced")]
		public string Schema
		{
			get; set;
		} = string.Empty;


		/// <summary>Gets or sets if TLS is used.</summary>
		[DbSetting("unittest:setting.tls", "TLS", Order = 810, Group = _ADVANCED, GroupText = "Advanced")]
		public bool Tls
		{
			get; set;
		}


		/// <summary>Gets or sets the TLS file.</summary>
		[DbSetting("unittest:setting.tlsfile", "TLS file", Order = 820, Group = _ADVANCED, GroupText = "Advanced")]
		[DbSettingCondition(nameof(Tls), true)]
		public string TlsFile
		{
			get; set;
		} = string.Empty;



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [override] DbProviderBase                                                                                    //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		protected override string _BuildConnectionString()
		{
			return new SqliteConnectionStringBuilder() { DataSource = ":memory:" }.ConnectionString;
		}


		/// <inheritdoc/>
		protected override DbConnection _CreateConnection(string connectionString)
		{
			return new SqliteConnection(connectionString);
		}


		/// <inheritdoc/>
		protected override ICatalog _CreateCatalog()
		{
			throw new NotSupportedException();
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _LayoutProviderDescriptor                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements the descriptor of <see cref="_LayoutProvider"/>.</summary>
	[DbProvider(KEY, "Layout test")]
	public sealed class _LayoutProviderDescriptor: DbProviderDescriptor<_LayoutProvider>
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public constants                                                                                             //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Provider key.</summary>
		public const string KEY = "unittest.layout";



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [override] DbProviderDescriptor                                                                              //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		public override ISqlLanguage Language
		{
			get { return SqliteLanguage.Instance; }
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _LayoutOptions                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements options with a condition.</summary>
	private sealed class _LayoutOptions: DbOptions
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets or sets if the feature is enabled.</summary>
		[DbSetting("unittest:option.enabled", "Enabled", Order = 100)]
		public bool Enabled
		{
			get; set;
		}


		/// <summary>Gets or sets the limit, only while the feature is enabled.</summary>
		[DbSetting("unittest:option.limit", "Limit", Order = 110)]
		[DbSettingCondition(nameof(Enabled), true)]
		public int Limit
		{
			get; set;
		} = 10;
	}
}
