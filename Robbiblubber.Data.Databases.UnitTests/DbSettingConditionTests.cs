namespace Robbiblubber.Data.Databases.UnitTests;

using System.Data.Common;

using Microsoft.Data.Sqlite;

using Robbiblubber.Data.Databases.Sqlite;
using Robbiblubber.Spellbook;



/// <summary>This class tests <see cref="DbSettingConditionAttribute"/>, <see cref="DbProviderSetting.IsApplicable(object)"/>,
///          <see cref="IDbProvider.IsApplicable"/> and <see cref="IDbProvider.ValidateSettings"/>.</summary>
[TestFixture]
[NonParallelizable]
public class DbSettingConditionTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the test provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new _ConditionProviderDescriptor());
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a setting of the test provider.</summary>
	/// <param name="name">Name.</param>
	/// <returns>Returns the setting.</returns>
	private static DbProviderSetting _Setting(string name)
	{
		return DbProviders.Find(_ConditionProviderDescriptor.KEY)!.Settings.First(m => m.Name == name);
	}


	/// <summary>Gets the names of the settings of a provider that apply.</summary>
	/// <param name="p">Provider.</param>
	/// <returns>Returns the names.</returns>
	private static string[] _Applicable(IDbProvider p)
	{
		return p.Descriptor.Settings.Where(m => p.IsApplicable(m)).Select(m => m.Name).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests conditions that compare with one or several values.</summary>
	[Test]
	public void Condition_Equals()
	{
		_ConditionProvider p = new() { Mode = _Mode.FILE };

		Assert.That(_Applicable(p), Does.Contain("FileName").And.Not.Contain("Host").And.Not.Contain("Secure"));

		p.Mode = _Mode.SERVER;
		Assert.That(_Applicable(p), Does.Not.Contain("FileName").And.Contain("Host").And.Contain("Secure"));

		p.Mode = _Mode.CLOUD;
		Assert.That(_Applicable(p), Does.Not.Contain("FileName").And.Contain("Host").And.Contain("Secure"));
	}


	/// <summary>Tests that a condition is only met if the setting it refers to applies itself.</summary>
	[Test]
	public void Condition_Chains()
	{
		_ConditionProvider p = new() { Mode = _Mode.SERVER, Secure = true };

		Assert.That(p.IsApplicable(_Setting("CaFile")), Is.True);

		p.Secure = false;
		Assert.That(p.IsApplicable(_Setting("CaFile")), Is.False, "The switch is off.");

		p.Secure = true;
		p.Mode = _Mode.FILE;
		Assert.That(p.IsApplicable(_Setting("CaFile")), Is.False, "The switch is on, but does not apply itself.");
	}


	/// <summary>Tests the modes EMPTY, NOT_EMPTY and NOT_EQUALS.</summary>
	[Test]
	public void Condition_Modes()
	{
		_ConditionProvider p = new() { DataSource = string.Empty };

		Assert.That(p.IsApplicable(_Setting("Driver")), Is.True);
		Assert.That(p.IsApplicable(_Setting("DataSourceOptions")), Is.False);

		p.DataSource = "   ";
		Assert.That(p.IsApplicable(_Setting("Driver")), Is.True, "Blanks are empty.");

		p.DataSource = "dsn";
		Assert.That(p.IsApplicable(_Setting("Driver")), Is.False);
		Assert.That(p.IsApplicable(_Setting("DataSourceOptions")), Is.True);

		p.Mode = _Mode.FILE;
		Assert.That(p.IsApplicable(_Setting("Region")), Is.False);
		p.Mode = _Mode.SERVER;
		Assert.That(p.IsApplicable(_Setting("Region")), Is.True);
	}


	/// <summary>Tests that strings are compared without regard to case and blanks.</summary>
	[Test]
	public void Condition_StringsIgnoreCase()
	{
		_ConditionProvider p = new() { Mode = _Mode.SERVER, Host = " LOCALHOST " };

		Assert.That(p.IsApplicable(_Setting("Pipe")), Is.True);

		p.Host = "db";
		Assert.That(p.IsApplicable(_Setting("Pipe")), Is.False);
	}


	/// <summary>Tests the evaluation on values that are not set yet, as the connection dialog does.</summary>
	[Test]
	public void Condition_OnValues()
	{
		Dictionary<string, object?> values = new() { ["Mode"] = _Mode.SERVER, ["Secure"] = true };

		Assert.That(_Setting("CaFile").IsApplicable(m => values.GetValueOrDefault(m)), Is.True);

		values["Mode"] = _Mode.FILE;
		Assert.That(_Setting("CaFile").IsApplicable(m => values.GetValueOrDefault(m)), Is.False);
		Assert.That(_Setting("FileName").IsApplicable(m => values.GetValueOrDefault(m)), Is.True);
	}


	/// <summary>Tests the emptiness of values.</summary>
	[Test]
	public void IsEmpty_Values()
	{
		Assert.That(DbSettingConditionAttribute.IsEmpty(null), Is.True);
		Assert.That(DbSettingConditionAttribute.IsEmpty(" "), Is.True);
		Assert.That(DbSettingConditionAttribute.IsEmpty(Array.Empty<string>()), Is.True);
		Assert.That(DbSettingConditionAttribute.IsEmpty(new[] { "", " " }), Is.True);
		Assert.That(DbSettingConditionAttribute.IsEmpty(new[] { "a" }), Is.False);
		Assert.That(DbSettingConditionAttribute.IsEmpty(0), Is.False, "Numbers are never empty.");
		Assert.That(DbSettingConditionAttribute.IsEmpty(false), Is.False, "Booleans are never empty.");
	}


	/// <summary>Tests that a provider can add its own rules.</summary>
	[Test]
	public void IsApplicable_Override()
	{
		_ConditionProvider p = new() { Mode = _Mode.CLOUD, Region = "eu" };

		Assert.That(p.IsApplicable(_Setting("Zone")), Is.True);

		p.Region = string.Empty;
		Assert.That(p.IsApplicable(_Setting("Zone")), Is.False);
	}


	/// <summary>Tests that the enhanced connection string excludes the settings of the connection, but not the others.</summary>
	[Test]
	public void EnhancedConnectionString_ExcludesConnectionSettings()
	{
		_ConditionProvider p = new() { Mode = _Mode.FILE, EnhancedConnectionString = "Data Source=:memory:" };
		string[] names = _Applicable(p);

		Assert.That(names, Is.EquivalentTo(new[] { "Name", "ServerOutput", "EnhancedConnectionString", "SaveSecrets", "HistoryMode" }));
		Assert.That(_Setting("Name").IsConnectionSetting, Is.False);
		Assert.That(_Setting("FileName").IsConnectionSetting, Is.True);
		Assert.That(_Setting("Unmarked").IsConnectionSetting, Is.True, "Settings without attribute belong to the connection.");
	}


	/// <summary>Tests that only required settings that apply are reported.</summary>
	[Test]
	public void ValidateSettings_RequiredOnlyIfApplicable()
	{
		_ConditionProvider p = new() { Name = "x", Mode = _Mode.FILE };

		IReadOnlyList<DbSettingIssue> issues = p.ValidateSettings();
		Assert.That(issues.Select(m => m.Setting), Is.EqualTo(new[] { "FileName" }));
		Assert.That(issues[0].IsError, Is.True);
		Assert.That(issues[0].Message, Is.Not.Empty);

		p.Mode = _Mode.SERVER;
		p.Host = string.Empty;
		Assert.That(p.ValidateSettings().Select(m => m.Setting), Is.EqualTo(new[] { "Host" }));

		p.Host = "db";
		Assert.That(p.ValidateSettings(), Is.Empty);

		p.EnhancedConnectionString = "Data Source=:memory:";
		p.Host = string.Empty;
		Assert.That(p.ValidateSettings(), Is.Empty, "The connection string replaces the settings of the connection.");
	}


	/// <summary>Tests that issues of the provider are added to those of the required settings.</summary>
	[Test]
	public void ValidateSettings_ProviderIssues()
	{
		_ConditionProvider p = new() { Name = "x", Mode = _Mode.CLOUD, Host = "db", Secure = false, Token = "t" };

		IReadOnlyList<DbSettingIssue> issues = p.ValidateSettings();
		Assert.That(issues, Has.Count.EqualTo(1));
		Assert.That(issues[0].Setting, Is.EqualTo("Secure"));
		Assert.That(issues[0].Severity, Is.EqualTo(DbSettingIssueSeverity.WARNING));
		Assert.That(issues[0].ToString(), Does.StartWith("Secure: "));
	}


	/// <summary>Tests that settings that do not apply are not saved, but kept by a clone.</summary>
	[Test]
	public void Save_SkipsSettingsThatDoNotApply()
	{
		_ConditionProvider p = new() { Name = "x", Mode = _Mode.FILE, FileName = "a.db", Host = "db" };
		DdnElement e = Ddn.Create();

		e.Set("Host", "old");
		p.Save(e);
		Assert.That(e["FileName"].Exists, Is.True);
		Assert.That(e["Host"].Exists, Is.False, "Values of an earlier save are removed.");

		_ConditionProvider q = (_ConditionProvider) DbProviders.Load(e);
		Assert.That(q.FileName, Is.EqualTo("a.db"));
		Assert.That(q.Host, Is.EqualTo("localhost"), "The default value.");

		_ConditionProvider c = (_ConditionProvider) p.Clone();
		Assert.That(c.Host, Is.EqualTo("db"));
	}


	/// <summary>Tests that opening fails with the issues when a setting of the connection has an error.</summary>
	[Test]
	public async Task Open_ErrorInConnectionSetting_Throws()
	{
		_ConditionProvider p = new() { Name = "x", Mode = _Mode.FILE };

		DbSettingsException? ex = await Assert.ThrowsAsync<DbSettingsException>(() => p.OpenAsync());
		Assert.That(ex!.Issues.Select(m => m.Setting), Is.EqualTo(new[] { "FileName" }));
		Assert.That(ex.Message, Is.EqualTo(ex.Issues[0].Message));
		Assert.That(p.State, Is.EqualTo(DbProviderState.CLOSED));
		Assert.That(ex, Is.InstanceOf<InvalidOperationException>());
	}


	/// <summary>Tests that errors of settings that do not belong to the connection, errors of secrets and warnings do not prevent
	///          opening.</summary>
	[Test]
	public async Task Open_OtherIssues_Opens()
	{
		await using _ConditionProvider p = new() { Name = string.Empty, Mode = _Mode.CLOUD, Host = "db", Secure = false };

		Assert.That(p.ValidateSettings().Select(m => m.Setting), Is.EquivalentTo(new[] { "Name", "Token", "Secure" }));

		await p.OpenAsync();
		Assert.That(p.State, Is.EqualTo(DbProviderState.OPEN));
	}


	/// <summary>Tests that conditions that refer to an unknown setting are rejected.</summary>
	[Test]
	public void Settings_UnknownReference_Throws()
	{
		Assert.Throws<InvalidOperationException>(() => _ = new _UnknownReferenceOptions().Settings);
	}


	/// <summary>Tests that conditions that form a cycle are rejected.</summary>
	[Test]
	public void Settings_Cycle_Throws()
	{
		Assert.Throws<InvalidOperationException>(() => _ = new _CycleOptions().Settings);
	}


	/// <summary>Tests that options support conditions as well.</summary>
	[Test]
	public void Options_Conditions()
	{
		_ConditionOptions o = new() { Enabled = false };
		DbProviderSetting limit = o.Settings.First(m => m.Name == "Limit");

		Assert.That(limit.Conditions, Has.Count.EqualTo(1));
		Assert.That(limit.IsApplicable(o), Is.False);

		o.Enabled = true;
		Assert.That(limit.IsApplicable(o), Is.True);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [enum] _Mode                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This enumeration defines the modes of the test provider.</summary>
	public enum _Mode: int
	{
		/// <summary>File.</summary>
		FILE = 0,

		/// <summary>Server.</summary>
		SERVER = 1,

		/// <summary>Cloud.</summary>
		CLOUD = 2
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _ConditionProvider                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements a provider with conditional settings on an SQLite database in memory.</summary>
	public sealed class _ConditionProvider: DbProviderBase
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// protected methods                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <inheritdoc/>
		/// <remarks>The zone only applies with a region.</remarks>
		protected override bool _IsApplicable(DbProviderSetting setting)
		{
			if(setting.Name == nameof(Zone)) { return (base._IsApplicable(setting) && (Region.Trim().Length > 0)); }
			return base._IsApplicable(setting);
		}


		/// <inheritdoc/>
		/// <remarks>Warns about an unsecured cloud connection.</remarks>
		protected override void _ValidateSettings(ICollection<DbSettingIssue> issues)
		{
			if((Mode == _Mode.CLOUD) && (!Secure)) { issues.Add(new(nameof(Secure), "Not secure.", DbSettingIssueSeverity.WARNING)); }
		}



		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets or sets the mode.</summary>
		[DbSetting("unittest:setting.mode", "Mode", Order = 100)]
		public _Mode Mode
		{
			get; set;
		} = _Mode.FILE;


		/// <summary>Gets or sets the file name.</summary>
		[DbSetting("unittest:setting.filename", "File", Order = 110, Required = true)]
		[DbSettingCondition(nameof(Mode), _Mode.FILE)]
		public string FileName
		{
			get; set;
		} = string.Empty;


		/// <summary>Gets or sets the host.</summary>
		[DbSetting("unittest:setting.host", "Host", Order = 120, Required = true)]
		[DbSettingCondition(nameof(Mode), _Mode.SERVER, _Mode.CLOUD)]
		public string Host
		{
			get; set;
		} = "localhost";


		/// <summary>Gets or sets the pipe, only for the local host.</summary>
		[DbSetting("unittest:setting.pipe", "Pipe", Order = 125)]
		[DbSettingCondition(nameof(Host), "localhost")]
		public string Pipe
		{
			get; set;
		} = string.Empty;


		/// <summary>Gets or sets if the connection is secured.</summary>
		[DbSetting("unittest:setting.secure", "Secure", Order = 130)]
		[DbSettingCondition(nameof(Mode), _Mode.SERVER, _Mode.CLOUD)]
		public bool Secure
		{
			get; set;
		}


		/// <summary>Gets or sets the certificate authority file.</summary>
		[DbSetting("unittest:setting.cafile", "CA file", Order = 140)]
		[DbSettingCondition(nameof(Secure), true)]
		public string CaFile
		{
			get; set;
		} = string.Empty;


		/// <summary>Gets or sets the region, not for files.</summary>
		[DbSetting("unittest:setting.region", "Region", Order = 150)]
		[DbSettingCondition(nameof(Mode), _Mode.FILE, Mode = DbSettingConditionMode.NOT_EQUALS)]
		public string Region
		{
			get; set;
		} = string.Empty;


		/// <summary>Gets or sets the zone.</summary>
		[DbSetting("unittest:setting.zone", "Zone", Order = 155)]
		[DbSettingCondition(nameof(Mode), _Mode.CLOUD)]
		public string Zone
		{
			get; set;
		} = string.Empty;


		/// <summary>Gets or sets the token, a secret that is required in the cloud.</summary>
		[DbSecret]
		[DbSetting("unittest:setting.token", "Token", Order = 157, Required = true)]
		[DbSettingCondition(nameof(Mode), _Mode.CLOUD)]
		public string Token
		{
			get; set;
		} = string.Empty;


		/// <summary>Gets or sets the data source.</summary>
		[DbSetting("unittest:setting.datasource", "Data source", Order = 160)]
		public string DataSource
		{
			get; set;
		} = string.Empty;


		/// <summary>Gets or sets the driver, only without data source.</summary>
		[DbSetting("unittest:setting.driver", "Driver", Order = 170)]
		[DbSettingCondition(nameof(DataSource), Mode = DbSettingConditionMode.EMPTY)]
		public string Driver
		{
			get; set;
		} = string.Empty;


		/// <summary>Gets or sets options of the data source.</summary>
		[DbSetting("unittest:setting.datasourceoptions", "Data source options", Order = 180)]
		[DbSettingCondition(nameof(DataSource), Mode = DbSettingConditionMode.NOT_EMPTY)]
		public string[] DataSourceOptions
		{
			get; set;
		} = [];


		/// <summary>Gets or sets if the output of the server is shown.</summary>
		[DbSetting("unittest:setting.serveroutput", "Server output", Order = 800, Connection = false)]
		public bool ServerOutput
		{
			get; set;
		}


		/// <summary>Gets or sets a setting without attribute.</summary>
		public string Unmarked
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
	// [class] _ConditionProviderDescriptor                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements the descriptor of <see cref="_ConditionProvider"/>.</summary>
	[DbProvider(KEY, "Condition test")]
	public sealed class _ConditionProviderDescriptor: DbProviderDescriptor<_ConditionProvider>
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public constants                                                                                             //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Provider key.</summary>
		public const string KEY = "unittest.conditions";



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
	// [class] _ConditionOptions                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements options with a condition.</summary>
	private sealed class _ConditionOptions: DbOptions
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


		/// <summary>Gets or sets the limit.</summary>
		[DbSetting("unittest:option.limit", "Limit", Order = 110)]
		[DbSettingCondition(nameof(Enabled), true)]
		public int Limit
		{
			get; set;
		} = 10;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _UnknownReferenceOptions                                                                                 //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements options with a condition that refers to an unknown setting.</summary>
	private sealed class _UnknownReferenceOptions: DbOptions
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets or sets a value.</summary>
		[DbSettingCondition("Missing", true)]
		public int Value
		{
			get; set;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _CycleOptions                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>This class implements options whose conditions form a cycle.</summary>
	private sealed class _CycleOptions: DbOptions
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// public properties                                                                                            //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////

		/// <summary>Gets or sets the first value.</summary>
		[DbSettingCondition(nameof(B), true)]
		public bool A
		{
			get; set;
		}


		/// <summary>Gets or sets the second value.</summary>
		[DbSettingCondition(nameof(A), true)]
		public bool B
		{
			get; set;
		}
	}
}
