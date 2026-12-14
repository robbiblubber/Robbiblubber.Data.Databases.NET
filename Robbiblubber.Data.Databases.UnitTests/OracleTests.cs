namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.Databases.Odbc;
using Robbiblubber.Data.Databases.Oracle;



/// <summary>This class tests the Oracle provider, its language and its interpreter.</summary>
/// <remarks><para>The tests that need a database run only if the environment variable <c>RQOON_TEST_ORACLE</c> holds an ODP.NET
///          connection string, for example <c>Data Source=//localhost:1521/FREEPDB1;User Id=rqoon;Password=…</c>; otherwise
///          they are ignored. The user needs the rights to create tables, procedures, packages and triggers
///          (<c>CREATE TABLE</c>, <c>CREATE PROCEDURE</c>, <c>CREATE TRIGGER</c> and a quota). Each test works with objects
///          of its own, which are dropped afterwards.</para>
///          <para>The tests of the activity need a second user who may read <c>V$SESSION</c> and use <c>ALTER SYSTEM</c>
///          (<c>RQOON_TEST_ORACLE_ADMIN</c>), the tests of switching containers a common user with <c>SET CONTAINER</c> on the
///          root (<c>RQOON_TEST_ORACLE_CDB</c>); without them, these tests are ignored.</para>
///          <para>The tests of users, roles, profiles and tablespaces (OR5) use the same administrator. It needs
///          <c>SELECT ANY DICTIONARY</c> or <c>SELECT_CATALOG_ROLE</c>, <c>CREATE USER</c>, <c>ALTER USER</c>, <c>DROP USER</c>,
///          <c>CREATE ROLE</c>, <c>ALTER ANY ROLE</c>, <c>DROP ANY ROLE</c>, <c>GRANT ANY ROLE</c>, <c>GRANT ANY PRIVILEGE</c>,
///          <c>GRANT ANY OBJECT PRIVILEGE</c>, <c>CREATE PROFILE</c>, <c>ALTER PROFILE</c>, <c>DROP PROFILE</c>,
///          <c>CREATE TABLESPACE</c>, <c>ALTER TABLESPACE</c>, <c>DROP TABLESPACE</c>, <c>UNLIMITED TABLESPACE</c> and
///          <c>ALTER DATABASE</c> (to resize data files); the editor tests also need <c>CREATE ANY TABLE</c> and
///          <c>CREATE ANY SEQUENCE</c>.</para>
///          <para>The fixture runs twice: with ODP.NET, and as guest of an ODBC connection (OR7) with the connection strings of
///          the Oracle ODBC driver in <c>RQOON_TEST_ODBC_ORACLE</c> and <c>RQOON_TEST_ODBC_ORACLE_ADMIN</c>, for example
///          <c>Driver={Oracle 23 ODBC driver};DBQ=//localhost:1521/FREEPDB1;UID=rqoon;PWD=…</c>. Tests of what only ODP.NET
///          offers are ignored as guest.</para></remarks>
[TestFixture(false)]
[TestFixture(true)]
[NonParallelizable]
public class OracleTests(bool odbc)
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test database.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_ORACLE";

	/// <summary>Name of the environment variable with the connection string of a user who may read <c>V$SESSION</c> and use
	///          <c>ALTER SYSTEM</c>, in the database of <see cref="_ENVIRONMENT_VARIABLE"/>.</summary>
	private const string _ADMIN_VARIABLE = "RQOON_TEST_ORACLE_ADMIN";

	/// <summary>Name of the environment variable with the connection string of a common user with <c>SET CONTAINER</c> on the
	///          root of the container database.</summary>
	private const string _CDB_VARIABLE = "RQOON_TEST_ORACLE_CDB";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider, NULL if the test needs none; as guest, the guest of <see cref="_Host"/>.</summary>
	private OracleProvider? _Provider = null;

	/// <summary>ODBC host of the provider, NULL if the provider works on its own.</summary>
	private OdbcProvider? _Host = null;

	/// <summary>Determines if the provider works as guest of an ODBC connection.</summary>
	private readonly bool _Odbc = odbc;

	/// <summary>Prefix of the names of the objects of the test.</summary>
	private string _Prefix = string.Empty;

	/// <summary>Objects to drop after the test, as <c>DROP</c> statements.</summary>
	private readonly List<string> _Drops = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script and collects its results.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="script">Script.</param>
	/// <param name="stopOnError">Determines if the script stops at the first error.</param>
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _RunAsync(ISqlInterpreter interpreter, string script, bool stopOnError = true)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(interpreter.ExecuteAsync(script, new SqlExecutionOptions() { StopOnError = stopOnError }));
		return rval;
	}


	/// <summary>Executes a script and fails on errors.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="script">Script.</param>
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _ExecuteAsync(ISqlInterpreter interpreter, string script)
	{
		SqlRun rval = await _RunAsync(interpreter, script);
		Assert.That(rval.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		return rval;
	}


	/// <summary>Gets the rows of the results of a run.</summary>
	/// <param name="run">Run.</param>
	/// <returns>Returns the rows of all results.</returns>
	private static List<object?[]> _Rows(SqlRun run)
	{
		return run.Tables.SelectMany(m => m.Rows).ToList();
	}


	/// <summary>Gets the statements of a script.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns the statements.</returns>
	private static List<SqlStatement> _Split(string script)
	{
		return OracleLanguage.Instance.Split(script).ToList();
	}


	/// <summary>Gets a child of a catalog item by its name.</summary>
	/// <param name="item">Item.</param>
	/// <param name="name">Name or display name of the child.</param>
	/// <returns>Returns the child.</returns>
	private static async Task<ICatalogItem> _ChildAsync(ICatalogItem item, string name)
	{
		IReadOnlyList<ICatalogItem> children = await item.GetChildrenAsync();
		ICatalogItem? rval = children.FirstOrDefault(m => (m.Name == name) || (m.DisplayName == name));
		Assert.That(rval, Is.Not.Null, name + " is not a child of " + item.DisplayName + ": " + string.Join(", ", children.Select(m => m.DisplayName)));
		return rval!;
	}


	/// <summary>Gets the display names of the children of a folder of a catalog item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="folder">Display name of the folder.</param>
	/// <returns>Returns the names.</returns>
	private static async Task<string[]> _NamesAsync(ICatalogItem item, string folder)
	{
		return (await (await _ChildAsync(item, folder)).GetChildrenAsync()).Select(m => m.DisplayName).ToArray();
	}


	/// <summary>Applies the changes of an edited result and fails on errors.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="changes">Changes.</param>
	/// <returns>Returns the script of the changes.</returns>
	private static async Task<string> _ApplyAsync(ISqlInterpreter interpreter, SqlTableChanges changes)
	{
		string rval = changes.GetScript(interpreter.Language);
		SqlRun run = new(rval);
		await run.CollectAsync(interpreter.ApplyChangesAsync(changes));
		Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty, rval);
		return rval;
	}


	/// <summary>Analyzes a text in Oracle with the cursor marked by a pipe character.</summary>
	/// <param name="text">Text with a pipe character at the cursor.</param>
	/// <returns>Returns the context.</returns>
	private static SqlCompletionContext _Analyze(string text)
	{
		int pos = text.IndexOf('|');
		return SqlCompletionAnalyzer.Analyze(OracleLanguage.Instance, text.Remove(pos, 1), pos);
	}


	/// <summary>Reads the session user of a provider.</summary>
	/// <param name="provider">Provider.</param>
	/// <returns>Returns the user.</returns>
	private static async Task<string> _SessionUserAsync(OracleProvider provider)
	{
		await using System.Data.Common.DbConnection connection = await provider.OpenConnectionAsync();
		await using System.Data.Common.DbCommand cmd = connection.CreateCommand();
		cmd.CommandText = "SELECT USER FROM dual";
		return (string) (await cmd.ExecuteScalarAsync())!;
	}

	/// <summary>Gets the names of the tables in scope.</summary>
	/// <param name="context">Context.</param>
	/// <returns>Returns the reference names.</returns>
	private static string[] _Tables(SqlCompletionContext context)
	{
		return context.Tables.Select(m => m.ReferenceName).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test database, or ignores the test if no database is configured.</summary>
	/// <returns>Returns the provider.</returns>
	private async Task<OracleProvider> _OpenAsync()
	{
		string? cs = Environment.GetEnvironmentVariable(_Variable(_ENVIRONMENT_VARIABLE));
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _Variable(_ENVIRONMENT_VARIABLE) + " to the connection string of a test database."); }

		await _ConnectAsync(cs!);
		_Prefix = "RQ_" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
		return _Provider!;
	}


	/// <summary>Opens a provider for the administrator of the test database (<c>RQOON_TEST_ORACLE_ADMIN</c>), or ignores the test if
	///          none is configured.</summary>
	/// <returns>Returns the provider; the objects in <see cref="_Drops"/> are dropped with it.</returns>
	private async Task<OracleProvider> _OpenAdminAsync()
	{
		string? cs = Environment.GetEnvironmentVariable(_Variable(_ADMIN_VARIABLE));
		if(string.IsNullOrWhiteSpace(cs))
		{
			Assert.Ignore("Set " + _Variable(_ADMIN_VARIABLE) + " to the connection string of a user with CREATE USER, CREATE ROLE, CREATE PROFILE, CREATE TABLESPACE and SELECT ANY DICTIONARY.");
		}

		await _ConnectAsync(cs!);
		_Prefix = "RQ_" + Guid.NewGuid().ToString("N")[..10].ToUpperInvariant();
		return _Provider!;
	}


	/// <summary>Gets the name of an environment variable of the fixture: as guest, the variable of the ODBC connection.</summary>
	/// <param name="name">Name of the variable for ODP.NET.</param>
	/// <returns>Returns the name.</returns>
	private string _Variable(string name)
	{
		return (_Odbc ? name.Replace("RQOON_TEST_ORACLE", "RQOON_TEST_ODBC_ORACLE", StringComparison.Ordinal) : name);
	}


	/// <summary>Opens the provider of the test, as guest of an ODBC connection if the fixture is the ODBC fixture.</summary>
	/// <param name="cs">Connection string.</param>
	/// <returns>Returns a task.</returns>
	private async Task _ConnectAsync(string cs)
	{
		if(!_Odbc)
		{
			_Provider = new() { EnhancedConnectionString = cs };
			await _Provider.OpenAsync();
			return;
		}

		_Host = new() { EnhancedConnectionString = cs };
		await _Host.OpenAsync();
		_Provider = (_Host.Guest as OracleProvider);
		if(_Provider is null) { Assert.Fail("The ODBC connection is no Oracle connection (" + _Host.DbmsName + ")."); }
	}


	/// <summary>Ignores the test as guest of an ODBC connection.</summary>
	/// <param name="reason">What only ODP.NET offers.</param>
	private void _RequireOdp(string reason)
	{
		if(_Odbc) { Assert.Ignore("Only with ODP.NET: " + reason); }
	}


	/// <summary>Executes statements on the catalog connection.</summary>
	/// <param name="provider">Provider.</param>
	/// <param name="statements">Statements.</param>
	/// <returns>Returns a task.</returns>
	private static Task _ApplyAsync(OracleProvider provider, IReadOnlyList<string> statements)
	{
		return ((CatalogBase) provider.Catalog).ExecuteScriptAsync(statements);
	}


	/// <summary>Creates the objects of the export tests: two tables with an identity column, a foreign key, an index, a trigger,
	///          comments and values of many types, a view, a sequence, a package and a function.</summary>
	/// <param name="ip">Interpreter.</param>
	/// <returns>Returns the names: departments, employees, view, sequence, package, function.</returns>
	private async Task<string[]> _CreateExportObjectsAsync(ISqlInterpreter ip)
	{
		string d = _Prefix + "_D", e = _Prefix + "_E", v = _Prefix + "_V", s = _Prefix + "_S", k = _Prefix + "_K", f = _Prefix + "_F";
		_Drops.AddRange(["DROP VIEW " + v, "DROP PACKAGE " + k, "DROP FUNCTION " + f, "DROP SEQUENCE " + s, "DROP TABLE " + e + " CASCADE CONSTRAINTS PURGE",
						 "DROP TABLE " + d + " CASCADE CONSTRAINTS PURGE"]);

		await _ExecuteAsync(ip, "CREATE TABLE " + d + " (id NUMBER GENERATED ALWAYS AS IDENTITY PRIMARY KEY, name VARCHAR2(50) NOT NULL UNIQUE, note CLOB);\n" +
								"CREATE TABLE " + e + " (id NUMBER(10) PRIMARY KEY, dept_id NUMBER REFERENCES " + d + " (id), ts TIMESTAMP(6), tz TIMESTAMP WITH TIME ZONE, " +
								"iv INTERVAL DAY TO SECOND, ym INTERVAL YEAR TO MONTH, b BLOB, r RAW(10), f BINARY_DOUBLE, nv NVARCHAR2(20), dt DATE, s VARCHAR2(20), " +
								"total NUMBER GENERATED ALWAYS AS (id * 2) VIRTUAL);\n" +
								"CREATE INDEX " + e + "_I ON " + e + " (ts, s);\n" +
								"COMMENT ON TABLE " + d + " IS 'Departments';\n" +
								"COMMENT ON COLUMN " + e + ".s IS 'It''s upper';\n" +
								"CREATE SEQUENCE " + s + ";\n" +
								"CREATE VIEW " + v + " AS SELECT e.id, d.name FROM " + e + " e JOIN " + d + " d ON d.id = e.dept_id;\n" +
								"CREATE FUNCTION " + f + " (a NUMBER) RETURN NUMBER IS BEGIN RETURN a * 2; END;\n/\n" +
								"CREATE PACKAGE " + k + " AS FUNCTION twice (a NUMBER) RETURN NUMBER; END;\n/\n" +
								"CREATE PACKAGE BODY " + k + " AS FUNCTION twice (a NUMBER) RETURN NUMBER IS BEGIN RETURN " + f + "(a); END; END;\n/\n" +
								"CREATE TRIGGER " + e + "_T BEFORE INSERT OR UPDATE ON " + e + " FOR EACH ROW BEGIN :new.s := UPPER(:new.s); END;\n/\n" +
								"INSERT INTO " + d + " (name, note) VALUES ('R&D ''x''', RPAD('n', 5000, 'ote'));\n" +
								"INSERT INTO " + d + " (name, note) VALUES ('Sales', NULL);\n" +
								"INSERT INTO " + e + " (id, dept_id, ts, tz, iv, ym, b, r, f, nv, dt, s) VALUES (1, 1, TIMESTAMP '2024-01-02 03:04:05.123456', " +
								"TIMESTAMP '2024-01-02 03:04:05.5 +02:00', INTERVAL '1 05:00:00.5' DAY TO SECOND, INTERVAL '1-2' YEAR TO MONTH, " +
								"TO_BLOB(HEXTORAW(RPAD('AB', 6000, '01'))), HEXTORAW('00FF'), BINARY_DOUBLE_NAN, N'Ä€', DATE '2024-02-29', 'first');\n" +
								"INSERT INTO " + e + " (id, dept_id, f, s) VALUES (2, 2, BINARY_DOUBLE_INFINITY, 'line1' || CHR(10) || 'line2');\n" +
								"INSERT INTO " + e + " (id, dept_id, f) VALUES (3, NULL, -1.5e300d);\n" +
								"DECLARE x BLOB; BEGIN SELECT b INTO x FROM " + e + " WHERE id = 1 FOR UPDATE; FOR i IN 1 .. 2 LOOP DBMS_LOB.APPEND(x, TO_BLOB(HEXTORAW(RPAD('CD', 4000, '02')))); END LOOP; END;\n/\n" +
								"UPDATE " + d + " SET note = note || note WHERE id = 1;\n" +
								"SELECT " + s + ".NEXTVAL FROM DUAL CONNECT BY LEVEL <= 5");
		return [d, e, v, s, k, f];
	}


	/// <summary>Reads the rows of the export test tables.</summary>
	/// <param name="ip">Interpreter.</param>
	/// <param name="names">Names of the objects.</param>
	/// <returns>Returns the rows.</returns>
	private static async Task<List<object?[]>> _ReadExportRowsAsync(ISqlInterpreter ip, string[] names)
	{
		return _Rows(await _ExecuteAsync(ip, "SELECT d.id, d.name, DBMS_LOB.GETLENGTH(d.note), DBMS_LOB.SUBSTR(d.note, 20, 3990) FROM " + names[0] + " d ORDER BY d.id;\n" +
											 "SELECT id, dept_id, TO_CHAR(ts, 'YYYY-MM-DD HH24:MI:SS.FF6'), TO_CHAR(tz, 'YYYY-MM-DD HH24:MI:SS.FF3 TZH:TZM'), TO_CHAR(iv), " +
											 "TO_CHAR(ym), DBMS_LOB.GETLENGTH(b), RAWTOHEX(DBMS_LOB.SUBSTR(b, 8, 1996)), RAWTOHEX(r), TO_CHAR(f), nv, " +
											 "TO_CHAR(dt, 'YYYY-MM-DD'), s, total FROM " + names[1] + " ORDER BY id;\n" +
											 "SELECT " + names[4] + ".twice(21) FROM DUAL"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		DbProviders.Register(new OracleProviderDescriptor());
		DbProviders.Register(new OdbcProviderDescriptor());
		DbRecognizers.Register(new OracleRecognizer());
	}


	/// <summary>Drops the objects of the test and closes the provider.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		try
		{
			if((_Provider is not null) && (_Provider.State == DbProviderState.OPEN))
			{
				if(_Provider.Transaction is not null) { await _Provider.RollbackAsync(); }
				foreach(string i in _Drops) { await _RunAsync(_Provider.CreateInterpreter(), i, false); }
			}
			if(_Host is not null) { await _Host.DisposeAsync(); }
			else if(_Provider is not null) { await _Provider.DisposeAsync(); }
		}
		finally
		{
			_Provider = null;
			_Host = null;
			_Drops.Clear();
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: provider                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that the provider is discovered with its settings.</summary>
	[Test]
	public void Discover_FindsOracle()
	{
		Assert.That(DbProviders.Discover(typeof(OracleProvider).Assembly), Has.Some.InstanceOf<OracleProviderDescriptor>());
		Assert.That(DbProviders.Find("oracle")!.Language, Is.SameAs(OracleLanguage.Instance));
		Assert.That(DbProviders.Find("oracle")!.Settings.Select(m => m.Name), Does.Contain("ServiceName").And.Contain("TnsAlias").And.Contain("ConnectDescriptor")
																			   .And.Contain("Privilege").And.Contain("WalletLocation"));
	}


	/// <summary>Tests the data sources of the connection types.</summary>
	[Test]
	public void ConnectionString_DataSource()
	{
		OracleProvider p = new() { Host = "db", Port = 1522, ServiceName = "ORCLPDB1", Username = "hr", Password = "x;y" };
		Assert.That(p.ConnectionString, Does.Contain("//db:1522/ORCLPDB1"));
		Assert.That(p.ConnectionString, Does.Contain("hr"));
		Assert.That(p.ConnectionString, Does.Contain("Pooling=False").IgnoreCase);
		Assert.That(p.ConnectionString, Does.Not.Contain("DBA Privilege").IgnoreCase);

		p.Host = "::1";
		Assert.That(p.ConnectionString, Does.Contain("//[::1]:1522/ORCLPDB1"));

		p.ConnectionType = OracleConnectionType.TNS_ALIAS;
		p.TnsAlias = "SALES";
		Assert.That(p.ConnectionString, Does.Contain("Data Source=SALES").IgnoreCase);

		p.ConnectionType = OracleConnectionType.DESCRIPTOR;
		p.ConnectDescriptor = "(DESCRIPTION=\r\n  (ADDRESS=(PROTOCOL=TCP)(HOST=db)(PORT=1521))\r\n  (CONNECT_DATA=(SID=ORCL)))";
		Assert.That(p.ConnectionString, Does.Contain("(DESCRIPTION= (ADDRESS=(PROTOCOL=TCP)(HOST=db)(PORT=1521)) (CONNECT_DATA=(SID=ORCL)))"));

		p.Privilege = OraclePrivilege.SYSDBA;
		Assert.That(p.ConnectionString, Does.Contain("SYSDBA"));
	}


	/// <summary>Tests reading the aliases of <c>tnsnames.ora</c>.</summary>
	[Test]
	public void TnsNames_Aliases()
	{
		string text = "# comment\nSALES =\n  (DESCRIPTION = (ADDRESS = (PROTOCOL = TCP)(HOST = db)(PORT = 1521))\n    (CONNECT_DATA = (SERVICE_NAME = sales)))\n" +
					  "hr.example.com, HR2 = (DESCRIPTION = (ADDRESS = (HOST = x)))\n  NOTANALIAS = (x)\n";
		Assert.That(OracleProvider._ParseTnsNames(text), Is.EqualTo(new[] { "HR2", "hr.example.com", "SALES" }).AsCollection.IgnoreCase.Or.EquivalentTo(new[] { "SALES", "hr.example.com", "HR2" }));
	}


	/// <summary>Tests the recognition of versions and sign-in errors.</summary>
	[Test]
	public void Recognizer_Product()
	{
		Assert.That(OracleRecognizer.GetProduct("23.26.4.0.0"), Is.EqualTo("Oracle 23.26.4"));
		Assert.That(OracleRecognizer.GetProduct("19.24.0.0.0"), Is.EqualTo("Oracle 19.24"));
		Assert.That(OracleRecognizer.GetProduct("18.3.0.0.0"), Is.Null);
		Assert.That(OracleRecognizer.GetProduct("x"), Is.Null);
		Assert.That(OracleRecognizer.GetProduct(null), Is.Null);

		Assert.That(new OracleRecognizer().IsAuthenticationError(new Exception("ORA-01017: invalid credential or not authorized; logon denied")), Is.True);
		Assert.That(new OracleRecognizer().IsAuthenticationError(new Exception("x", new Exception("[Oracle][ODBC][Ora]ORA-01005: null password given"))), Is.True);
		Assert.That(new OracleRecognizer().IsAuthenticationError(new Exception("ORA-12541: Cannot connect. No listener")), Is.False);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: language                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that SQL statements end with <c>;</c> or a <c>/</c> line and PL/SQL units only with a <c>/</c> line.</summary>
	[Test]
	public void Split_StatementsAndBlocks()
	{
		List<SqlStatement> s = _Split("SELECT 1 FROM dual;\nSELECT 2 FROM dual\n/\nBEGIN\n  NULL;\n  x := 1;\nEND;\n/\n" +
									  "CREATE OR REPLACE PROCEDURE p AS\nBEGIN\n  NULL;\nEND;\n/\nDECLARE\n  n NUMBER;\nBEGIN\n  n := 1;\nEND;");

		Assert.That(s.Select(m => m.Text), Is.EqualTo(new[] { "SELECT 1 FROM dual", "SELECT 2 FROM dual", "BEGIN\n  NULL;\n  x := 1;\nEND;",
															  "CREATE OR REPLACE PROCEDURE p AS\nBEGIN\n  NULL;\nEND;", "DECLARE\n  n NUMBER;\nBEGIN\n  n := 1;\nEND;" }));
		Assert.That(s.Select(m => m.Kind), Is.EqualTo(new[] { SqlStatementKind.QUERY, SqlStatementKind.QUERY, SqlStatementKind.OTHER, SqlStatementKind.DDL, SqlStatementKind.OTHER }));
	}


	/// <summary>Tests alternative quotes, national strings and names with <c>#</c> and <c>$</c>.</summary>
	[Test]
	public void Split_Quotes()
	{
		List<SqlStatement> s = _Split("SELECT q'[a;b']' x, nq'{;}' y, N'ü;' z, emp#no, v$session FROM dual; SELECT 2 FROM dual;");

		Assert.That(s, Has.Count.EqualTo(2));
		Assert.That(s[0].Text, Is.EqualTo("SELECT q'[a;b']' x, nq'{;}' y, N'ü;' z, emp#no, v$session FROM dual"));
	}


	/// <summary>Tests that SQL*Plus commands end at the end of their line and SQL statements with the same words are kept.</summary>
	[Test]
	public void Split_SqlPlusCommands()
	{
		List<SqlStatement> s = _Split("SET SERVEROUTPUT ON\nEXEC p(1, -\n  2)\nSET TRANSACTION READ ONLY;\nDESC emp\nEXECUTE IMMEDIATE 'x';\n" +
									  "SELECT 1 FROM dual CONNECT BY LEVEL < 3;\n@script.sql\n/set n = 1\nSELECT :n FROM dual;");

		Assert.That(s.Select(m => (m.Verb, m.Kind)), Is.EqualTo(new[]
		{
			(OracleLanguage.SQLPLUS_VERB, SqlStatementKind.OTHER), (OracleLanguage.SQLPLUS_VERB, SqlStatementKind.OTHER), ("SET", SqlStatementKind.TRANSACTION),
			(OracleLanguage.SQLPLUS_VERB, SqlStatementKind.OTHER), ("EXECUTE", SqlStatementKind.OTHER), ("SELECT", SqlStatementKind.QUERY),
			(OracleLanguage.SQLPLUS_VERB, SqlStatementKind.OTHER), ("set", SqlStatementKind.CLIENT_COMMAND), ("SELECT", SqlStatementKind.QUERY)
		}));
		Assert.That(OracleLanguage._ParseSqlPlusCommand(s[1].Text), Is.EqualTo(("EXEC", "p(1, 2)")));
		Assert.That(OracleLanguage._ParseSqlPlusCommand(s[6].Text), Is.EqualTo(("@", "script.sql")));
	}


	/// <summary>Tests that <c>:NEW</c> and <c>:OLD</c> in triggers are no bind variables, but those of blocks are.</summary>
	[Test]
	public void BindReferences_Triggers()
	{
		Assert.That(OracleLanguage.Instance.GetBindReferences("CREATE TRIGGER t BEFORE INSERT ON x FOR EACH ROW BEGIN :NEW.a := 1; END;", ":"), Is.Empty);
		Assert.That(OracleLanguage.Instance.GetBindReferences("BEGIN :a := 1; END;", ":").Select(m => m.Name), Is.EqualTo(new[] { "a" }));
		Assert.That(OracleLanguage.Instance.GetBindReferences("SELECT ':a', \":b\" FROM dual -- :c", ":"), Is.Empty);
	}


	/// <summary>Tests the objects whose compilation errors are read.</summary>
	[Test]
	public void CompiledObject_Statements()
	{
		string text = "CREATE OR REPLACE EDITIONABLE PACKAGE BODY hr.\"Pkg\" AS\nEND;";
		_CompiledObject? o = OracleLanguage.Instance._GetCompiledObject(text);
		Assert.That(o, Is.Not.Null);
		Assert.That(o!.Types, Is.EqualTo(new[] { "PACKAGE BODY" }));
		Assert.That((o.Owner, o.Name, o.Offset), Is.EqualTo(("HR", "Pkg", text.IndexOf("PACKAGE"))));

		text = "CREATE TRIGGER t BEFORE INSERT ON x FOR EACH ROW\nDECLARE\n  n NUMBER;\nBEGIN\n  NULL;\nEND;";
		Assert.That(OracleLanguage.Instance._GetCompiledObject(text)!.Offset, Is.EqualTo(text.IndexOf("DECLARE")));

		Assert.That(OracleLanguage.Instance._GetCompiledObject("ALTER PACKAGE p COMPILE")!.Types, Is.EqualTo(new[] { "PACKAGE", "PACKAGE BODY" }));
		Assert.That(OracleLanguage.Instance._GetCompiledObject("ALTER PACKAGE p COMPILE BODY")!.Types, Is.EqualTo(new[] { "PACKAGE BODY" }));
		Assert.That(OracleLanguage.Instance._GetCompiledObject("CREATE FORCE VIEW v AS SELECT 1 x FROM dual")!.Offset, Is.Null);
		Assert.That(OracleLanguage.Instance._GetCompiledObject("CREATE TABLE t (a NUMBER)"), Is.Null);
		Assert.That(OracleLanguage.Instance._GetCompiledObject("ALTER TABLE t ADD b NUMBER"), Is.Null);
	}


	/// <summary>Tests the names of the data dictionary.</summary>
	[Test]
	public void Names_Stored()
	{
		Assert.That(OracleLanguage.Instance._SplitName("emp"), Is.EqualTo(((string?) null, "EMP")));
		Assert.That(OracleLanguage.Instance._SplitName("hr.\"Emp\"\"x\""), Is.EqualTo(((string?) "HR", "Emp\"x")));
		Assert.That(OracleLanguage.Instance._SplitName("a b"), Is.Null);
		Assert.That(OracleLanguage.Instance.QuoteIdentifier("EMP"), Is.EqualTo("EMP"));
		Assert.That(OracleLanguage.Instance.QuoteIdentifier("emp"), Is.EqualTo("\"emp\""));
		Assert.That(OracleLanguage.Instance.QuoteIdentifier("SELECT"), Is.EqualTo("\"SELECT\""));
	}


	/// <summary>Tests the literals of values.</summary>
	[Test]
	public void FormatLiteral_Values()
	{
		Assert.That(OracleLanguage.Instance.FormatLiteral("it's"), Is.EqualTo("'it''s'"));
		Assert.That(OracleLanguage.Instance.FormatLiteral("Ω"), Is.EqualTo("N'Ω'"));
		Assert.That(OracleLanguage.Instance.FormatLiteral(new byte[] { 0xAB, 0x01 }), Is.EqualTo("HEXTORAW('AB01')"));
		Assert.That(OracleLanguage.Instance.FormatLiteral(new DateTime(2026, 11, 19)), Does.StartWith("DATE '2026-11-19'").Or.StartWith("TIMESTAMP '2026-11-19"));
	}


	/// <summary>Tests the signatures of the built-in functions.</summary>
	[Test]
	public void Signatures_Oracle()
	{
		Assert.That(OracleLanguage.Instance.GetSignatures("to_char"), Has.Count.EqualTo(3));
		Assert.That(OracleLanguage.Instance.GetSignatures("nvl2"), Has.Count.EqualTo(1));
		Assert.That(OracleLanguage.Instance.Functions.Contains("LISTAGG") && OracleLanguage.Instance.Functions.Contains("SYS_CONTEXT"), Is.True);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: positions                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the mapping of lines and columns to positions.</summary>
	[Test]
	public void Positions_LinesAndBytes()
	{
		string text = "CREATE PROCEDURE p AS\nBEGIN\n  x := 1;\nEND;";
		Assert.That(OracleInterpreter._GetPosition(text, text.IndexOf("PROCEDURE"), 3, 3), Is.EqualTo(text.IndexOf("x :=")));
		Assert.That(OracleInterpreter._GetPosition(text, 7, 1, 11), Is.EqualTo(text.IndexOf("p AS")));
		Assert.That(OracleInterpreter._GetPosition(text, 0, 9, 1), Is.Null);

		Assert.That(OracleInterpreter._GetCharPosition("SELECT 'ü' x FROM y", 13), Is.EqualTo(12));
		Assert.That(OracleInterpreter._GetPlSqlPosition(new Exception("ORA-06550: line 2, column 3:\nPLS-00201: identifier 'X' must be declared"), "BEGIN\n  x;\nEND;"), Is.EqualTo(8));
		Assert.That(OracleInterpreter._GetPlSqlPosition(new Exception("ORA-06550: Zeile 2, Spalte 3:\nPLS-00201: Bezeichner 'X' muss deklariert werden"), "BEGIN\n  x;\nEND;"),
					Is.EqualTo(8));
		Assert.That(OracleInterpreter._GetPlSqlPosition(new Exception("ORA-06550: Ligne 2, colonne 3 :"), "BEGIN\n  x;\nEND;"), Is.EqualTo(8));
		Assert.That(OracleInterpreter._GetPlSqlPosition(new Exception("ORA-00942: table or view does not exist"), "x"), Is.Null);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: database                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that values without a fitting .NET type are read as text.</summary>
	[Test]
	public async Task Types_ReadAsText()
	{
		_RequireOdp("the Oracle ODBC driver reads the values.");
		ISqlInterpreter it = (await _OpenAsync()).CreateInterpreter();
		SqlRun run = await _ExecuteAsync(it, "SELECT 12345678901234567890123456789012345678 n, 5 i, INTERVAL '1-2' YEAR TO MONTH ym, " +
											 "INTERVAL '1 02:03:04' DAY TO SECOND ds, TO_CLOB('c') c, SYSTIMESTAMP tz FROM dual");

		SqlTable rs = run.Tables.Single();
		Assert.That(rs.Columns.Select(m => m.DataTypeName), Is.EqualTo(new[] { "NUMBER", "NUMBER", "INTERVAL YEAR TO MONTH", "INTERVAL DAY TO SECOND", "CLOB", "TIMESTAMP WITH TIME ZONE" }));

		object?[] row = _Rows(run).Single();
		Assert.That(row[0], Is.EqualTo("12345678901234567890123456789012345678"));
		Assert.That(row[1], Is.EqualTo(5m));
		Assert.That(row[2], Is.EqualTo("+01-02"));
		Assert.That(row[3], Is.EqualTo(new TimeSpan(1, 2, 3, 4)));
		Assert.That(row[4], Is.EqualTo("c"));
		Assert.That(row[5], Is.InstanceOf<DateTimeOffset>());
	}


	/// <summary>Tests the values that the Oracle ODBC driver reads: <c>NUMBER</c> without precision as floating-point number,
	///          <c>NUMBER</c> with precision as decimal, time stamps with time zone without offset; intervals fail.</summary>
	[Test]
	public async Task Types_OdbcDriver()
	{
		if(!_Odbc) { Assert.Ignore("Only with the Oracle ODBC driver."); }
		ISqlInterpreter it = (await _OpenAsync()).CreateInterpreter();
		SqlRun run = await _ExecuteAsync(it, "SELECT 1.5 n, CAST(12345678901234567890.5 AS NUMBER(30,1)) d, TO_CLOB('c') c, SYSTIMESTAMP tz, TO_CHAR(INTERVAL '1-2' YEAR TO MONTH) ym FROM dual");

		object?[] row = _Rows(run).Single();
		Assert.That(row[0], Is.EqualTo(1.5d));
		Assert.That(row[1], Is.EqualTo(12345678901234567890.5m));
		Assert.That(row[2], Is.EqualTo("c"));
		Assert.That(row[3], Is.InstanceOf<DateTime>());
		Assert.That(row[4], Is.EqualTo("+01-02"));

		run = await _RunAsync(it, "SELECT INTERVAL '1-2' YEAR TO MONTH ym FROM dual");
		Assert.That(run.Results.OfType<SqlError>().Count(), Is.EqualTo(1));
	}


	/// <summary>Tests the output of <c>DBMS_OUTPUT</c>, <c>SET SERVEROUTPUT</c> and <c>EXEC</c>.</summary>
	[Test]
	public async Task ServerOutput_Messages()
	{
		ISqlInterpreter it = (await _OpenAsync()).CreateInterpreter();
		SqlRun run = await _ExecuteAsync(it, "BEGIN\n  DBMS_OUTPUT.PUT_LINE('a');\n  DBMS_OUTPUT.PUT_LINE('b');\nEND;\n/\nSET SERVEROUTPUT OFF\n" +
											 "BEGIN DBMS_OUTPUT.PUT_LINE('hidden'); END;\n/\nSET SERVEROUTPUT ON\nEXEC DBMS_OUTPUT.PUT_LINE('c')\n" +
											 "BEGIN FOR i IN 1 .. 2000 LOOP DBMS_OUTPUT.PUT_LINE(RPAD('x', 40, 'y')); END LOOP; END;\n/");

		List<string> output = run.Results.OfType<SqlMessage>().Where(m => m.Severity == SqlMessageSeverity.NOTICE).Select(m => m.Text).ToList();
		Assert.That(output, Has.Count.EqualTo(3));
		Assert.That(output[0], Is.EqualTo("a\nb"));
		Assert.That(output[1], Is.EqualTo("c"));
		Assert.That(output[2].Split('\n'), Has.Length.EqualTo(2000));
	}


	/// <summary>Tests that output of a failed block is returned before the error.</summary>
	[Test]
	public async Task ServerOutput_BeforeError()
	{
		ISqlInterpreter it = (await _OpenAsync()).CreateInterpreter();
		SqlRun run = await _RunAsync(it, "BEGIN DBMS_OUTPUT.PUT_LINE('before'); RAISE_APPLICATION_ERROR(-20001, 'failed'); END;\n/");

		List<SqlResult> results = run.Results.Where(m => m is SqlMessage or SqlError).ToList();
		Assert.That(results, Has.Count.EqualTo(2));
		Assert.That(((SqlMessage) results[0]).Text, Is.EqualTo("before"));
		Assert.That(((SqlError) results[1]).Message, Does.Contain("ORA-20001"));
	}


	/// <summary>Tests the compilation errors of procedures, packages and triggers and <c>SHOW ERRORS</c>.</summary>
	[Test]
	public async Task Compile_Errors()
	{
		ISqlInterpreter it = (await _OpenAsync()).CreateInterpreter();
		string p = _Prefix + "_P", k = _Prefix + "_K", t = _Prefix + "_T", g = _Prefix + "_G";
		_Drops.AddRange(["DROP TRIGGER " + g, "DROP PROCEDURE " + p, "DROP PACKAGE " + k, "DROP TABLE " + t + " PURGE"]);

		string proc = "CREATE OR REPLACE PROCEDURE " + p + " AS\nBEGIN\n  x := 1;\nEND;";
		SqlRun run = await _RunAsync(it, proc + "\n/\nSHOW ERRORS", false);
		SqlError e = run.Results.OfType<SqlError>().Single();
		Assert.That(e.Exception, Is.InstanceOf<OracleCompilationException>());
		Assert.That(((OracleCompilationException) e.Exception).Errors[0].Text, Does.Contain("PLS-00201"));
		Assert.That(e.Position, Is.EqualTo(proc.IndexOf("x :=")));
		Assert.That(_Rows(run).Select(m => m[1]), Does.Contain("3/3"));

		string body = "CREATE OR REPLACE PACKAGE BODY " + k + " AS\n  PROCEDURE a IS\n  BEGIN\n    y := 2;\n  END;\nEND;";
		run = await _RunAsync(it, "CREATE PACKAGE " + k + " AS\n  PROCEDURE a;\nEND;\n/\n" + body + "\n/\nALTER PACKAGE " + k + " COMPILE BODY;", false);
		List<SqlError> errors = run.Results.OfType<SqlError>().ToList();
		Assert.That(errors, Has.Count.EqualTo(2));
		Assert.That(errors[0].Position, Is.EqualTo(body.IndexOf("y :=")));
		Assert.That(errors[1].Position, Is.Null);

		string trigger = "CREATE OR REPLACE TRIGGER " + g + " BEFORE INSERT ON " + t + " FOR EACH ROW\nDECLARE\n  n NUMBER;\nBEGIN\n  :NEW.id := zzz;\nEND;";
		run = await _RunAsync(it, "CREATE TABLE " + t + " (id NUMBER);\n" + trigger + "\n/", false);
		Assert.That(run.Results.OfType<SqlError>().Single().Position, Is.EqualTo(trigger.IndexOf("zzz")));

		await _ExecuteAsync(it, "CREATE OR REPLACE PROCEDURE " + p + " AS BEGIN NULL; END;\n/");
	}


	/// <summary>Tests the positions of errors of queries, DML, blocks and <c>EXEC</c>.</summary>
	[Test]
	public async Task Errors_Positions()
	{
		ISqlInterpreter it = (await _OpenAsync()).CreateInterpreter();
		string block = "DECLARE\n  v NUMBER;\nBEGIN\n  v := undefined_fn(1);\nEND;";
		SqlRun run = await _RunAsync(it, "SELECT a FROM dual WHERE xyz = 1;\nINSERT INTO " + _Prefix + "_none VALUES (1);\n" + block + "\n/\nEXEC nothere(1)\nSELECT 1/0 FROM dual;", false);

		List<SqlError> errors = run.Results.OfType<SqlError>().ToList();
		Assert.That(errors.Select(m => m.Position), Is.EqualTo(new int?[] { 25, 12, block.IndexOf("undefined_fn"), 5, null }));
		// the Oracle ODBC driver keeps the help links of the messages
		if(!_Odbc) { Assert.That(errors[0].Message, Does.Not.Contain("https://")); }
	}


	/// <summary>Tests <c>DESC</c>, <c>SHOW USER</c>, <c>PROMPT</c> and skipped SQL*Plus commands.</summary>
	[Test]
	public async Task SqlPlus_Commands()
	{
		ISqlInterpreter it = (await _OpenAsync()).CreateInterpreter();
		string t = _Prefix + "_T", f = _Prefix + "_F";
		_Drops.AddRange(["DROP TABLE " + t + " PURGE", "DROP FUNCTION " + f]);

		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER(10) NOT NULL, name VARCHAR2(20 CHAR));\n" +
								"CREATE FUNCTION " + f + "(x NUMBER DEFAULT 1) RETURN VARCHAR2 AS BEGIN RETURN 'a'; END;\n/");

		List<object?[]> rows = _Rows(await _ExecuteAsync(it, "DESC " + t.ToLowerInvariant()));
		Assert.That(rows.Select(m => (m[0], m[1], m[2])), Is.EqualTo(new[] { ((object?) "ID", (object?) "NOT NULL", (object?) "NUMBER(10)"), ("NAME", null, "VARCHAR2(20 CHAR)") }));

		rows = _Rows(await _ExecuteAsync(it, "DESC " + f));
		Assert.That(rows.Select(m => m[2]), Is.EqualTo(new[] { "(RETURN)", "X" }));

		Assert.That(_Rows(await _ExecuteAsync(it, "DESC user_tables")).Count, Is.GreaterThan(10));

		SqlRun run = await _ExecuteAsync(it, "SHOW USER\nPROMPT Hello\nSPOOL x.txt\nREM nothing\nSET LINESIZE 200");
		List<SqlMessage> messages = run.Results.OfType<SqlMessage>().ToList();
		Assert.That(messages.Select(m => m.Severity), Is.EqualTo(new[] { SqlMessageSeverity.INFO, SqlMessageSeverity.INFO, SqlMessageSeverity.WARNING, SqlMessageSeverity.WARNING }));
		Assert.That(messages[0].Text, Does.StartWith("USER is \""));
		Assert.That(messages[1].Text, Is.EqualTo("Hello"));

		run = await _RunAsync(it, "DESC " + _Prefix + "_none");
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("does not exist"));
	}


	/// <summary>Tests bind variables, implicit results and transactions.</summary>
	[Test]
	public async Task Binds_ResultsAndTransactions()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T";
		_Drops.Add("DROP TABLE " + t + " PURGE");

		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER)");
		List<object?[]> rows = _Rows(await _ExecuteAsync(it, "/set id = 21\nSELECT :id * 2 x FROM dual;"));
		Assert.That(rows.Single()[0], Is.EqualTo(42m));

		rows = _Rows(await _ExecuteAsync(it, "DECLARE c SYS_REFCURSOR; BEGIN OPEN c FOR SELECT 1 a FROM dual; DBMS_SQL.RETURN_RESULT(c); " +
														"OPEN c FOR SELECT 2 b FROM dual; DBMS_SQL.RETURN_RESULT(c); END;\n/"));
		Assert.That(rows.Select(m => m[0]), Is.EqualTo(new object[] { 1m, 2m }));

		await p.BeginTransactionAsync();
		await _ExecuteAsync(it, "INSERT INTO " + t + " VALUES (:id);\nSAVEPOINT s1;\nINSERT INTO " + t + " VALUES (2);\nROLLBACK TO SAVEPOINT s1;");
		await p.CommitAsync();
		rows = _Rows(await _ExecuteAsync(it, "SELECT id FROM " + t));
		Assert.That(rows.Select(m => m[0]), Is.EqualTo(new object[] { 21m }));
	}


	/// <summary>Tests that <c>SET TRANSACTION</c> and <c>START TRANSACTION</c> begin a transaction in auto-commit mode.</summary>
	[Test]
	public async Task Transactions_BeginInAutoCommit()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T";
		_Drops.Add("DROP TABLE " + t + " PURGE");
		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER)");

		Assert.That(_Split("START TRANSACTION;\nSET TRANSACTION READ ONLY;").Select(m => m.Kind), Is.EqualTo(new[] { SqlStatementKind.TRANSACTION, SqlStatementKind.TRANSACTION }));

		await _ExecuteAsync(it, "START TRANSACTION;\nINSERT INTO " + t + " VALUES (1);");
		Assert.That(p.Transaction, Is.Not.Null);
		await _ExecuteAsync(it, "ROLLBACK;");
		Assert.That(p.Transaction, Is.Null);

		await _ExecuteAsync(it, "SET TRANSACTION NAME 'rq';\nINSERT INTO " + t + " VALUES (2);");
		Assert.That(p.Transaction, Is.Not.Null);
		await _ExecuteAsync(it, "COMMIT;");
		Assert.That(_Rows(await _ExecuteAsync(it, "SELECT id FROM " + t)).Select(m => m[0]), Is.EqualTo(new object[] { 2m }));

		await _ExecuteAsync(it, "SET TRANSACTION READ ONLY;\nSELECT 1 FROM dual;");
		SqlRun run = await _RunAsync(it, "INSERT INTO " + t + " VALUES (3);");
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("ORA-01456"));
		await _ExecuteAsync(it, "ROLLBACK;");
	}


	/// <summary>Tests the properties of the server item.</summary>
	[Test]
	public async Task Catalog_Server()
	{
		OracleProvider p = await _OpenAsync();
		ICatalogItem server = p.Catalog.Items[0];
		IReadOnlyList<CatalogProperty> properties = await server.GetPropertiesAsync();

		Assert.That(server.Kind, Is.EqualTo(CatalogKind.Server));
		Assert.That(properties.Single(m => m.Key == "version").Value as string, Does.StartWith("Oracle "));
		Assert.That(properties.Select(m => m.Key), Does.Contain("container").And.Contain("schema"));
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: catalog                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the schemas of the server and the folders of the current schema.</summary>
	[Test]
	public async Task Catalog_Schemas()
	{
		OracleProvider p = await _OpenAsync();
		string current = await ((OracleCatalog) p.Catalog).GetCurrentSchemaAsync();
		IReadOnlyList<ICatalogItem> schemas = await p.Catalog.Items[0].GetChildrenAsync();
		Assert.That(schemas.All(m => m is OracleSchemaItem), Is.True);

		Assert.That(schemas[0].Name, Is.EqualTo(current));
		Assert.That(schemas[0].Flags, Is.EqualTo(CatalogItemFlag.NONE));
		Assert.That(schemas[^1].Name, Is.EqualTo(OracleSchemaItem.PUBLIC));
		Assert.That(schemas.Single(m => m.Name == "SYS").Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True);
		Assert.That((await schemas[0].GetChildrenAsync()).Select(m => m.DisplayName),
					Is.EqualTo(new[] { "Tables", "Views", "Materialized Views", "Sequences", "Synonyms", "Functions", "Procedures", "Packages", "Types", "Triggers",
									   "Database Links", "Other Objects", "Recycle Bin" }), "The schema of the session user has the recycle bin.");
		Assert.That((await schemas[^1].GetChildrenAsync()).Select(m => m.DisplayName), Is.EqualTo(new[] { "Synonyms" }));
		Assert.That(schemas[^1].QualifiedName, Is.EqualTo("PUBLIC"));
	}


	/// <summary>Tests the columns, constraints, indexes, triggers and references of tables and views.</summary>
	[Test]
	public async Task Catalog_Tables()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string d = _Prefix + "_D", t = _Prefix + "_T", v = _Prefix + "_V", g = _Prefix + "_G", x = _Prefix + "_X";
		_Drops.AddRange(["DROP VIEW " + v, "DROP TABLE " + t + " PURGE", "DROP TABLE " + d + " PURGE"]);
		await _ExecuteAsync(it, "CREATE TABLE " + d + " (id NUMBER(10) PRIMARY KEY);\n" +
								"CREATE TABLE " + t + " (id NUMBER(10) CONSTRAINT " + t + "_PK PRIMARY KEY, d_id NUMBER(10) REFERENCES " + d + " ON DELETE CASCADE, " +
								"name VARCHAR2(50 CHAR) DEFAULT 'n' NOT NULL, price NUMBER(8,2) CHECK (price >= 0), total NUMBER GENERATED ALWAYS AS (price * 2) VIRTUAL, " +
								"CONSTRAINT " + t + "_UK UNIQUE (name));\n" +
								"CREATE INDEX " + x + " ON " + t + " (d_id);\n" +
								"COMMENT ON TABLE " + t + " IS 'Test table';\n" +
								"CREATE TRIGGER " + g + " BEFORE INSERT ON " + t + " FOR EACH ROW BEGIN NULL; END;\n/\n" +
								"CREATE VIEW " + v + " AS SELECT id, name FROM " + t + ";");

		ICatalogItem table = (await p.Catalog.FindAsync(t, CatalogKind.Table))!;
		Assert.That(table, Is.InstanceOf<OracleTableItem>());
		Assert.That((await table.GetChildrenAsync()).Select(m => m.DisplayName), Is.EqualTo(new[] { "Columns", "Constraints", "Indexes", "Triggers", "Referenced by" }));

		IReadOnlyList<ICatalogItem> columns = await (await _ChildAsync(table, "Columns")).GetChildrenAsync();
		Assert.That(columns.Select(m => m.Name), Is.EqualTo(new[] { "ID", "D_ID", "NAME", "PRICE", "TOTAL" }));
		Assert.That(columns[0].Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY) && columns[1].Flags.HasFlag(CatalogItemFlag.FOREIGN_KEY), Is.True);
		Assert.That(columns[2].Flags.HasFlag(CatalogItemFlag.NOT_NULL) && columns[4].Flags.HasFlag(CatalogItemFlag.GENERATED), Is.True);
		Assert.That(((IColumnItem) columns[2]).DataType, Is.EqualTo("VARCHAR2(50 CHAR)"));
		Assert.That(((IColumnItem) columns[1]).ReferencedTable, Does.EndWith(d));

		string[] constraints = await _NamesAsync(table, "Constraints");
		Assert.That(constraints, Does.Contain(t + "_PK").And.Contain(t + "_UK"));
		Assert.That(constraints, Has.Length.EqualTo(4), "The NOT NULL constraint is a flag of the column.");
		Assert.That(await _NamesAsync(table, "Indexes"), Does.Contain(x).And.Contain(t + "_PK"));
		Assert.That(await _NamesAsync(table, "Triggers"), Is.EqualTo(new[] { g }));

		Assert.That(await ((ITableItem) table).GetKeyColumnsAsync(), Is.EqualTo(new[] { "ID" }));
		IReadOnlyList<CatalogProperty> properties = await table.GetPropertiesAsync();
		Assert.That(properties.Single(m => m.Key == "comment").Value, Is.EqualTo("Test table"));

		ICatalogItem dept = (await p.Catalog.FindAsync(d, CatalogKind.Table))!;
		Assert.That((await _NamesAsync(dept, "Referenced by")).Any(m => m.Contains(t)), Is.True);
		ICatalogItem view = (await p.Catalog.FindAsync(v, CatalogKind.View))!;
		Assert.That((await view.GetChildrenAsync()).Select(m => m.DisplayName), Is.EqualTo(new[] { "Columns", "Triggers", "Uses", "Referenced by" }));
		Assert.That((await _NamesAsync(view, "Uses")).Any(m => m.Contains(t)), Is.True);
		Assert.That(((ITableItem) view).IsUpdatable, Is.False);
	}


	/// <summary>Tests the definitions of tables, views, procedures, packages, sequences and synonyms.</summary>
	[Test]
	public async Task Catalog_Definitions()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T", v = _Prefix + "_V", f = _Prefix + "_F", k = _Prefix + "_K", s = _Prefix + "_S", y = _Prefix + "_Y";
		_Drops.AddRange(["DROP SYNONYM " + y, "DROP SEQUENCE " + s, "DROP PACKAGE " + k, "DROP FUNCTION " + f, "DROP VIEW " + v, "DROP TABLE " + t + " PURGE"]);
		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER PRIMARY KEY, txt VARCHAR2(10));\n" +
								"COMMENT ON COLUMN " + t + ".txt IS 'Text';\n" +
								"CREATE VIEW " + v + " AS SELECT id FROM " + t + ";\n" +
								"CREATE FUNCTION " + f + " (a NUMBER) RETURN NUMBER AS BEGIN RETURN a * 2; END;\n/\n" +
								"CREATE PACKAGE " + k + " AS PROCEDURE run(a NUMBER); END;\n/\n" +
								"CREATE PACKAGE BODY " + k + " AS PROCEDURE run(a NUMBER) IS BEGIN NULL; END; END;\n/\n" +
								"CREATE SEQUENCE " + s + " START WITH 5;\n" +
								"CREATE SYNONYM " + y + " FOR " + t + ";");

		string table = (await (await p.Catalog.FindAsync(t, CatalogKind.Table))!.GetDefinitionAsync())!;
		Assert.That(table, Does.Contain("CREATE TABLE").And.Contain(t).And.Contain("PRIMARY KEY").And.Contain("COMMENT ON COLUMN"));
		Assert.That((await (await p.Catalog.FindAsync(v, CatalogKind.View))!.GetDefinitionAsync())!, Does.Contain("VIEW").And.Contain(v));
		Assert.That((await (await p.Catalog.FindAsync(f, CatalogKind.Function))!.GetDefinitionAsync())!, Does.Contain("FUNCTION").And.Contain("RETURN a * 2"));

		ICatalogItem package = (await p.Catalog.FindAsync(k, CatalogKind.Package))!;
		Assert.That((await package.GetDefinitionAsync())!, Does.Contain("PACKAGE BODY"));
		Assert.That((await package.GetChildrenAsync()).Select(m => m.Name), Is.EqualTo(new[] { "RUN" }));

		Assert.That((await (await p.Catalog.FindAsync(s, CatalogKind.Sequence))!.GetDefinitionAsync())!, Does.Contain("CREATE SEQUENCE"));
		ICatalogItem synonym = (await p.Catalog.FindAsync(y, CatalogKind.Synonym))!;
		Assert.That(await synonym.GetDefinitionAsync(), Does.StartWith("CREATE OR REPLACE SYNONYM").And.Contain(" FOR "));
		Assert.That((await ((ITableItem) synonym).GetColumnsAsync()).Select(m => ((ICatalogItem) m).Name), Is.EqualTo(new[] { "ID", "TXT" }));
	}


	/// <summary>Tests the flag <see cref="CatalogItemFlag.INVALID"/> and the action <i>Compile</i>.</summary>
	[Test]
	public async Task Catalog_InvalidAndCompile()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string r = _Prefix + "_R";
		_Drops.Add("DROP PROCEDURE " + r);
		await _RunAsync(it, "CREATE PROCEDURE " + r + " AS BEGIN x := 1; END;\n/", false);

		ICatalogItem proc = (await p.Catalog.FindAsync(r, CatalogKind.Procedure))!;
		Assert.That(proc.Flags.HasFlag(CatalogItemFlag.INVALID), Is.True);
		ICatalogAction compile = proc.Actions.Single(m => m.Key == "compile");
		Assert.That(compile.GetSql(proc), Is.EqualTo("ALTER PROCEDURE " + p.Language.QuoteIdentifier(await ((OracleCatalog) p.Catalog).GetCurrentSchemaAsync()) + "." + r + " COMPILE"));
		OracleCompilationException? e = await Assert.ThrowsAsync<OracleCompilationException>(async () => await compile.ExecuteAsync(proc));
		Assert.That(e!.Errors[0].Text, Does.Contain("PLS-00201"));

		await _ExecuteAsync(it, "CREATE OR REPLACE PROCEDURE " + r + " AS BEGIN NULL; END;\n/");
		p.Catalog.Invalidate();
		proc = (await p.Catalog.FindAsync(r, CatalogKind.Procedure))!;
		Assert.That(proc.Flags.HasFlag(CatalogItemFlag.INVALID), Is.False);
		await proc.Actions.Single(m => m.Key == "compile").ExecuteAsync(proc);
	}


	/// <summary>Tests the actions of tables and triggers.</summary>
	[Test]
	public async Task Catalog_Actions()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string d = _Prefix + "_D", t = _Prefix + "_T", g = _Prefix + "_G";
		_Drops.AddRange(["DROP TABLE " + t + " PURGE", "DROP TABLE " + d + " PURGE"]);
		await _ExecuteAsync(it, "CREATE TABLE " + d + " (id NUMBER PRIMARY KEY);\n" +
								"CREATE TABLE " + t + " (id NUMBER PRIMARY KEY, d_id NUMBER REFERENCES " + d + ");\n" +
								"CREATE TRIGGER " + g + " BEFORE INSERT ON " + t + " FOR EACH ROW BEGIN NULL; END;\n/");

		ICatalogItem dept = (await p.Catalog.FindAsync(d, CatalogKind.Table))!;
		Assert.That(dept.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop", "dropcascade", "truncate" }));
		Assert.That(await dept.Actions[0].GetNoticeAsync(dept), Does.Contain(t));
		Assert.That(dept.Actions[1].GetSql(dept), Does.EndWith("CASCADE CONSTRAINTS"));

		ICatalogItem trigger = (await p.Catalog.FindAsync(g, CatalogKind.Trigger))!;
		Assert.That(trigger.Actions.Select(m => m.Key), Does.Contain("disable").And.Not.Contain("enable"));
		await trigger.Actions.Single(m => m.Key == "disable").ExecuteAsync(trigger);
		trigger = (await p.Catalog.FindAsync(g, CatalogKind.Trigger))!;
		Assert.That(trigger.Flags.HasFlag(CatalogItemFlag.INVALID), Is.True, "Disabled triggers are shown as invalid.");
		Assert.That(trigger.Actions.Select(m => m.Key), Does.Contain("enable"));

		IRenameableItem column = (IRenameableItem) (await p.Catalog.FindAsync(t + ".D_ID", CatalogKind.Column))!;
		Assert.That(await column.GetRenameStatementsAsync("DEPT_ID"), Has.Some.Contains("RENAME COLUMN D_ID TO DEPT_ID"));
	}


	/// <summary>Tests that actions refresh the other folders that show their result: the recycle bin and the views after a table
	///          has been dropped, and the other folder of a trigger.</summary>
	[Test]
	public async Task Catalog_RelatedItems()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T", g = _Prefix + "_G";
		_Drops.Add("DROP TABLE " + t + " PURGE");
		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER);\nCREATE TRIGGER " + g + " BEFORE INSERT ON " + t + " FOR EACH ROW BEGIN NULL; END;\n/");

		ICatalogItem schema = (await p.Catalog.FindAsync(await ((OracleCatalog) p.Catalog).GetCurrentSchemaAsync(), CatalogKind.Schema))!;
		ICatalogItem schemaTriggers = await _ChildAsync(schema, "Triggers");
		ICatalogItem table = (await p.Catalog.FindAsync(t, CatalogKind.Table))!;
		ICatalogItem tableTriggers = await _ChildAsync(table, "Triggers");
		ICatalogItem inTable = await _ChildAsync(tableTriggers, g), inSchema = await _ChildAsync(schemaTriggers, g);

		ICatalogAction disable = inTable.Actions.Single(m => m.Key == "disable");
		Assert.That(await disable.GetRelatedItemsAsync(inTable), Does.Contain(schemaTriggers));
		Assert.That(await inSchema.Actions.Single(m => m.Key == "disable").GetRelatedItemsAsync(inSchema), Does.Contain(tableTriggers));
		await disable.ExecuteAsync(inTable);
		Assert.That(schemaTriggers.ChildrenLoaded, Is.False, "The folder of the schema has been invalidated.");
		Assert.That((await _ChildAsync(schemaTriggers, g)).Flags.HasFlag(CatalogItemFlag.INVALID), Is.True);

		IReadOnlyList<ICatalogItem> related = await table.Actions.Single(m => m.Key == "drop").GetRelatedItemsAsync(table);
		Assert.That(related.Select(m => m.DisplayName), Is.EquivalentTo(new[] { "Triggers", "Views", "Materialized Views", "Recycle Bin" }));
	}


	/// <summary>Tests that names are found like Oracle resolves them and the catalog cache of the autocompletion.</summary>
	[Test]
	public async Task Catalog_FindAndCache()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T", k = _Prefix + "_K", y = _Prefix + "_Y";
		_Drops.AddRange(["DROP SYNONYM " + y, "DROP PACKAGE " + k, "DROP TABLE " + t + " PURGE"]);
		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER PRIMARY KEY, txt VARCHAR2(10));\n" +
								"CREATE PACKAGE " + k + " AS FUNCTION total RETURN NUMBER; PROCEDURE reset; END;\n/\n" +
								"CREATE SYNONYM " + y + " FOR " + t + ";");
		string schema = await ((OracleCatalog) p.Catalog).GetCurrentSchemaAsync();

		Assert.That((await p.Catalog.FindAsync(t.ToLowerInvariant(), CatalogKind.Table))?.Name, Is.EqualTo(t));
		Assert.That((await p.Catalog.FindAsync(schema + "." + t, CatalogKind.Table))?.Name, Is.EqualTo(t));
		Assert.That((await p.Catalog.FindAsync(t + ".TXT", CatalogKind.Column))?.Name, Is.EqualTo("TXT"));
		Assert.That((await p.Catalog.FindAsync("DUAL", CatalogKind.Synonym))?.QualifiedName, Is.EqualTo("DUAL"), "Public synonyms are not qualified.");

		SqlCatalogCache cache = new(p.Catalog);
		await cache.LoadAsync();
		ICatalogItem? synonym = await cache.FindObjectAsync([y.ToLowerInvariant()]);
		Assert.That(synonym?.Kind, Is.EqualTo(CatalogKind.Synonym));
		Assert.That((await cache.GetColumnsAsync(synonym!)).Count, Is.EqualTo(2));
		ICatalogItem? package = await cache.FindObjectAsync([k]);
		Assert.That((await cache.GetMembersAsync(package!)).Select(m => m.Kind.Key + ":" + m.Name),
					Is.EquivalentTo(new[] { CatalogKind.Function.Key + ":TOTAL", CatalogKind.Procedure.Key + ":RESET" }));
	}



	/// <summary>Tests the folders of the server.</summary>
	[Test]
	public async Task Catalog_ServerFolders()
	{
		OracleProvider p = await _OpenAsync();
		IReadOnlyList<ICatalogItem> items = p.Catalog.Items;
		string user = (await p.Catalog.Items[0].GetPropertiesAsync()).Single(m => m.Key == "user").Value as string ?? string.Empty;

		Assert.That(items.Skip(1).Select(m => m.DisplayName), Is.EqualTo(new[] { "Users", "Roles", "Profiles", "Tablespaces", "Directories", "Contexts" }));
		Assert.That(items.Skip(1).All(m => m.Flags.HasFlag(CatalogItemFlag.ON_DEMAND)), Is.True, "The auto completion does not read them.");
		Assert.That((await items[1].GetChildrenAsync()).Select(m => m.Name), Does.Contain(user));
		Assert.That(await items[2].GetChildrenAsync(), Is.Not.Empty);
		Assert.That((await items[4].GetChildrenAsync()).Select(m => m.Name), Does.Contain("USERS").Or.Contain("SYSTEM"));
		foreach(ICatalogItem i in new[] { items[3], items[6] })
		{
			try
			{
				Assert.That(await i.GetChildrenAsync(), Is.Not.Empty, i.DisplayName);
			}
			catch(InvalidOperationException ex) { Assert.That(ex.Message, Does.Contain("SELECT_CATALOG_ROLE"), "Folders without the right fail, they are not empty."); }
		}
	}


	/// <summary>Tests the partitions of a table and the recycle bin.</summary>
	[Test]
	public async Task Catalog_PartitionsAndRecycleBin()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T", b = _Prefix + "_B";
		_Drops.AddRange(["DROP TABLE " + t + " PURGE", "DROP TABLE " + b + " PURGE", "PURGE TABLE " + b]);
		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER, d DATE) PARTITION BY RANGE (d) (PARTITION p1 VALUES LESS THAN (DATE '2026-01-01'), " +
								"PARTITION p2 VALUES LESS THAN (MAXVALUE));\nCREATE TABLE " + b + " (id NUMBER);\nDROP TABLE " + b + ";");

		ICatalogItem table = (await p.Catalog.FindAsync(t, CatalogKind.Table))!;
		IReadOnlyList<ICatalogItem> partitions = await (await _ChildAsync(table, "Partitions")).GetChildrenAsync();
		Assert.That(partitions.Select(m => m.Name), Is.EqualTo(new[] { "P1", "P2" }));
		Assert.That(partitions[1].QualifiedName, Is.EqualTo(table.QualifiedName + " PARTITION (P2)"));
		Assert.That((await partitions[1].GetPropertiesAsync()).Single(m => m.Key == "highvalue").Value, Is.EqualTo("MAXVALUE"));
		Assert.That(partitions[0].Actions.Single().GetSql(partitions[0]), Is.EqualTo("ALTER TABLE " + table.QualifiedName + " TRUNCATE PARTITION P1"));

		ICatalogItem schema = (await p.Catalog.Items[0].GetChildrenAsync())[0];
		ICatalogItem? dropped = (await (await _ChildAsync(schema, "Recycle Bin")).GetChildrenAsync()).FirstOrDefault(m => m.DisplayName == b + " (TABLE)");
		if(dropped is null) { Assert.Ignore("The recycle bin of the database is switched off."); }
		Assert.That(dropped!.Name, Does.StartWith("BIN$"));
		Assert.That(dropped.Actions.Select(m => m.Key), Is.EqualTo(new[] { "flashback", "purge" }));
		await dropped.Actions[0].ExecuteAsync(dropped);
		Assert.That(await p.Catalog.FindAsync(b, CatalogKind.Table), Is.Not.Null, "The table has been restored.");
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: auto completion                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the date and time fields of EXTRACT.</summary>
	[Test]
	public void Completion_Extract()
	{
		SqlCompletionContext ctx = _Analyze("SELECT EXTRACT(MONTH|");
		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.KEYWORDS));
		Assert.That(ctx.Prefix, Is.EqualTo("MONTH"));
		Assert.That(ctx.Keywords, Does.Contain("MONTH").And.Contain("TIMEZONE_REGION"));

		Assert.That(_Analyze("SELECT EXTRACT(MONTH |").Keywords, Is.EqualTo(new[] { "FROM" }));
		ctx = _Analyze("SELECT EXTRACT(MONTH FROM | FROM emp");
		Assert.That(ctx.Kinds.HasFlag(SqlCompletionKinds.COLUMNS), Is.True);
		Assert.That(ctx.Kinds.HasFlag(SqlCompletionKinds.TABLES), Is.False);
		Assert.That(_Analyze("SELECT EXTRACT(MONTH FROM hiredate |").Keywords, Does.Not.Contain("WHERE"));
		Assert.That(_Analyze("SELECT EXTRACT(MONTH FROM hiredate) FROM |").Kinds.HasFlag(SqlCompletionKinds.TABLES), Is.True);
		Assert.That(_Analyze("SELECT EXTRACT(doc, |").Kinds.HasFlag(SqlCompletionKinds.COLUMNS), Is.True);
	}


	/// <summary>Tests the Oracle dialect in queries: row limits, set operators, hierarchical queries, flashback queries and
	///          pseudo columns.</summary>
	[Test]
	public void Completion_Queries()
	{
		Assert.That(OracleLanguage.Instance.CompletionDialect, Is.Not.SameAs(SqlCompletionDialect.Default));

		SqlCompletionContext ctx = _Analyze("SELECT * FROM emp e |");
		Assert.That(ctx.Keywords, Does.Contain("FETCH FIRST").And.Contain("CONNECT BY").And.Contain("MINUS"));
		Assert.That(ctx.Keywords, Does.Not.Contain("LIMIT"));
		Assert.That(_Analyze("SELECT * FROM emp FETCH FIRST 10 |").Keywords, Does.Contain("ROWS ONLY").And.Contain("ROWS WITH TIES"));
		Assert.That(_Analyze("SELECT * FROM emp ORDER BY id OFFSET 5 |").Keywords, Does.Contain("ROWS"));
		Assert.That(_Analyze("SELECT * FROM emp MINUS |").Keywords, Does.Contain("SELECT"));
		Assert.That(_Analyze("SELECT * FROM emp START WITH mgr IS NULL CONNECT BY |").Kinds.HasFlag(SqlCompletionKinds.COLUMNS), Is.True);
		Assert.That(_Analyze("SELECT * FROM emp CONNECT BY |").Keywords, Does.Contain("PRIOR"));
		Assert.That(_Analyze("SELECT * FROM emp AS OF |").Keywords, Is.EquivalentTo(new[] { "SCN", "TIMESTAMP" }));
		Assert.That(_Analyze("SELECT * FROM emp AS OF TIMESTAMP |").Kinds.HasFlag(SqlCompletionKinds.FUNCTIONS), Is.True);
		Assert.That(_Analyze("SELECT | FROM emp").Keywords, Does.Contain("ROWNUM").And.Contain("LEVEL"));
		Assert.That(_Analyze("SELECT LISTAGG(name, ',') WITHIN |").Keywords, Is.EqualTo(new[] { "GROUP" }));
		Assert.That(_Analyze("SELECT LISTAGG(name, ',') WITHIN GROUP (|").Keywords, Is.EqualTo(new[] { "ORDER BY" }));
	}


	/// <summary>Tests <c>MERGE</c>: the source table is in scope, and the clauses offer the columns of the target.</summary>
	[Test]
	public void Completion_Merge()
	{
		const string HEAD = "MERGE INTO emp t USING dept s ON (t.dept_id = s.id) ";

		Assert.That(_Analyze("MERGE INTO emp t USING |").Kinds.HasFlag(SqlCompletionKinds.TABLES), Is.True);
		SqlCompletionContext ctx = _Analyze(HEAD + "|");
		Assert.That(ctx.Keywords, Is.EquivalentTo(new[] { "WHEN MATCHED THEN", "WHEN NOT MATCHED THEN" }));
		Assert.That(_Tables(ctx), Is.EqualTo(new[] { "t", "s" }));

		ctx = _Analyze(HEAD + "WHEN MATCHED THEN UPDATE SET |");
		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS));
		Assert.That(_Tables(ctx), Is.EqualTo(new[] { "t" }));
		Assert.That(_Tables(_Analyze(HEAD + "WHEN NOT MATCHED THEN INSERT (|")), Is.EqualTo(new[] { "t" }));
		Assert.That(_Analyze(HEAD + "WHEN NOT MATCHED THEN INSERT (id) VALUES (s.|").Qualifier, Is.EqualTo(new[] { "s" }));
	}


	/// <summary>Tests PL/SQL blocks: statements, declarations, records, assignments, triggers and calls.</summary>
	[Test]
	public void Completion_Blocks()
	{
		SqlCompletionContext ctx = _Analyze("BEGIN\n  |");
		Assert.That(ctx.Kinds.HasFlag(SqlCompletionKinds.PROCEDURES), Is.True);
		Assert.That(ctx.Keywords, Does.Contain("IF").And.Contain("NULL"));
		Assert.That(ctx.Keywords, Does.Not.Contain("TRANSACTION"));

		ctx = _Analyze("DECLARE\n  v |");
		Assert.That(ctx.Kinds.HasFlag(SqlCompletionKinds.DATA_TYPES), Is.True);
		Assert.That(ctx.Keywords, Does.Contain("CONSTANT"));
		Assert.That(_Analyze("DECLARE\n  v emp.id%|").Keywords, Does.Contain("TYPE").And.Contain("ROWTYPE"));

		ctx = _Analyze("DECLARE\n  r emp%ROWTYPE;\nBEGIN\n  r.|");
		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS));
		Assert.That(ctx.QualifierTable?.Name, Is.EqualTo("emp"));
		ctx = _Analyze("BEGIN\n  FOR r IN (SELECT id, name FROM emp) LOOP\n    x := r.|");
		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS));
		Assert.That(ctx.QualifierTable?.Source, Is.EqualTo(SqlTableSource.SUBQUERY));

		Assert.That(_Analyze("DECLARE\n  v NUMBER;\nBEGIN\n  v := |").Kinds.HasFlag(SqlCompletionKinds.FUNCTIONS), Is.True);
		Assert.That(_Analyze("DECLARE\n  v NUMBER;\nBEGIN\n  SELECT COUNT(*) INTO |").Kinds.HasFlag(SqlCompletionKinds.TABLES), Is.False,
					"SELECT INTO names variables.");
		Assert.That(_Analyze("BEGIN\n  UPDATE emp SET x = 1;\n  IF SQL%|").Keywords, Does.Contain("ROWCOUNT").And.Contain("NOTFOUND"));
		Assert.That(_Analyze("BEGIN\n  EXECUTE |").Keywords, Is.EqualTo(new[] { "IMMEDIATE" }));

		ctx = _Analyze("CREATE OR REPLACE TRIGGER trg BEFORE INSERT ON emp FOR EACH ROW\nBEGIN\n  :NEW.|");
		Assert.That(ctx.Kinds, Is.EqualTo(SqlCompletionKinds.COLUMNS));
		Assert.That(ctx.QualifierTable?.Name, Is.EqualTo("emp"));

		Assert.That(_Analyze("EXEC |").Kinds.HasFlag(SqlCompletionKinds.PROCEDURES), Is.True);
		Assert.That(_Analyze("CREATE OR REPLACE PROCEDURE p (a |").Keywords, Is.EquivalentTo(new[] { "IN", "OUT", "IN OUT" }));
		Assert.That(_Analyze("CREATE OR REPLACE FUNCTION f (a NUMBER) |").Keywords, Is.EqualTo(new[] { "RETURN" }));
	}


	/// <summary>Tests the Oracle dialect in DDL and DCL statements.</summary>
	[Test]
	public void Completion_Ddl()
	{
		Assert.That(_Analyze("CREATE |").Keywords, Does.Contain("SEQUENCE").And.Contain("PACKAGE BODY").And.Contain("OR REPLACE"));
		Assert.That(_Analyze("CREATE |").Keywords, Does.Not.Contain("VIRTUAL TABLE"));
		Assert.That(_Analyze("CREATE OR REPLACE |").Keywords, Does.Contain("PROCEDURE").And.Contain("VIEW"));
		Assert.That(_Analyze("CREATE SEQUENCE s |").Keywords, Does.Contain("START WITH").And.Contain("INCREMENT BY"));
		Assert.That(_Analyze("DROP TABLE emp |").Keywords, Is.EquivalentTo(new[] { "CASCADE CONSTRAINTS", "PURGE" }));
		Assert.That(_Analyze("ALTER TABLE emp |").Keywords, Does.Contain("MODIFY").And.Contain("ADD"));
		Assert.That(_Analyze("ALTER TABLE emp MODIFY |").Kinds.HasFlag(SqlCompletionKinds.COLUMNS), Is.True);
		Assert.That(_Analyze("ALTER TABLE emp ADD |").Keywords, Does.Contain("CONSTRAINT"));
		Assert.That(_Analyze("ALTER TRIGGER trg |").Keywords, Does.Contain("ENABLE").And.Contain("COMPILE"));
		Assert.That(_Analyze("ALTER SESSION SET |").Keywords, Does.Contain("NLS_DATE_FORMAT"));
		Assert.That(_Analyze("GRANT |").Keywords, Does.Contain("SELECT").And.Contain("EXECUTE"));
		Assert.That(_Analyze("GRANT SELECT ON |").Kinds.HasFlag(SqlCompletionKinds.TABLES), Is.True);
		Assert.That(_Analyze("GRANT SELECT ON emp |").Keywords, Is.EqualTo(new[] { "TO" }));
		Assert.That(_Analyze("COMMENT ON |").Keywords, Does.Contain("TABLE").And.Contain("COLUMN"));
		Assert.That(_Analyze("COMMENT ON TABLE emp |").Keywords, Is.EqualTo(new[] { "IS" }));
	}


	/// <summary>Tests functions without parentheses and the quoting of names that the script defines.</summary>
	[Test]
	public void Completion_FunctionsAndNames()
	{
		ISqlLanguage language = OracleLanguage.Instance;

		Assert.That(language.GetSignatures("SYSDATE").All(m => !m.HasParentheses), Is.True);
		Assert.That(language.GetSignatures("SYSDATE").Single().ToString(), Does.Not.Contain("("));
		Assert.That(language.GetSignatures("CURRENT_TIMESTAMP").Select(m => m.HasParentheses), Is.EquivalentTo(new[] { false, true }));
		Assert.That(language.GetSignatures("SUBSTR").All(m => m.HasParentheses), Is.True);

		Assert.That(language.QuoteScriptName("e"), Is.EqualTo("e"));
		Assert.That(language.QuoteScriptName("cat_emp"), Is.EqualTo("cat_emp"));
		Assert.That(language.QuoteScriptName("Emp"), Is.EqualTo(language.QuoteIdentifier("Emp")));
		Assert.That(language.QuoteScriptName("e mail"), Is.EqualTo("\"e mail\""));
		Assert.That(language.QuoteIdentifier("e"), Is.EqualTo("\"e\""), "Names of the catalog are still quoted by their case.");
	}


	/// <summary>Tests that the analyzer does not fail on random PL/SQL texts.</summary>
	[Test]
	public void Completion_RandomTexts()
	{
		string[] fragments = [ "SELECT ", "FROM ", "t ", "r.", ":NEW.", "(", ")", ",", "WHERE ", "CONNECT BY ", "PRIOR ", "FETCH FIRST ", "MERGE INTO ",
							   "USING ", "WHEN MATCHED THEN ", "DECLARE ", "BEGIN ", "END", ";", "IF ", "THEN ", "LOOP ", "FOR ", "IN ", "1..2 ", ":= ",
							   "%ROWTYPE", "%TYPE", "CREATE OR REPLACE ", "PROCEDURE ", "PACKAGE BODY ", "TRIGGER ", "IS ", "AS ", "INTO ", "\n/\n",
							   "'", "\"", "--", "\n", "EXEC ", "GRANT ", "ON ", "COMMENT ", "AS OF " ];
		Random random = new(11);

		for(int i = 0; i < 5000; i++)
		{
			string text = string.Concat(Enumerable.Range(0, random.Next(1, 18)).Select(_ => fragments[random.Next(fragments.Length)]));
			int pos = random.Next(text.Length + 1);

			Assert.DoesNotThrow(() => SqlCompletionAnalyzer.Analyze(OracleLanguage.Instance, text, pos), text);
		}
	}


	/// <summary>Tests the catalog cache with sequences, synonyms and public synonyms of packages.</summary>
	[Test]
	public async Task Completion_Cache()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T", s = _Prefix + "_S", y = _Prefix + "_Y", z = _Prefix + "_Z";
		_Drops.AddRange(["DROP SYNONYM " + z, "DROP SYNONYM " + y, "DROP SEQUENCE " + s, "DROP TABLE " + t + " PURGE"]);
		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER PRIMARY KEY);\nCREATE SEQUENCE " + s + ";\nCREATE SYNONYM " + y + " FOR " + t + ";\n" +
								"CREATE SYNONYM " + z + " FOR " + s + ";");

		SqlCatalogCache cache = new(p.Catalog);
		await cache.LoadAsync();

		ICatalogItem? synonym = await cache.FindObjectAsync([y]);
		Assert.That(synonym, Is.InstanceOf<ISynonymItem>());
		Assert.That(SqlCatalogCache.GetTargetKind(synonym!), Is.EqualTo(CatalogKind.Table));
		Assert.That(SqlCatalogCache.IsRelation(synonym!), Is.True);
		Assert.That((await SqlCatalogCache.ResolveAsync(synonym!))?.Name, Is.EqualTo(t));

		ICatalogItem? sequence = await cache.FindObjectAsync([z]);
		Assert.That(SqlCatalogCache.IsKindOrSynonym(sequence!, CatalogKind.Sequence), Is.True);
		Assert.That(SqlCatalogCache.IsRelation(sequence!), Is.False, "A synonym of a sequence is no table.");

		ICatalogItem? output = await cache.FindObjectAsync(["DBMS_OUTPUT"], m => SqlCatalogCache.IsKindOrSynonym(m, CatalogKind.Package));
		Assert.That(output, Is.Not.Null, "Public synonyms are loaded.");
		Assert.That(output!.Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True);
		Assert.That((await cache.GetMembersAsync(output)).Select(m => m.Name), Does.Contain("PUT_LINE"));

		ICatalogItem? dual = await cache.FindObjectAsync(["DUAL"]);
		Assert.That(dual is not null && SqlCatalogCache.IsRelation(dual), Is.True);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: editing                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that a table with primary key is edited by it, and that virtual columns and identities that are always
	///          generated cannot be edited.</summary>
	[Test]
	public async Task Edit_PrimaryKey()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T";
		_Drops.Add("DROP TABLE " + t + " PURGE");
		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER GENERATED ALWAYS AS IDENTITY PRIMARY KEY, price NUMBER, total NUMBER GENERATED ALWAYS AS (price * 2) VIRTUAL, " +
								"txt CLOB);\nINSERT INTO " + t + " (price, txt) VALUES (1, 'a');");

		ITableItem item = (ITableItem) (await p.Catalog.FindAsync(t, CatalogKind.Table))!;
		string query = await it.GetTableQueryAsync(item, order: "id");
		Assert.That(query, Does.StartWith("SELECT *"));
		SqlTable table = (await _ExecuteAsync(it, query)).Tables.Single();
		SqlEditTarget target = await it.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog));
		Assert.That(target.Columns.Select(m => m.Restriction), Is.EqualTo(new[] { SqlEditRestriction.GENERATED, SqlEditRestriction.NONE, SqlEditRestriction.GENERATED,
																				   SqlEditRestriction.NONE }));
		Assert.That(target.CanInsert && target.CanDelete, Is.True);

		SqlTableChanges changes = new(target);
		changes.SetValue(changes.Rows[0], 1, 5m);
		changes.SetValue(changes.Rows[0], 3, "b");
		string script = await _ApplyAsync(it, changes);
		Assert.That(script, Does.Contain("WHERE ID = 1"));
		Assert.That(changes.Rows[0].GetValues()[2], Is.EqualTo(10m), "The row is read again.");
	}


	/// <summary>Tests that a table without key is edited by the <c>ROWID</c> in the table query and by the values of its
	///          columns otherwise.</summary>
	[Test]
	public async Task Edit_RowIdAndValues()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T";
		_Drops.Add("DROP TABLE " + t + " PURGE");
		await _ExecuteAsync(it, "CREATE TABLE " + t + " (a NUMBER, b VARCHAR2(10));\nINSERT INTO " + t + " VALUES (1, 'one');\nINSERT INTO " + t + " VALUES (1, 'one');\n" +
								"INSERT INTO " + t + " VALUES (2, 'two');");

		ITableItem item = (ITableItem) (await p.Catalog.FindAsync(t, CatalogKind.Table))!;
		Assert.That(await item.GetKeyColumnsAsync(), Is.EqualTo(new[] { OracleTableItem.ROWID }));
		string query = await it.GetTableQueryAsync(item, order: "a");
		Assert.That(query, Does.StartWith("SELECT ROWID, " + item.QualifiedName + ".*\nFROM "));

		SqlTable table = (await _ExecuteAsync(it, query)).Tables.Single();
		SqlEditTarget target = await it.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog));
		Assert.That(target.IsEditable, Is.True, target.RestrictionText);
		Assert.That(target.Columns[0].Restriction, Is.EqualTo(SqlEditRestriction.SYSTEM_COLUMN));
		Assert.That(target.Columns[0].IsKey, Is.True);

		SqlTableChanges changes = new(target);
		changes.SetValue(changes.Rows[0], 2, "uno");
		changes.DeleteRow(changes.Rows[2]);
		string script = await _ApplyAsync(it, changes);
		Assert.That(script, Does.Contain("\"ROWID\" = "));
		Assert.That(_Rows(await _ExecuteAsync(it, "SELECT b FROM " + t + " ORDER BY b")).Select(m => m[0]), Is.EqualTo(new[] { "one", "uno" }));

		table = (await _ExecuteAsync(it, "SELECT * FROM " + t.ToLowerInvariant())).Tables.Single();
		target = await it.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog));
		Assert.That(target.IsEditable, Is.True, target.RestrictionText);
		Assert.That(target.Tables.Single().LimitClause, Is.EqualTo("AND ROWNUM = 1"));
		changes = new(target);
		changes.SetValue(changes.Rows.First(m => (string?) m[1] == "one"), 1, "eins");
		Assert.That(await _ApplyAsync(it, changes), Does.Contain("AND ROWNUM = 1"));
		Assert.That(_Rows(await _ExecuteAsync(it, "SELECT b FROM " + t + " ORDER BY b")).Select(m => m[0]), Is.EqualTo(new[] { "eins", "uno" }));
	}


	/// <summary>Tests that inserted and updated rows are read again by their <c>ROWID</c>: keys of identities and of triggers,
	///          defaults and virtual columns are shown after the apply, also in an open transaction, and the <c>ROWID</c> of
	///          tables without key.</summary>
	[Test]
	public async Task Edit_GeneratedKeys()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T", k = _Prefix + "_K", s = _Prefix + "_S", g = _Prefix + "_G";
		_Drops.AddRange(["DROP TABLE " + k + " PURGE", "DROP SEQUENCE " + s, "DROP TABLE " + t + " PURGE"]);
		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER GENERATED BY DEFAULT AS IDENTITY PRIMARY KEY, price NUMBER, total NUMBER GENERATED ALWAYS AS (price * 2) VIRTUAL, " +
								"state VARCHAR2(10) DEFAULT 'new', code NUMBER);\nCREATE SEQUENCE " + s + " START WITH 100;\n" +
								"CREATE TRIGGER " + g + " BEFORE INSERT ON " + t + " FOR EACH ROW BEGIN :new.code := " + s + ".NEXTVAL; END;\n/\n" +
								"INSERT INTO " + t + " (price) VALUES (1);\nCREATE TABLE " + k + " (a NUMBER, b VARCHAR2(10) DEFAULT 'x')");

		ITableItem item = (ITableItem) (await p.Catalog.FindAsync(t, CatalogKind.Table))!;
		SqlTable table = (await _ExecuteAsync(it, await it.GetTableQueryAsync(item, order: "id"))).Tables.Single();
		SqlEditTarget target = await it.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog));
		SqlTableChanges changes = new(target);
		SqlEditRow added = changes.AddRow();
		changes.SetValue(added, 1, 7m);
		await _ApplyAsync(it, changes);

		object?[] row = changes.Rows.Single(m => Convert.ToDecimal(m[1]) == 7m).GetValues();
		Assert.That(Convert.ToInt64(row[0]), Is.EqualTo(2), "The identity is read again.");
		Assert.That(row[2], Is.EqualTo(14m));
		Assert.That(row[3], Is.EqualTo("new"));
		Assert.That(Convert.ToInt64(row[4]), Is.EqualTo(101), "The value of the trigger is read again.");

		it.TransactionMode = SqlTransactionMode.MANUAL;
		changes.SetValue(changes.Rows.Single(m => Convert.ToInt64(m[0]) == 2), 1, 8m);
		SqlEditRow second = changes.AddRow();
		changes.SetValue(second, 1, 9m);
		await _ApplyAsync(it, changes);
		Assert.That(changes.Rows.Single(m => Convert.ToInt64(m[0]) == 2)[2], Is.EqualTo(16m));
		Assert.That(Convert.ToInt64(changes.Rows.Single(m => Convert.ToDecimal(m[1]) == 9m)[0]), Is.EqualTo(3));
		Assert.That(p.Transaction, Is.Not.Null);
		await p.RollbackAsync();
		it.TransactionMode = SqlTransactionMode.AUTO_COMMIT;

		item = (ITableItem) (await p.Catalog.FindAsync(k, CatalogKind.Table))!;
		table = (await _ExecuteAsync(it, await it.GetTableQueryAsync(item))).Tables.Single();
		changes = new(await it.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog)));
		added = changes.AddRow();
		changes.SetValue(added, 1, 5m);
		await _ApplyAsync(it, changes);
		object?[] keyless = changes.Rows.Single().GetValues();
		Assert.That(keyless[0], Is.Not.Null, "The ROWID of the new row is read.");
		Assert.That(keyless[2], Is.EqualTo("x"));
		changes.SetValue(changes.Rows.Single(), 2, "y");
		await _ApplyAsync(it, changes);
		Assert.That(_Rows(await _ExecuteAsync(it, "SELECT b FROM " + k)).Select(m => m[0]), Is.EqualTo(new[] { "y" }));
	}


	/// <summary>Tests that results of synonyms are edited in their table and results of views are read-only.</summary>
	[Test]
	public async Task Edit_SynonymsAndViews()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T", v = _Prefix + "_V", y = _Prefix + "_Y";
		_Drops.AddRange(["DROP SYNONYM " + y, "DROP VIEW " + v, "DROP TABLE " + t + " PURGE"]);
		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER PRIMARY KEY, txt VARCHAR2(10));\nINSERT INTO " + t + " VALUES (1, 'a');\n" +
								"CREATE VIEW " + v + " AS SELECT * FROM " + t + ";\nCREATE SYNONYM " + y + " FOR " + t + ";");

		SqlEditTarget target = await it.GetEditTargetAsync((await _ExecuteAsync(it, "SELECT * FROM " + y)).Tables.Single(), new SqlCatalogCache(p.Catalog));
		Assert.That(target.IsEditable, Is.True, target.RestrictionText);
		Assert.That(target.Tables.Single().Item.Name, Is.EqualTo(t));

		target = await it.GetEditTargetAsync((await _ExecuteAsync(it, "SELECT * FROM " + v)).Tables.Single(), new SqlCatalogCache(p.Catalog));
		Assert.That(target.Restriction, Is.EqualTo(SqlEditRestriction.VIEW));
		target = await it.GetEditTargetAsync((await _ExecuteAsync(it, "SELECT txt || 'x' FROM " + t)).Tables.Single(), new SqlCatalogCache(p.Catalog));
		Assert.That(target.Restriction, Is.EqualTo(SqlEditRestriction.EXPRESSION));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: OR3                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the statements that switch to a container.</summary>
	[Test]
	public void Container_Statement()
	{
		Assert.That(OracleProvider._GetContainerStatement("freepdb1"), Is.EqualTo("ALTER SESSION SET CONTAINER = FREEPDB1"));
		Assert.That(OracleProvider._GetContainerStatement(" CDB$ROOT "), Is.EqualTo("ALTER SESSION SET CONTAINER = CDB$ROOT"));
		Assert.That(OracleProvider._GetContainerStatement("My \"Pdb\""), Is.EqualTo("ALTER SESSION SET CONTAINER = \"My \"\"Pdb\"\"\""));
		Assert.That(DbProviders.Find("oracle")!.Settings.Select(m => m.Name), Does.Contain("Container"));
	}


	/// <summary>Tests that a closed provider only takes the container, in upper case unless it needs quotes.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Container_ChangeClosed()
	{
		OracleProvider p = new() { ServiceName = "FREE" };
		await p.ChangeContainerAsync("freepdb1");
		Assert.That(p.Container, Is.EqualTo("FREEPDB1"));
		await p.ChangeContainerAsync("my pdb");
		Assert.That(p.Container, Is.EqualTo("my pdb"));
		await p.ChangeContainerAsync(string.Empty);
		Assert.That(p.Container, Is.Empty);
		Assert.That(p.Supports(OracleCapabilities.CHANGE_CONTAINER), Is.True);
	}


	/// <summary>Tests which statements have a plan and how a typed EXPLAIN PLAN is read.</summary>
	[Test]
	public void Explain_Parse()
	{
		Assert.That(_OraclePlan._HasPlan("SELECT * FROM dual"), Is.True);
		Assert.That(_OraclePlan._HasPlan("with a as (select 1 x from dual) select * from a"), Is.True);
		Assert.That(_OraclePlan._HasPlan("MERGE INTO t USING s ON (t.id = s.id) WHEN MATCHED THEN UPDATE SET t.a = s.a"), Is.True);
		Assert.That(_OraclePlan._HasPlan("CREATE TABLE t AS SELECT * FROM s"), Is.True);
		Assert.That(_OraclePlan._HasPlan("CREATE UNIQUE INDEX i ON t (a)"), Is.True);
		Assert.That(_OraclePlan._HasPlan("CREATE TABLE t (id NUMBER)"), Is.False);
		Assert.That(_OraclePlan._HasPlan("BEGIN NULL; END;"), Is.False);

		Assert.That(_OraclePlan._ParseExplain("EXPLAIN PLAN FOR SELECT * FROM dual"), Is.EqualTo(((string?) null, "PLAN_TABLE", "SELECT * FROM dual")));
		Assert.That(_OraclePlan._ParseExplain("explain plan set statement_id = 'x1' into my_plans for select 1 from dual")?.Id, Is.EqualTo("x1"));
		Assert.That(_OraclePlan._ParseExplain("explain plan set statement_id = 'x1' into my_plans for select 1 from dual")?.Table, Is.EqualTo("my_plans"));
		Assert.That(_OraclePlan._ParseExplain("SELECT 1 FROM dual"), Is.Null);
	}


	/// <summary>Tests explaining statements: plans of queries and DML, an empty plan for PL/SQL, an error for a missing table;
	///          nothing is executed and the plan table is cleaned up.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Explain_Plan()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T";
		_Drops.Add("DROP TABLE " + t + " PURGE");
		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER PRIMARY KEY, a VARCHAR2(10))");
		Assert.That(it.CanExplain, Is.True);

		SqlRun run = new(string.Empty);
		await run.CollectAsync(it.ExecuteAsync("SELECT * FROM " + t + " WHERE id = 1;\nINSERT INTO " + t + " VALUES (1, 'a');\nBEGIN NULL; END;\n/\nSELECT * FROM " + _Prefix + "_MISSING",
											   new SqlExecutionOptions() { Explain = true, StopOnError = false }));
		SqlPlan[] plans = run.Results.OfType<SqlPlan>().ToArray();

		Assert.That(plans, Has.Length.EqualTo(3));
		Assert.That(plans[0].Nodes[0].Text, Does.StartWith("SELECT STATEMENT"));
		Assert.That(plans[0].Nodes[0].Properties.Select(m => m.Key), Does.Contain("Plan hash value"));
		Assert.That(plans[0].ToText(), Does.Contain("INDEX UNIQUE SCAN"));
		Assert.That(plans[1].Nodes[0].Text, Does.StartWith("INSERT STATEMENT"));
		Assert.That(plans[2].Nodes, Is.Empty);
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("ORA-00942"));

		Assert.That(_Rows(await _ExecuteAsync(it, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(0L).Or.EqualTo(0M));
		Assert.That(_Rows(await _ExecuteAsync(it, "SELECT COUNT(*) FROM plan_table WHERE statement_id LIKE 'RQOON\\_%' ESCAPE '\\'"))[0][0], Is.EqualTo(0L).Or.EqualTo(0M));
	}


	/// <summary>Tests that a typed EXPLAIN PLAN returns the plan and leaves it in the plan table.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Explain_Typed()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string id = _Prefix.ToLowerInvariant();
		_Drops.Add("DELETE FROM plan_table WHERE statement_id = '" + id + "'");

		SqlRun run = await _ExecuteAsync(it, "EXPLAIN PLAN SET STATEMENT_ID = '" + id + "' FOR SELECT * FROM dual");
		Assert.That(run.Results.OfType<SqlPlan>().Single().Nodes[0].Text, Does.StartWith("SELECT STATEMENT"));
		Assert.That(Convert.ToInt64(_Rows(await _ExecuteAsync(it, "SELECT COUNT(*) FROM plan_table WHERE statement_id = '" + id + "'"))[0][0]), Is.GreaterThan(0));
	}


	/// <summary>Tests the steps of actual plans: the actual values are properties, the top node has the SQL ID and steps whose
	///          estimated rows differ much from the actual rows have a warning.</summary>
	[Test]
	public void Explain_ActualBuild()
	{
		Assert.That(_OraclePlan._GetDeviation(1, 1, 5000), Is.Not.Null);
		Assert.That(_OraclePlan._GetDeviation(5000, 1, 3), Is.Not.Null);
		Assert.That(_OraclePlan._GetDeviation(10, 100, 1000), Is.Null, "Estimated rows are per start.");
		Assert.That(_OraclePlan._GetDeviation(1, 1, 50), Is.Null, "Small differences are no deviation.");
		Assert.That(_OraclePlan._GetDeviation(1000, 1, 1500), Is.Null);
		Assert.That(_OraclePlan._GetDeviation(1000, 0, 0), Is.Null, "Steps that have not been started have no deviation.");
		Assert.That(_OraclePlan._GetDeviation(null, 1, 1000), Is.Null);

		object?[] row(int id, int? parent, string op, string? options, string? name, long? rows, long starts, long actual) =>
			[id, parent, op, options, ((name is null) ? null : "APP"), name, null, null, 3L, rows, null, null, null, null, null, null, null, starts, actual, 1500L, 7L, 0L];

		List<SqlPlanNode> plan = _OraclePlan._Build([row(0, null, "SELECT STATEMENT", null, null, null, 1, 5000), row(1, 0, "TABLE ACCESS", "FULL", "T", 1, 1, 5000)], "APP", "abc123");
		SqlPlanNode top = plan.Single(), scan = top.Children.Single();
		Assert.That(top.Properties, Does.Contain(new KeyValuePair<string, object?>("SQL ID", "abc123")));
		Assert.That(top.Warning, Is.Null);
		Assert.That(scan.Text, Is.EqualTo("TABLE ACCESS FULL on T"));
		Assert.That(scan.Properties.Select(m => m.Key), Is.EqualTo(new[] { "Id", "Cost", "Rows", "Starts", "Actual rows", "Actual time (ms)", "Buffers", "Reads" }));
		Assert.That(scan.Properties.Single(m => m.Key == "Actual time (ms)").Value, Is.EqualTo(1.5m));
		Assert.That(scan.Warning, Is.Not.Null);
		Assert.That(new SqlPlan(null, plan).ToText(), Does.Contain("Reads: 0) -- "));

		Assert.That(_OraclePlan._Build([row(0, null, "SELECT STATEMENT", null, null, null, 1, 1)[..17]], "APP").Single().Properties.Select(m => m.Key), Has.No.Member("SQL ID"));
	}


	/// <summary>Tests explaining with the actual plan (<see cref="OracleOptions.ExplainAnalyze"/>): queries and DML are executed and
	///          rolled back, with and without an open transaction, the plan shows the actual values and the deviation of outdated
	///          statistics, the statistics level is restored and DDL returns the estimated plan with a notice.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Explain_Analyze()
	{
		OracleProvider p = await _OpenAsync();
		OracleOptions options = (OracleOptions) p.Descriptor.Options!;
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T", c = _Prefix + "_C";
		_Drops.AddRange(["DROP TABLE " + c + " PURGE", "DROP TABLE " + t + " PURGE"]);
		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER PRIMARY KEY, a VARCHAR2(10));\n" +
								"BEGIN DBMS_STATS.GATHER_TABLE_STATS(USER, '" + t + "'); END;\n/\n" +
								"INSERT INTO " + t + " SELECT level, 'x' FROM dual CONNECT BY level <= 5000");
		string level = (string) _Rows(await _ExecuteAsync(it, "SELECT value FROM v$parameter WHERE name = 'statistics_level'"))[0][0]!;

		options.ExplainAnalyze = true;
		try
		{
			SqlRun run = new(string.Empty);
			await run.CollectAsync(it.ExecuteAsync("SELECT * FROM " + t + " WHERE a = 'x'", new SqlExecutionOptions() { Explain = true }));
			SqlPlanNode top = run.Results.OfType<SqlPlan>().Single().Nodes[0];
			SqlPlanNode scan = top.Children.Single();
			Assert.That(run.Results.OfType<SqlMessage>(), Is.Empty);
			Assert.That(top.Properties.Select(m => m.Key), Does.Contain("SQL ID").And.Contain("Plan hash value"));
			Assert.That(scan.Text, Does.StartWith("TABLE ACCESS FULL"));
			Assert.That(Convert.ToInt64(scan.Properties.Single(m => m.Key == "Actual rows").Value), Is.EqualTo(5000));
			Assert.That(Convert.ToInt64(scan.Properties.Single(m => m.Key == "Starts").Value), Is.EqualTo(1));
			Assert.That(scan.Warning, Is.Not.Null, "The statistics say the table is empty.");

			run = new(string.Empty);
			await run.CollectAsync(it.ExecuteAsync("INSERT INTO " + t + " VALUES (-1, 'y');\nDELETE FROM " + t + " WHERE id <= 10", new SqlExecutionOptions() { Explain = true }));
			SqlPlan[] plans = run.Results.OfType<SqlPlan>().ToArray();
			Assert.That(plans, Has.Length.EqualTo(2));
			Assert.That(plans[0].Nodes[0].Text, Does.StartWith("INSERT STATEMENT"));
			Assert.That(plans[1].ToText(), Does.Contain("Actual rows: 10,"));
			Assert.That(p.Transaction, Is.Null);
			Assert.That(_Rows(await _ExecuteAsync(it, "SELECT COUNT(*), MIN(id) FROM " + t))[0], Is.EqualTo(new object?[] { 5000L, 1L }).Or.EqualTo(new object?[] { 5000M, 1M }));

			it.TransactionMode = SqlTransactionMode.MANUAL;
			await _ExecuteAsync(it, "DELETE FROM " + t + " WHERE id = 1");
			run = new(string.Empty);
			await run.CollectAsync(it.ExecuteAsync("DELETE FROM " + t + " WHERE id = 2", new SqlExecutionOptions() { Explain = true }));
			Assert.That(run.Results.OfType<SqlPlan>().Single().Nodes[0].Properties.Select(m => m.Key), Does.Contain("SQL ID"));
			Assert.That(p.Transaction, Is.Not.Null);
			Assert.That(_Rows(await _ExecuteAsync(it, "SELECT COUNT(*) FROM " + t + " WHERE id IN (1, 2)"))[0][0], Is.EqualTo(1L).Or.EqualTo(1M));
			await p.RollbackAsync();
			it.TransactionMode = SqlTransactionMode.AUTO_COMMIT;
			Assert.That(_Rows(await _ExecuteAsync(it, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(5000L).Or.EqualTo(5000M));

			run = new(string.Empty);
			await run.CollectAsync(it.ExecuteAsync("CREATE TABLE " + c + " AS SELECT * FROM " + t, new SqlExecutionOptions() { Explain = true }));
			Assert.That(run.Results.OfType<SqlMessage>().Single().Severity, Is.EqualTo(SqlMessageSeverity.INFO));
			Assert.That(run.Results.OfType<SqlPlan>().Single().ToText(), Does.Not.Contain("Starts"));
			Assert.That(_Rows(await _ExecuteAsync(it, "SELECT COUNT(*) FROM user_tables WHERE table_name = '" + c + "'"))[0][0], Is.EqualTo(0L).Or.EqualTo(0M));

			run = new(string.Empty);
			await run.CollectAsync(it.ExecuteAsync("SELECT * FROM " + _Prefix + "_MISSING", new SqlExecutionOptions() { Explain = true, StopOnError = false }));
			Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("ORA-00942"));
		}
		finally { options.ExplainAnalyze = false; }

		Assert.That(_Rows(await _ExecuteAsync(it, "SELECT value FROM v$parameter WHERE name = 'statistics_level'"))[0][0], Is.EqualTo(level));
	}


	/// <summary>Tests explaining with the actual plan as a user without access to <c>V$SQL_PLAN_STATISTICS_ALL</c>
	///          (<c>RQOON_TEST_ORACLE_ADMIN</c> creates the user): the estimated plan is returned with a notice and nothing is
	///          executed.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Explain_AnalyzeNoAccess()
	{
		OracleProvider p = await _OpenAdminAsync();
		if(_Odbc) { Assert.Ignore("Tested with ODP.NET."); }
		OracleOptions options = (OracleOptions) p.Descriptor.Options!;
		ISqlInterpreter it = p.CreateInterpreter();
		string user = _Prefix + "_U";
		_Drops.Add("DROP USER " + user + " CASCADE");
		await _ExecuteAsync(it, "CREATE USER " + user + " IDENTIFIED BY \"User pw 1\" QUOTA 1M ON users;\nGRANT CREATE SESSION, CREATE TABLE TO " + user);

		System.Data.Common.DbConnectionStringBuilder login = new() { ConnectionString = Environment.GetEnvironmentVariable(_ADMIN_VARIABLE)! };
		login["User Id"] = user;
		login["Password"] = "User pw 1";
		login.Remove("DBA Privilege");
		await using OracleProvider up = new() { EnhancedConnectionString = login.ConnectionString };
		await up.OpenAsync();
		ISqlInterpreter uit = up.CreateInterpreter();
		await _ExecuteAsync(uit, "CREATE TABLE t (id NUMBER)");

		options.ExplainAnalyze = true;
		try
		{
			SqlRun run = new(string.Empty);
			await run.CollectAsync(uit.ExecuteAsync("INSERT INTO t VALUES (1)", new SqlExecutionOptions() { Explain = true }));
			Assert.That(run.Results.OfType<SqlMessage>().Single().Text, Does.Contain("V$SQL_PLAN_STATISTICS_ALL"));
			Assert.That(run.Results.OfType<SqlPlan>().Single().Nodes[0].Text, Does.StartWith("INSERT STATEMENT"));
			Assert.That(run.Results.OfType<SqlPlan>().Single().ToText(), Does.Not.Contain("Starts"));
		}
		finally { options.ExplainAnalyze = false; }
		Assert.That(_Rows(await _ExecuteAsync(uit, "SELECT COUNT(*) FROM t"))[0][0], Is.EqualTo(0L).Or.EqualTo(0M));
	}


	/// <summary>Tests the statistics of a schema: a new table has none, gathering them fills rows, blocks and the index.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Statistics_Gather()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T", schema = (string) _Rows(await _ExecuteAsync(it, "SELECT USER FROM dual"))[0][0]!;
		_Drops.Add("DROP TABLE " + t + " PURGE");
		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER PRIMARY KEY, a VARCHAR2(100), b CLOB);\n" +
								"INSERT INTO " + t + " SELECT level, RPAD('x', 50, 'x'), 'y' FROM dual CONNECT BY level <= 500");

		OracleStatistics st = await OracleStatistics.LoadAsync(p.Catalog, schema);
		OracleTableStatistics table = st.Tables.Single(m => m.Name == t);
		Assert.That(st.Schema, Is.EqualTo(schema));
		Assert.That(table.Owner, Is.EqualTo(schema));
		Assert.That(table.TableSize, Is.GreaterThan(0));
		Assert.That(table.TotalSize, Is.GreaterThanOrEqualTo(table.TableSize));
		Assert.That(st.Indexes.Where(m => m.Table == t).Select(m => m.IsPrimary), Is.EqualTo(new[] { true }));

		await OracleStatistics.GatherAsync(p.Catalog, table);
		st = await OracleStatistics.LoadAsync(p.Catalog, schema);
		table = st.Tables.Single(m => m.Name == t);
		Assert.That(table.Rows, Is.EqualTo(500));
		Assert.That(table.LastAnalyzed, Is.Not.Null);
		Assert.That(table.Blocks, Is.GreaterThan(0));
		Assert.That(table.NeedsStatistics, Is.False);
		Assert.That(st.Indexes.Single(m => m.Table == t).DistinctKeys, Is.EqualTo(500));
		Assert.That(OracleStatistics.FormatSize(2048), Does.EndWith("kB"));
	}


	/// <summary>Tests the containers of a user who cannot switch: only the current container is listed.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Container_NoPrivilege()
	{
		OracleProvider p = await _OpenAsync();
		OracleContainers c = await p.Catalog.Items.OfType<OracleServerItem>().Single().LoadContainersAsync();
		if(c.CanSwitch) { Assert.Ignore("The user of " + _ENVIRONMENT_VARIABLE + " may switch containers."); }

		Assert.That(c.Names, Is.EqualTo(new[] { c.Current }));
	}


	/// <summary>Tests switching containers with a common user (<c>RQOON_TEST_ORACLE_CDB</c>): the main connection and new
	///          connections switch, a missing container leaves the provider in its container, an open transaction prevents the
	///          switch.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Container_Switch()
	{
		string? cs = Environment.GetEnvironmentVariable(_CDB_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _CDB_VARIABLE + " to the connection string of a common user with SET CONTAINER on the root."); }

		_Provider = new() { EnhancedConnectionString = cs! };
		OracleProvider p = _Provider;
		await p.OpenAsync();

		async Task<string> current(System.Data.Common.DbConnection connection)
		{
			await using System.Data.Common.DbCommand cmd = connection.CreateCommand();
			cmd.CommandText = "SELECT SYS_CONTEXT('USERENV', 'CON_NAME') FROM dual";
			return Convert.ToString(await cmd.ExecuteScalarAsync())!;
		}

		OracleContainers c = await p.Catalog.Items.OfType<OracleServerItem>().Single().LoadContainersAsync();
		Assert.That(c.CanSwitch, Is.True);
		Assert.That(c.Names, Does.Contain(OracleContainers.ROOT).And.Not.Contain(OracleContainers.SEED));
		string home = c.Current, other = c.Names.First(m => m != home);

		await p.ChangeContainerAsync(other.ToLowerInvariant());
		Assert.That(await current(p.Connection!), Is.EqualTo(other));
		await using(System.Data.Common.DbConnection cn = await p.OpenConnectionAsync()) { Assert.That(await current(cn), Is.EqualTo(other)); }
		Assert.That(p.Catalog.Items.OfType<OracleServerItem>().Single().Name, Is.EqualTo(other));

		await Assert.CatchAsync(() => p.ChangeContainerAsync("RQ_NO_SUCH_PDB"));
		Assert.That(p.State, Is.EqualTo(DbProviderState.OPEN));
		Assert.That(await current(p.Connection!), Is.EqualTo(other));

		await p.BeginTransactionAsync();
		await Assert.ThrowsAsync<InvalidOperationException>(() => p.ChangeContainerAsync(string.Empty));
		await p.RollbackAsync();

		await p.ChangeContainerAsync(string.Empty);
		Assert.That(await current(p.Connection!), Is.EqualTo(home));
	}


	/// <summary>Tests that reading the activity without access to <c>V$SESSION</c> fails with a message that names the needed
	///          rights.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Activity_NoAccess()
	{
		OracleProvider p = await _OpenAsync();
		try
		{
			await OracleActivity.LoadAsync(p.Catalog);
		}
		catch(UnauthorizedAccessException ex)
		{
			Assert.That(ex.Message, Does.Contain("V$SESSION"));
			return;
		}
		Assert.Ignore("The user of " + _ENVIRONMENT_VARIABLE + " may read V$SESSION.");
	}


	/// <summary>Tests the activity with a user who may read it (<c>RQOON_TEST_ORACLE_ADMIN</c>): a session that waits for a
	///          row is shown as blocked by the session that holds it, with its locks; cancelling ends the wait, killing ends the
	///          holder.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Activity_Blocking()
	{
		string? cs = Environment.GetEnvironmentVariable(_ADMIN_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ADMIN_VARIABLE + " to the connection string of a user with SELECT ANY DICTIONARY and ALTER SYSTEM."); }

		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string t = _Prefix + "_T";
		_Drops.Add("DROP TABLE " + t + " PURGE");
		await _ExecuteAsync(it, "CREATE TABLE " + t + " (id NUMBER PRIMARY KEY);\nINSERT INTO " + t + " VALUES (1)");

		await using OracleProvider admin = new() { EnhancedConnectionString = cs! };
		await admin.OpenAsync();

		async Task<int> sid(System.Data.Common.DbConnection connection)
		{
			await using System.Data.Common.DbCommand cmd = connection.CreateCommand();
			cmd.CommandText = "SELECT SYS_CONTEXT('USERENV', 'SID') FROM dual";
			return Convert.ToInt32(await cmd.ExecuteScalarAsync());
		}

		await using System.Data.Common.DbConnection holder = await p.OpenConnectionAsync(), waiter = await p.OpenConnectionAsync();
		int holderSid = await sid(holder), waiterSid = await sid(waiter);
		await using System.Data.Common.DbTransaction tx = await holder.BeginTransactionAsync();
		await using(System.Data.Common.DbCommand cmd = holder.CreateCommand())
		{
			cmd.Transaction = tx;
			cmd.CommandText = "UPDATE " + t + " SET id = id WHERE id = 1";
			await cmd.ExecuteNonQueryAsync();
		}

		await using System.Data.Common.DbCommand blocked = waiter.CreateCommand();
		blocked.CommandText = "UPDATE " + t + " SET id = id WHERE id = 1";
		Task<int> waiting = blocked.ExecuteNonQueryAsync();

		OracleActivity? activity = null;
		for(int i = 0; i < 50; i++)
		{
			activity = await OracleActivity.LoadAsync(admin.Catalog);
			if(activity.GetSession(waiterSid)?.BlockingSession == holderSid) { break; }
			await Task.Delay(200);
		}
		OracleSession w = activity!.GetSession(waiterSid)!, h = activity.GetSession(holderSid)!;
		Assert.That(w.BlockingSession, Is.EqualTo(holderSid));
		Assert.That(w.IsActive, Is.True);
		Assert.That(w.Event, Does.Contain("row lock contention"));
		Assert.That(w.WaitObject, Does.EndWith("." + t));
		Assert.That(activity.GetBlockingChain(waiterSid), Is.EqualTo(new[] { holderSid }));
		Assert.That(activity.BlockedCount, Is.GreaterThanOrEqualTo(1));
		Assert.That(h.TransactionStart, Is.Not.Null);
		Assert.That(activity.Locks.Where(m => (m.Sid == holderSid) && (m.LockType == "TX")).Select(m => m.IsBlocking), Does.Contain(true));
		Assert.That(activity.Locks.Where(m => (m.Sid == holderSid) && (m.LockType == "TM")).Select(m => m.Target), Does.Contain(h.Schema + "." + t).Or.Some.EndsWith("." + t));
		Assert.That(activity.Locks.Where(m => m.Sid == waiterSid).Select(m => m.Granted), Does.Contain(false));

		Assert.That(await OracleActivity.CancelQueryAsync(admin.Catalog, w), Is.True);
		Assert.That(async () => await waiting, Throws.Exception.With.Message.Contains("ORA-01013"));

		Assert.That(await OracleActivity.KillAsync(admin.Catalog, h), Is.True);
		for(int i = 0; (i < 50) && ((await OracleActivity.LoadAsync(admin.Catalog)).GetSession(holderSid)?.Serial == h.Serial); i++) { await Task.Delay(200); }
		Assert.That((await OracleActivity.LoadAsync(admin.Catalog)).GetSession(holderSid)?.Serial, Is.Not.EqualTo(h.Serial));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: OR4                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the statements of sequence definitions: CREATE with options, ALTER with the original name and RENAME last,
	///          and the errors.</summary>
	[Test]
	public void SequenceDefinition_Statements()
	{
		OracleSequenceDefinition s = new("HR", "S1") { Increment = 5, MaxValue = 1000, Cache = 0 };
		Assert.That(s.GetError(null), Is.Null);
		Assert.That(s.GetStatements(null).Single().Replace("\n", " "), Is.EqualTo("CREATE SEQUENCE HR.S1     INCREMENT BY 5     MAXVALUE 1000     NOCACHE"));

		OracleSequenceDefinition t = s.Clone();
		t.Name = "S2";
		t.Restart = 100;
		t.Cycle = true;
		IReadOnlyList<string> st = t.GetStatements(s);
		Assert.That(st, Has.Count.EqualTo(2));
		Assert.That(st[0], Does.StartWith("ALTER SEQUENCE HR.S1").And.Contain("RESTART START WITH 100").And.Contain("CYCLE"));
		Assert.That(st[1], Is.EqualTo("RENAME S1 TO S2"));
		Assert.That(s.GetStatements(s.Clone()), Is.Empty);

		t.MaxValue = null;
		Assert.That(t.GetError(s), Does.Contain("maximum"));
		t.MaxValue = 1000;
		t.Restart = 2000;
		Assert.That(t.GetError(s), Does.Contain("restart"));
		Assert.That(new OracleSequenceDefinition("HR", "S3") { Increment = 0 }.GetError(null), Does.Contain("increment"));
		Assert.That(new OracleSequenceDefinition("HR", "S3") { Cache = 1 }.GetError(null), Does.Contain("cache"));
	}


	/// <summary>Tests the errors and statements of index definitions: rebuild, ALTER INDEX and the errors of BITMAP, COMPRESS and
	///          constraint indexes.</summary>
	[Test]
	public void IndexDefinition_Statements()
	{
		OracleIndexDefinition i = new("HR", "I1", "HR", "EMP");
		Assert.That(i.GetError(null), Does.Contain("column"));
		i.Columns.Add(new("UPPER(NAME)", false));
		i.Columns.Add(new("ID", true));
		Assert.That(i.GetStatements(null).Single(), Is.EqualTo("CREATE INDEX HR.I1 ON HR.EMP (UPPER(NAME), ID DESC)"));

		OracleIndexDefinition j = i.Clone();
		j.Name = "I2";
		j.Visible = false;
		Assert.That(j.NeedsRebuild(i), Is.False);
		Assert.That(j.GetStatements(i), Is.EqualTo(new[] { "ALTER INDEX HR.I1 INVISIBLE", "ALTER INDEX HR.I1 RENAME TO I2" }));

		j.Unique = true;
		Assert.That(j.NeedsRebuild(i), Is.True);
		Assert.That(j.GetStatements(i)[0], Is.EqualTo("DROP INDEX HR.I1"));

		j.Bitmap = true;
		Assert.That(j.GetError(i), Does.Contain("unique"));
		j.Bitmap = false;
		j.Columns.RemoveAt(1);
		j.Compress = true;
		Assert.That(j.GetError(i), Does.Contain("two columns"));
	}


	/// <summary>Tests the statements of trigger definitions: CREATE OR REPLACE with events, columns, correlation names, WHEN and
	///          DISABLE; a changed state alone uses ALTER TRIGGER; the errors of views and conditions.</summary>
	[Test]
	public void TriggerDefinition_Statements()
	{
		OracleTriggerDefinition t = new("HR", "T1", "HR", "EMP") { OnUpdate = true, UpdateColumns = ["NAME"], ForEachRow = true, NewName = "N", When = "N.ID > 0",
																   Body = "BEGIN NULL; END;" };
		Assert.That(t.GetError(null), Is.Null);
		Assert.That(t.GetCreateStatement(), Is.EqualTo("CREATE OR REPLACE TRIGGER HR.T1\nBEFORE INSERT OR UPDATE OF NAME ON HR.EMP\nREFERENCING OLD AS OLD NEW AS N\nFOR EACH ROW\nWHEN (N.ID > 0)\nBEGIN NULL; END;"));

		OracleTriggerDefinition u = t.Clone();
		u.Enabled = false;
		Assert.That(u.GetStatements(t), Is.EqualTo(new[] { "ALTER TRIGGER HR.T1 DISABLE" }));
		u.Name = "T2";
		u.Body = "BEGIN :N.ID := 1; END;";
		IReadOnlyList<string> st = u.GetStatements(t);
		Assert.That(st[0], Does.StartWith("CREATE OR REPLACE TRIGGER HR.T1").And.Contain("\nDISABLE\n"));
		Assert.That(st[1], Is.EqualTo("ALTER TRIGGER HR.T1 RENAME TO T2"));

		u.ForEachRow = false;
		Assert.That(u.GetError(t), Does.Contain("row triggers"));
		Assert.That(new OracleTriggerDefinition("HR", "T3", "HR", "V", true) { UpdateColumns = ["A"], OnUpdate = true }.GetError(null), Does.Contain("views"));
		Assert.That(new OracleTriggerDefinition("HR", "T3", "HR", "V", true).GetCreateStatement(), Does.StartWith("CREATE OR REPLACE TRIGGER HR.T3\nINSTEAD OF INSERT ON HR.V\n"));
	}


	/// <summary>Tests source definitions without a database: the template, the name of a new unit, a slash at the end and the
	///          check of the unit that a statement creates.</summary>
	[Test]
	public void SourceDefinition_Statements()
	{
		OracleSourceDefinition f = new("FUNCTION", "HR", "NEW_FUNCTION");
		Assert.That(f.IsNew, Is.True);
		Assert.That(f.GetError(null), Is.Null);
		f.Source = "CREATE OR REPLACE FUNCTION hr.calc RETURN NUMBER IS BEGIN RETURN 1; END;\n/\n";
		Assert.That(f.Name, Is.EqualTo("CALC"));
		Assert.That(f.GetStatements(null), Is.EqualTo(new[] { "CREATE OR REPLACE FUNCTION hr.calc RETURN NUMBER IS BEGIN RETURN 1; END;" }));
		f.Source = "CREATE OR REPLACE FUNCTION scott.calc RETURN NUMBER IS BEGIN RETURN 1; END;";
		Assert.That(f.GetError(null), Does.Contain("HR"));
		f.Source = "CREATE OR REPLACE PROCEDURE hr.calc IS BEGIN NULL; END;";
		Assert.That(f.GetError(null), Does.Contain("FUNCTION"));

		OracleSourceDefinition p = new("PACKAGE", "HR", "PK");
		Assert.That(p.HasBody, Is.True);
		Assert.That(p.Body, Does.StartWith("CREATE OR REPLACE PACKAGE BODY HR.PK"));
		p.Body = "CREATE OR REPLACE PACKAGE BODY hr.other IS END;";
		Assert.That(p.GetError(null), Does.Contain("PACKAGE BODY"));
		Assert.That(() => new OracleSourceDefinition("TRIGGER", "HR", "X"), Throws.ArgumentException);
	}


	/// <summary>Tests sequences in the database: creating, reading with the default limits, changing, renaming and a failing
	///          change.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Sequence_LoadAndChange()
	{
		OracleProvider p = await _OpenAsync();
		string user = await ((OracleCatalog) p.Catalog).GetCurrentSchemaAsync(), s = _Prefix + "_S", s2 = _Prefix + "_S2";
		_Drops.AddRange(["DROP SEQUENCE " + s, "DROP SEQUENCE " + s2]);
		CatalogBase cat = (CatalogBase) p.Catalog;

		await cat.ExecuteScriptAsync(new OracleSequenceDefinition(user, s) { Increment = 5, MaxValue = 1000, Cache = 0 }.GetStatements(null));
		OracleSequenceDefinition l = (await OracleSequenceDefinition.LoadAsync(cat, user, s))!;
		Assert.That((l.Increment, l.MinValue, l.MaxValue, l.Cache, l.CanRename, l.ReadOnlyReason), Is.EqualTo((5m, (decimal?) null, (decimal?) 1000m, 0, true, (string?) null)));
		Assert.That(l.GetStatements(l), Is.Empty);

		OracleSequenceDefinition c = l.Clone();
		c.Name = s2;
		c.Cache = 20;
		c.Restart = 100;
		c.Cycle = true;
		await cat.ExecuteScriptAsync(c.GetStatements(l));
		l = (await OracleSequenceDefinition.LoadAsync(cat, user, s2))!;
		Assert.That((l.Cache, l.Cycle, l.LastNumber), Is.EqualTo((20, true, (decimal?) 100m)));
		Assert.That(await OracleSequenceDefinition.LoadAsync(cat, user, s), Is.Null);

		OracleSequenceDefinition d = new(user, s) { Increment = -1 };
		await cat.ExecuteScriptAsync(d.GetStatements(null));
		l = (await OracleSequenceDefinition.LoadAsync(cat, user, s))!;
		Assert.That((l.MinValue, l.MaxValue), Is.EqualTo(((decimal?) null, (decimal?) null)));
	}


	/// <summary>Tests synonyms, views and materialized views in the database: reading, changing, renaming, a view with
	///          compilation errors and the rebuild of a materialized view.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Views_LoadAndChange()
	{
		OracleProvider p = await _OpenAsync();
		string user = await ((OracleCatalog) p.Catalog).GetCurrentSchemaAsync(), t = _Prefix + "_T", y = _Prefix + "_Y", v = _Prefix + "_V", v2 = _Prefix + "_V2", m = _Prefix + "_M";
		_Drops.AddRange(["DROP SYNONYM " + y, "DROP VIEW " + v, "DROP VIEW " + v2, "DROP MATERIALIZED VIEW " + m, "DROP TABLE " + t + " PURGE"]);
		CatalogBase cat = (CatalogBase) p.Catalog;
		await cat.ExecuteScriptAsync(["CREATE TABLE " + t + " (id NUMBER PRIMARY KEY, a VARCHAR2(10))"]);

		await cat.ExecuteScriptAsync(new OracleSynonymDefinition(user, y) { TargetName = t }.GetStatements(null));
		OracleSynonymDefinition sl = (await OracleSynonymDefinition.LoadAsync(cat, user, y))!;
		Assert.That(sl.SqlTarget, Is.EqualTo(user + "." + t).Or.EqualTo(t));

		await cat.ExecuteScriptAsync(new OracleViewDefinition(user, v) { Query = "SELECT id, a FROM " + t + " WHERE id > 0", CheckOption = true, Comment = "c" }.GetStatements(null));
		OracleViewDefinition vl = (await OracleViewDefinition.LoadAsync(cat, user, v))!;
		Assert.That((vl.Query, vl.CheckOption, vl.ReadOnly, vl.Comment), Is.EqualTo(("SELECT id, a FROM " + t + " WHERE id > 0", true, false, (string?) "c")));
		Assert.That(vl.GetStatements(vl), Is.Empty);

		OracleViewDefinition vc = vl.Clone();
		vc.Name = v2;
		vc.CheckOption = false;
		vc.ReadOnly = true;
		vc.Comment = null;
		await cat.ExecuteScriptAsync(vc.GetStatements(vl));
		vl = (await OracleViewDefinition.LoadAsync(cat, user, v2))!;
		Assert.That((vl.ReadOnly, vl.CheckOption, vl.Comment), Is.EqualTo((true, false, (string?) null)));

		OracleViewDefinition bad = new(user, v) { Query = "SELECT nope FROM " + _Prefix + "_MISSING", Force = true };
		OracleCompilationException e = (await Assert.ThrowsAsync<OracleCompilationException>(() => cat.ExecuteScriptAsync(bad.GetStatements(null))))!;
		Assert.That(e.Errors[0].Text, Does.Contain("ORA-00942"));

		await cat.ExecuteScriptAsync(new OracleMaterializedViewDefinition(user, m) { Query = "SELECT id, a FROM " + t, RefreshMethod = OracleMaterializedViewDefinition.COMPLETE }.GetStatements(null));
		OracleMaterializedViewDefinition ml = (await OracleMaterializedViewDefinition.LoadAsync(cat, user, m))!;
		Assert.That((ml.RefreshMethod, ml.RefreshMode, ml.BuildImmediate), Is.EqualTo((OracleMaterializedViewDefinition.COMPLETE, OracleMaterializedViewDefinition.DEMAND, true)));
		OracleMaterializedViewDefinition mc = ml.Clone();
		mc.Query = "SELECT id FROM " + t;
		mc.QueryRewrite = true;
		Assert.That(mc.NeedsRebuild(ml), Is.True);
		await cat.ExecuteScriptAsync(mc.GetStatements(ml));
		ml = (await OracleMaterializedViewDefinition.LoadAsync(cat, user, m))!;
		Assert.That((ml.Query, ml.QueryRewrite), Is.EqualTo(("SELECT id FROM " + t, true)));
	}


	/// <summary>Tests indexes and triggers in the database: a function-based index with a descending column, ALTER INDEX, the
	///          rebuild, constraint indexes, row triggers with columns and correlation names, FOLLOWS, INSTEAD OF triggers and
	///          compound triggers.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task IndexesTriggers_LoadAndChange()
	{
		OracleProvider p = await _OpenAsync();
		string user = await ((OracleCatalog) p.Catalog).GetCurrentSchemaAsync(), t = _Prefix + "_T", v = _Prefix + "_V", i = _Prefix + "_I", i2 = _Prefix + "_I2", g = _Prefix + "_G";
		_Drops.AddRange(["DROP VIEW " + v, "DROP TABLE " + t + " PURGE"]);
		CatalogBase cat = (CatalogBase) p.Catalog;
		await cat.ExecuteScriptAsync(["CREATE TABLE " + t + " (id NUMBER CONSTRAINT " + _Prefix + "_PK PRIMARY KEY, a VARCHAR2(10), b NUMBER)",
									  "CREATE VIEW " + v + " AS SELECT id, a FROM " + t]);

		OracleIndexDefinition d = new(user, i, user, t);
		d.Columns.Add(new("UPPER(a)", false));
		d.Columns.Add(new("b", true));
		await cat.ExecuteScriptAsync(d.GetStatements(null));
		OracleIndexDefinition l = (await OracleIndexDefinition.LoadAsync(cat, user, i))!;
		Assert.That(l.Columns, Is.EqualTo(new OracleIndexColumn[] { new("UPPER(\"A\")", false), new("B", true) }));
		Assert.That(l.GetStatements(l), Is.Empty);

		OracleIndexDefinition c = l.Clone();
		c.Name = i2;
		c.Visible = false;
		c.Compress = true;
		await cat.ExecuteScriptAsync(c.GetStatements(l));
		l = (await OracleIndexDefinition.LoadAsync(cat, user, i2))!;
		Assert.That((l.Visible, l.Compress), Is.EqualTo((false, true)));

		c = l.Clone();
		c.Unique = true;
		c.Compress = false;
		c.Columns.RemoveAt(0);
		await cat.ExecuteScriptAsync(c.GetStatements(l));
		l = (await OracleIndexDefinition.LoadAsync(cat, user, i2))!;
		Assert.That((l.Unique, l.Columns.Count), Is.EqualTo((true, 1)));

		OracleIndexDefinition pk = (await OracleIndexDefinition.LoadAsync(cat, user, _Prefix + "_PK"))!;
		Assert.That(pk.Constraint, Is.EqualTo(_Prefix + "_PK"));
		OracleIndexDefinition pk2 = pk.Clone();
		pk2.Unique = false;
		Assert.That(pk2.GetError(pk), Does.Contain(_Prefix + "_PK"));

		OracleTriggerDefinition tr = new(user, g, user, t) { OnUpdate = true, UpdateColumns = ["A", "B"], ForEachRow = true, NewName = "NN", When = "nn.id > 0",
															 Body = "BEGIN\n  :nn.a := UPPER(:nn.a);\nEND;" };
		await cat.ExecuteScriptAsync(tr.GetStatements(null));
		OracleTriggerDefinition tl = (await OracleTriggerDefinition.LoadAsync(cat, user, g))!;
		Assert.That((tl.Timing, tl.OnInsert, tl.OnUpdate, tl.OnDelete, tl.ForEachRow, tl.NewName, tl.When, tl.Enabled, tl.ReadOnlyReason),
					Is.EqualTo((OracleTriggerDefinition.BEFORE, true, true, false, true, "NN", (string?) "nn.id > 0", true, (string?) null)));
		Assert.That(tl.UpdateColumns, Is.EqualTo(new[] { "A", "B" }));
		Assert.That(tl.GetStatements(tl), Is.Empty);

		OracleTriggerDefinition tc = tl.Clone();
		tc.Enabled = false;
		await cat.ExecuteScriptAsync(tc.GetStatements(tl));
		Assert.That((await OracleTriggerDefinition.LoadAsync(cat, user, g))!.Enabled, Is.False);

		await cat.ExecuteScriptAsync(["CREATE TRIGGER " + g + "2 BEFORE INSERT ON " + t + " FOR EACH ROW FOLLOWS " + g + " BEGIN NULL; END;"]);
		tl = (await OracleTriggerDefinition.LoadAsync(cat, user, g + "2"))!;
		Assert.That(tl.Follows, Is.EqualTo(new[] { user + "." + g }));
		tc = tl.Clone();
		tc.OnDelete = true;
		await cat.ExecuteScriptAsync(tc.GetStatements(tl));
		Assert.That((await OracleTriggerDefinition.LoadAsync(cat, user, g + "2"))!.Follows, Is.EqualTo(new[] { user + "." + g }));

		OracleTriggerDefinition iv = new(user, g + "3", user, v, true) { Body = "BEGIN INSERT INTO " + t + " (id, a) VALUES (:new.id, :new.a); END;" };
		await cat.ExecuteScriptAsync(iv.GetStatements(null));
		tl = (await OracleTriggerDefinition.LoadAsync(cat, user, g + "3"))!;
		Assert.That((tl.IsView, tl.Timing, tl.ForEachRow), Is.EqualTo((true, OracleTriggerDefinition.INSTEAD_OF, true)));

		OracleTriggerDefinition bad = new(user, g + "4", user, t) { Body = "BEGIN nope; END;" };
		await Assert.ThrowsAsync<OracleCompilationException>(() => cat.ExecuteScriptAsync(bad.GetStatements(null)));

		await cat.ExecuteScriptAsync(["CREATE TRIGGER " + g + "5 FOR INSERT ON " + t + " COMPOUND TRIGGER BEFORE STATEMENT IS BEGIN NULL; END BEFORE STATEMENT; END;"]);
		Assert.That((await OracleTriggerDefinition.LoadAsync(cat, user, g + "5"))!.ReadOnlyReason, Is.Not.Null);
	}


	/// <summary>Tests the sources of functions and packages in the database: reading with the qualified name, compilation errors,
	///          compiling the body after a changed specification and dropping the body.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Source_LoadAndChange()
	{
		OracleProvider p = await _OpenAsync();
		string user = await ((OracleCatalog) p.Catalog).GetCurrentSchemaAsync(), f = _Prefix + "_F", k = _Prefix + "_K";
		_Drops.AddRange(["DROP FUNCTION " + f, "DROP PACKAGE " + k]);
		CatalogBase cat = (CatalogBase) p.Catalog;

		OracleSourceDefinition d = new("FUNCTION", user, f);
		await cat.ExecuteScriptAsync(d.GetStatements(null));
		OracleSourceDefinition l = (await OracleSourceDefinition.LoadAsync(cat, "FUNCTION", user, f))!;
		Assert.That(l.IsNew, Is.False);
		Assert.That(l.Source, Does.StartWith("CREATE OR REPLACE FUNCTION " + user + "." + f));
		Assert.That(l.GetStatements(l), Is.Empty);

		OracleSourceDefinition c = l.Clone();
		c.Source = l.Source.Replace("RETURN NULL", "RETURN nope");
		OracleCompilationException e = (await Assert.ThrowsAsync<OracleCompilationException>(() => cat.ExecuteScriptAsync(c.GetStatements(l))))!;
		Assert.That(e.Errors[0].Text, Does.Contain("PLS-00201"));

		OracleSourceDefinition pk = new("PACKAGE", user, k)
		{
			Source = "CREATE OR REPLACE PACKAGE " + k + " IS\n  FUNCTION a RETURN NUMBER;\nEND;",
			Body = "CREATE OR REPLACE PACKAGE BODY " + k + " IS\n  FUNCTION a RETURN NUMBER IS BEGIN RETURN 1; END;\nEND;"
		};
		Assert.That(pk.GetError(null), Does.Contain(user));
		pk.Source = "CREATE OR REPLACE PACKAGE " + user + "." + k + " IS\n  FUNCTION a RETURN NUMBER;\nEND;";
		pk.Body = "CREATE OR REPLACE PACKAGE BODY " + user + "." + k + " IS\n  FUNCTION a RETURN NUMBER IS BEGIN RETURN 1; END;\nEND;";
		Assert.That(pk.GetError(null), Is.Null);
		await cat.ExecuteScriptAsync(pk.GetStatements(null));
		OracleSourceDefinition pl = (await OracleSourceDefinition.LoadAsync(cat, "PACKAGE", user, k))!;
		Assert.That(pl.Body, Does.StartWith("CREATE OR REPLACE PACKAGE BODY " + user + "." + k));

		OracleSourceDefinition pc = pl.Clone();
		pc.Source = pl.Source.Replace("END;", "  FUNCTION b RETURN NUMBER;\nEND;");
		IReadOnlyList<string> st = pc.GetStatements(pl);
		Assert.That(st[1], Is.EqualTo("ALTER PACKAGE " + user + "." + k + " COMPILE BODY"));
		e = (await Assert.ThrowsAsync<OracleCompilationException>(() => cat.ExecuteScriptAsync(st)))!;
		Assert.That(e.Message, Does.Contain("compiled with errors"));

		pc = pl.Clone();
		pc.Body = null;
		await cat.ExecuteScriptAsync(pc.GetStatements(pl));
		Assert.That((await OracleSourceDefinition.LoadAsync(cat, "PACKAGE", user, k))!.Body, Is.Null);
	}


	/// <summary>Tests the statements of table definitions: CREATE TABLE with constraints and comments, the order of the ALTER
	///          statements of an existing table, ON NULL defaults and the errors.</summary>
	[Test]
	public void TableDefinition_Statements()
	{
		OracleTableDefinition t = new("HR", "T1") { Comment = "c" };
		t.Columns.Add(new("ID", "NUMBER") { Identity = OracleColumnDefinition.ALWAYS });
		t.Columns.Add(new("A", "NUMBER(5)") { Default = "0", NotNull = true, Comment = "a" });
		t.Columns.Add(new("V", "") { Expression = "A * 2" });
		t.PrimaryKey = new OraclePrimaryKey(["ID"], "T1_PK");
		t.Checks.Add(new OracleCheckConstraint("A >= 0") { Enabled = false });
		t.ForeignKeys.Add(new OracleForeignKey(["A"], "HR.P", null, "T1_FK") { OnDelete = OracleForeignKey.SET_NULL });
		Assert.That(t.GetError(null), Is.Null);

		IReadOnlyList<string> st = t.GetStatements(null);
		Assert.That(st, Has.Count.EqualTo(3));
		Assert.That(st[0].Replace("\n", " "), Is.EqualTo("CREATE TABLE HR.T1 (     ID NUMBER GENERATED ALWAYS AS IDENTITY,     A NUMBER(5) DEFAULT 0 NOT NULL,     " +
														  "V GENERATED ALWAYS AS (A * 2) VIRTUAL,     CONSTRAINT T1_PK PRIMARY KEY (ID),     CHECK (A >= 0) DISABLE,     " +
														  "CONSTRAINT T1_FK FOREIGN KEY (A) REFERENCES HR.P ON DELETE SET NULL )"));
		Assert.That(st[1], Is.EqualTo("COMMENT ON TABLE HR.T1 IS 'c'"));
		Assert.That(st[2], Is.EqualTo("COMMENT ON COLUMN HR.T1.A IS 'a'"));

		// as read from the database
		OracleTableDefinition o = t.Clone();
		for(int i = 0; i < o.Columns.Count; i++) { o.Columns[i]._Number = (i + 1); }
		o.PrimaryKey!.OriginalName = "T1_PK";
		o.Checks[0].Name = null;
		o.Checks[0].OriginalName = "SYS_C001";
		o.ForeignKeys[0].OriginalName = "T1_FK";
		Assert.That(o.GetStatements(o.Clone()), Is.Empty);

		OracleTableDefinition c = o.Clone();
		c.Name = "T2";
		c.RenameColumn(c.Columns[1], "B");
		c.Columns[1].Default = "ON NULL 1";
		c.Columns[1].Type = "number( 5 )";
		c.Columns[0].Identity = null;
		c.Columns.RemoveAt(2);
		c.Columns.Add(new("D", "DATE") { Default = "SYSDATE" });
		c.Checks[0].Enabled = true;
		c.ForeignKeys[0].OnDelete = null;
		c.PrimaryKey!.Name = "T2_PK";
		c.Uniques.Add(new OracleUniqueConstraint(["B", "D"]));
		Assert.That(c.GetError(o), Is.Null);
		Assert.That(c.ForeignKeys[0].Columns, Is.EqualTo(new[] { "B" }));

		st = c.GetStatements(o);
		Assert.That(st, Is.EqualTo(new[]
		{
			"ALTER TABLE HR.T1 DROP CONSTRAINT T1_FK",
			"ALTER TABLE HR.T1 DROP (V)",
			"ALTER TABLE HR.T1 RENAME COLUMN A TO B",
			"ALTER TABLE HR.T1 RENAME CONSTRAINT T1_PK TO T2_PK",
			"ALTER TABLE HR.T1 MODIFY ID DROP IDENTITY",
			"ALTER TABLE HR.T1 MODIFY (B DEFAULT ON NULL 1)",
			"ALTER TABLE HR.T1 ADD (D DATE DEFAULT SYSDATE)",
			"ALTER TABLE HR.T1 ADD UNIQUE (B, D)",
			"ALTER TABLE HR.T1 ADD CONSTRAINT T1_FK FOREIGN KEY (B) REFERENCES HR.P",
			"ALTER TABLE HR.T1 ENABLE CONSTRAINT SYS_C001",
			"ALTER TABLE HR.T1 RENAME TO T2"
		}));

		// ON NULL to a plain default: NOT NULL is set again in a second statement (ORA-01442)
		OracleTableDefinition n = c.Clone();
		n.Columns[1]._Number = 2;
		OracleTableDefinition m = n.Clone();
		m.Columns[1].Default = "2";
		Assert.That(m.GetStatements(n).Where(s => s.Contains("MODIFY")), Is.EqualTo(new[] { "ALTER TABLE HR.T2 MODIFY (B DEFAULT 2)", "ALTER TABLE HR.T2 MODIFY (B NOT NULL)" }));

		OracleTableDefinition e = o.Clone();
		e.Columns.Reverse();
		Assert.That(e.GetError(o), Does.Contain("order"));
		e = o.Clone();
		e.Columns[1].Identity = OracleColumnDefinition.BY_DEFAULT;
		e.Columns[1].Default = null;
		Assert.That(e.GetError(o), Does.Contain("identity"));
		e = o.Clone();
		e.Columns[2].Expression = null;
		e.Columns[2].Type = "NUMBER";
		Assert.That(e.GetError(o), Does.Contain("virtual"));
		e = o.Clone();
		e.Columns.Add(new("ID", "NUMBER"));
		Assert.That(e.GetError(o), Does.Contain("more than once"));
		e = o.Clone();
		e.ForeignKeys[0].Columns = ["X"];
		Assert.That(e.GetError(o), Does.Contain("X"));
		e = o.Clone();
		e.ForeignKeys[0].ReferencedColumns = ["P1", "P2"];
		Assert.That(e.GetError(o), Does.Contain("referenced columns"));
	}


	/// <summary>Tests tables in the database: creating a table with constraints, reading it, changing columns and constraints
	///          and renaming it, and a read-only partitioned table.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Table_LoadAndChange()
	{
		OracleProvider p = await _OpenAsync();
		string user = await ((OracleCatalog) p.Catalog).GetCurrentSchemaAsync(), parent = _Prefix + "_TP", t = _Prefix + "_TT", t2 = _Prefix + "_TT2", part = _Prefix + "_TX";
		_Drops.AddRange(["DROP TABLE " + t + " PURGE", "DROP TABLE " + t2 + " PURGE", "DROP TABLE " + parent + " PURGE", "DROP TABLE " + part + " PURGE"]);
		CatalogBase cat = (CatalogBase) p.Catalog;

		OracleTableDefinition pd = new(user, parent);
		pd.Columns.Add(new("ID", "NUMBER(10)") { Identity = OracleColumnDefinition.BY_DEFAULT_ON_NULL });
		pd.PrimaryKey = new OraclePrimaryKey(["ID"]);
		await cat.ExecuteScriptAsync(pd.GetStatements(null));

		OracleTableDefinition d = new(user, t) { Comment = "child" };
		d.Columns.Add(new("ID", "NUMBER") { NotNull = true });
		d.Columns.Add(new("PARENT_ID", "NUMBER(10)"));
		d.Columns.Add(new("QTY", "NUMBER(5,2)") { Default = "ON NULL 1" });
		d.Columns.Add(new("TWICE", "") { Expression = "QTY * 2" });
		d.Columns.Add(new("OLD", "DATE") { Default = "SYSDATE" });
		d.Columns.Add(new("NOTE", "VARCHAR2(100)") { Comment = "note" });
		d.PrimaryKey = new OraclePrimaryKey(["ID"]);
		d.Checks.Add(new OracleCheckConstraint("QTY >= 0", t + "_CK"));
		d.ForeignKeys.Add(new OracleForeignKey(["PARENT_ID"], _OracleDefinitions._Qualify(user, parent), null, t + "_FK") { OnDelete = OracleForeignKey.CASCADE });
		await cat.ExecuteScriptAsync(d.GetStatements(null));

		OracleTableDefinition l = (await OracleTableDefinition.LoadAsync(cat, user, t))!;
		Assert.That(l.ReadOnlyReason, Is.Null);
		Assert.That(l.Columns.Select(m => m.Name), Is.EqualTo(new[] { "ID", "PARENT_ID", "QTY", "TWICE", "OLD", "NOTE" }));
		Assert.That((l.Columns[2].Default, l.Columns[2].NotNull, l.Columns[3].Expression, l.Columns[5].Comment, l.Comment),
					Is.EqualTo(("ON NULL 1", true, "\"QTY\"*2", "note", "child")));
		Assert.That((l.PrimaryKey!.Name, l.PrimaryKey.OriginalName is not null, l.Checks.Single().Name), Is.EqualTo(((string?) null, true, t + "_CK")));
		Assert.That((l.ForeignKeys.Single().ReferencedColumns.Single(), l.ForeignKeys[0].OnDelete), Is.EqualTo(("ID", OracleForeignKey.CASCADE)));
		Assert.That(l.Clone().GetStatements(l), Is.Empty);
		Assert.That((await OracleTableDefinition.LoadAsync(cat, user, parent))!.Columns[0].Identity, Is.EqualTo(OracleColumnDefinition.BY_DEFAULT_ON_NULL));

		OracleTableDefinition c = l.Clone();
		c.RenameColumn(c.Columns[1], "PID");
		c.Columns[2].Default = "2";
		c.Columns[3].Expression = "QTY * 3";
		c.Columns.RemoveAt(4);
		c.Columns[4].Type = "VARCHAR2(200)";
		c.Columns.Add(new("EXTRA", "NUMBER") { Default = "0" });
		c.Checks[0].Expression = "QTY >= 1";
		c.ForeignKeys[0].Name = t + "_PFK";
		c.ForeignKeys[0].Enabled = false;
		c.PrimaryKey!.Name = t + "_PK";
		c.Uniques.Add(new OracleUniqueConstraint(["PID", "EXTRA"], t + "_UK"));
		c.Name = t2;
		Assert.That(c.GetError(l), Is.Null);
		await cat.ExecuteScriptAsync(c.GetStatements(l));

		Assert.That(await OracleTableDefinition.LoadAsync(cat, user, t), Is.Null);
		l = (await OracleTableDefinition.LoadAsync(cat, user, t2))!;
		Assert.That(l.Columns.Select(m => m.Name), Is.EqualTo(new[] { "ID", "PID", "QTY", "TWICE", "NOTE", "EXTRA" }));
		Assert.That((l.Columns[2].Default, l.Columns[2].NotNull, l.Columns[3].Expression, l.Columns[4].Type), Is.EqualTo(("2", true, "\"QTY\"*3", "VARCHAR2(200)")));
		Assert.That((l.PrimaryKey!.Name, l.Uniques.Single().Columns.Count, l.Checks.Single().Expression), Is.EqualTo((t + "_PK", 2, "QTY >= 1")));
		Assert.That((l.ForeignKeys.Single().Name, l.ForeignKeys[0].Enabled, l.ForeignKeys[0].Columns.Single()), Is.EqualTo((t + "_PFK", false, "PID")));
		Assert.That(l.Clone().GetStatements(l), Is.Empty);

		// a change that fails after a renamed constraint and a new column: the next statements only add the check
		c = l.Clone();
		c.PrimaryKey!.Name = t + "_PK2";
		c.Columns.Add(new("LATE", "NUMBER"));
		c.Checks.Add(new OracleCheckConstraint("nope > 0"));
		Assert.That(async () => await cat.ExecuteScriptAsync(c.GetStatements(l)), Throws.Exception);
		OracleTableDefinition r = (await OracleTableDefinition.LoadAsync(cat, user, t2))!;
		Assert.That((r.PrimaryKey!.Name, r.Columns.Last().Name), Is.EqualTo((t + "_PK2", "LATE")));
		c.Rebase(r);
		c.Checks[1].Expression = "LATE > 0";
		Assert.That(c.GetStatements(r), Is.EqualTo(new[] { "ALTER TABLE " + r.QualifiedName + " ADD CHECK (LATE > 0)" }));

		await cat.ExecuteScriptAsync(["CREATE TABLE " + part + " (id NUMBER) PARTITION BY HASH (id) PARTITIONS 2"]);
		Assert.That((await OracleTableDefinition.LoadAsync(cat, user, part))!.ReadOnlyReason, Does.Contain("partitioned"));
	}


	/// <summary>Tests the contexts of the prefixes that the editors give the auto completion of their fields: data types,
	///          defaults, columns of a common table expression with the columns of the table editor, and tables.</summary>
	[Test]
	public void EditorCompletion_Prefixes()
	{
		SqlCompletionContext _Analyze(string prefix, string text)
		{
			return SqlCompletionAnalyzer.Analyze(new SqlDocument(OracleLanguage.Instance, prefix + text), (prefix + text).Length);
		}

		Assert.That(_Analyze("CREATE TABLE T (C ", "VARCH").Kinds, Is.EqualTo(SqlCompletionKinds.DATA_TYPES));
		Assert.That(_Analyze("SELECT ", "SYS").Kinds.HasFlag(SqlCompletionKinds.FUNCTIONS), Is.True);
		Assert.That(_Analyze("SELECT * FROM ", "RQ").Kinds.HasFlag(SqlCompletionKinds.TABLES), Is.True);

		SqlCompletionContext c = _Analyze("WITH \"New t\" AS (SELECT NULL AS ID, NULL AS \"Qty\" FROM DUAL) SELECT * FROM \"New t\" WHERE ", "ID, Q");
		Assert.That(c.Kinds.HasFlag(SqlCompletionKinds.COLUMNS), Is.True);
		Assert.That(c.Tables.Single().Columns, Is.EqualTo(new[] { "ID", "Qty" }));
		Assert.That(_Analyze("SELECT * FROM HR.EMP NEW, HR.EMP OLD WHERE ", "NEW.").Qualifier, Is.EqualTo(new[] { "NEW" }));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: OR5                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests sizes as they are written in SQL.</summary>
	[Test]
	public void Security_Sizes()
	{
		Assert.That(OracleSecurity.FormatSize(100L << 20), Is.EqualTo("100M"));
		Assert.That(OracleSecurity.FormatSize(3L << 30), Is.EqualTo("3G"));
		Assert.That(OracleSecurity.FormatSize(8193), Is.EqualTo("8193"));
		Assert.That(OracleSecurity.ParseSize(" 64k "), Is.EqualTo(65536));
		Assert.That(OracleSecurity.ParseSize("2 G"), Is.EqualTo(2L << 30));
		Assert.That(OracleSecurity.ParseSize("12"), Is.EqualTo(12));
		Assert.That(OracleSecurity.ParseSize("1.5M"), Is.Null);
		Assert.That(OracleSecurity.ParseSize("-1"), Is.Null);
		Assert.That(OracleSecurity.ParseSize(""), Is.Null);
	}


	/// <summary>Tests the statements of user and role definitions: CREATE with grants and default roles, ALTER with only the
	///          changes, removed quotas set to 0, the admin option removed by REVOKE and GRANT, and the errors.</summary>
	[Test]
	public void UserDefinition_Statements()
	{
		OracleUserDefinition u = new("APP") { Password = "Secret 1", DefaultTablespace = "USERS", Profile = "APP_PROFILE", PasswordExpired = true };
		u.Quotas.Add(new("USERS", 100L << 20));
		u.Roles.AddRange([new("CONNECT"), new("APP_ADMIN", true, false)]);
		u.Privileges.Add(new("create table"));
		Assert.That(u.GetError(null), Is.Null);
		Assert.That(u.GetStatements(null), Is.EqualTo(new[]
		{
			"CREATE USER APP\n    IDENTIFIED BY \"Secret 1\"\n    DEFAULT TABLESPACE USERS\n    QUOTA 100M ON USERS\n    PROFILE APP_PROFILE\n    PASSWORD EXPIRE",
			"GRANT \"CONNECT\", CREATE TABLE TO APP",
			"GRANT APP_ADMIN TO APP WITH ADMIN OPTION",
			"ALTER USER APP DEFAULT ROLE ALL EXCEPT APP_ADMIN"
		}));

		OracleUserDefinition original = u.Clone();
		original.Password = null;
		OracleUserDefinition changed = original.Clone();
		Assert.That(changed.GetStatements(original), Is.Empty);

		changed.Quotas.Clear();
		changed.Quotas.Add(new("DATA", null));
		changed.Locked = true;
		changed.Roles[1].AdminOption = false;
		changed.Roles[1].IsDefault = true;
		changed.Privileges.Clear();
		Assert.That(changed.GetStatements(original), Is.EqualTo(new[]
		{
			"ALTER USER APP\n    QUOTA UNLIMITED ON DATA\n    QUOTA 0 ON USERS\n    ACCOUNT LOCK",
			"REVOKE APP_ADMIN, CREATE TABLE FROM APP",
			"GRANT APP_ADMIN TO APP",
			"ALTER USER APP DEFAULT ROLE ALL"
		}));

		OracleUserDefinition external = new("ops$joe") { Authentication = OracleAuthentication.EXTERNAL };
		Assert.That(external.GetStatements(null), Is.EqualTo(new[] { "CREATE USER \"ops$joe\"\n    IDENTIFIED EXTERNALLY" }));
		OracleUserDefinition schemaOnly = original.Clone();
		schemaOnly.Authentication = OracleAuthentication.NONE;
		Assert.That(schemaOnly.GetStatements(original)[0], Is.EqualTo("ALTER USER APP\n    NO AUTHENTICATION"));

		Assert.That(new OracleUserDefinition("X").GetError(null), Is.EqualTo("Enter a password."));
		Assert.That(new OracleUserDefinition("X") { Password = "a\"b" }.GetError(null), Does.Contain("double quotes"));
		Assert.That(new OracleUserDefinition("X") { Authentication = OracleAuthentication.GLOBAL }.GetError(null), Does.Contain("distinguished name"));
		OracleUserDefinition renamed = original.Clone();
		renamed.Name = "APP2";
		Assert.That(renamed.GetError(original), Is.EqualTo("Oracle cannot rename users."));
		OracleUserDefinition twice = original.Clone();
		twice.Roles.Add(new("CONNECT"));
		Assert.That(twice.GetError(original), Is.EqualTo("Each role can only be granted once."));

		OracleRoleDefinition r = new("APP_READ");
		r.Privileges.Add(new("CREATE SESSION", true));
		r.Roles.Add(new("CONNECT"));
		Assert.That(r.GetStatements(null), Is.EqualTo(new[] { "CREATE ROLE APP_READ", "GRANT \"CONNECT\" TO APP_READ", "GRANT CREATE SESSION TO APP_READ WITH ADMIN OPTION" }));
		OracleRoleDefinition r2 = r.Clone();
		r2.Authentication = OracleAuthentication.PACKAGE;
		r2.PackageSchema = "SEC";
		r2.Package = "APP_CTX";
		Assert.That(r2.GetStatements(r), Is.EqualTo(new[] { "ALTER ROLE APP_READ IDENTIFIED USING SEC.APP_CTX" }));
		r2.Package = " ";
		Assert.That(r2.GetError(r), Is.EqualTo("Enter the package that enables the role."));
		r2.Authentication = OracleAuthentication.PASSWORD;
		Assert.That(r2.GetError(r), Is.EqualTo("Enter a password."));
		r2.Roles.Add(new("APP_READ"));
		r2.Password = "x";
		Assert.That(r2.GetError(r), Is.EqualTo("A role cannot be granted to itself."));
	}


	/// <summary>Tests the statements of profiles, tablespaces, object privileges and the grant wizard.</summary>
	[Test]
	public void SecurityDefinitions_Statements()
	{
		OracleProfileDefinition p = new("APP_PROFILE", [new("SESSIONS_PER_USER", false, "DEFAULT"), new("IDLE_TIME", false, "30"), new("PRIVATE_SGA", false, "default"),
														new("FAILED_LOGIN_ATTEMPTS", true, "5"), new("PASSWORD_LOCK_TIME", true, "1/24"),
														new("PASSWORD_VERIFY_FUNCTION", true, "ora12c_verify_function")]);
		Assert.That(p.GetError(null), Is.Null);
		Assert.That(p.GetStatements(null), Is.EqualTo(new[]
		{
			"CREATE PROFILE APP_PROFILE LIMIT\n    IDLE_TIME 30\n    FAILED_LOGIN_ATTEMPTS 5\n    PASSWORD_LOCK_TIME 1/24\n    PASSWORD_VERIFY_FUNCTION ORA12C_VERIFY_FUNCTION"
		}));
		OracleProfileDefinition p2 = p.Clone();
		Assert.That(p2.GetStatements(p), Is.Empty);
		p2.Limits[0].Value = "unlimited";
		p2.Limits[5].Value = "NULL";
		Assert.That(p2.GetStatements(p), Is.EqualTo(new[] { "ALTER PROFILE APP_PROFILE LIMIT\n    SESSIONS_PER_USER UNLIMITED\n    PASSWORD_VERIFY_FUNCTION NULL" }));
		p2.Limits[1].Value = "ten";
		Assert.That(p2.GetError(p), Is.EqualTo("IDLE_TIME is a number, UNLIMITED or DEFAULT."));
		p2.Limits[1].Value = "10";
		p2.Limits[2].Value = "1.5M";
		Assert.That(p2.GetError(p), Does.StartWith("PRIVATE_SGA is a size"));
		Assert.That(new OracleProfileDefinition("DEFAULT", [new("IDLE_TIME", false, "DEFAULT")]).GetError(null), Does.Contain("DEFAULT cannot be DEFAULT"));
		Assert.That(new OracleProfileDefinition("EMPTY", [new("IDLE_TIME", false, "DEFAULT")]).GetStatements(null), Is.EqualTo(new[] { "CREATE PROFILE EMPTY LIMIT\n    IDLE_TIME DEFAULT" }));

		OracleTablespaceDefinition t = new("APP_DATA") { Bigfile = false, Logging = false };
		t.Files.Add(new("/u01/app_data01.dbf", 100L << 20) { AutoExtend = true, Next = 10L << 20 });
		t.Files.Add(new("/u01/app_data02.dbf", 50L << 20));
		Assert.That(t.GetError(null), Is.Null);
		Assert.That(t.GetStatements(null), Is.EqualTo(new[]
		{
			"CREATE SMALLFILE TABLESPACE APP_DATA\n    DATAFILE '/u01/app_data01.dbf' SIZE 100M AUTOEXTEND ON NEXT 10M MAXSIZE UNLIMITED,\n" +
			"        '/u01/app_data02.dbf' SIZE 50M AUTOEXTEND OFF\n    NOLOGGING"
		}));

		foreach(OracleDataFile i in t.Files) { typeof(OracleDataFile).GetProperty(nameof(OracleDataFile.Exists))!.SetValue(i, true); }
		OracleTablespaceDefinition t2 = t.Clone();
		Assert.That(t2.GetStatements(t), Is.Empty);
		t2.Files[0].Size = 200L << 20;
		t2.Files[0].MaxSize = 1L << 30;
		t2.Files.RemoveAt(1);
		t2.Files.Add(new("/u01/app_data03.dbf", 10L << 20));
		t2.Status = OracleTablespaceDefinition.READ_ONLY;
		t2.Logging = true;
		t2.Name = "APP_DATA_2";
		Assert.That(t2.GetStatements(t), Is.EqualTo(new[]
		{
			"ALTER DATABASE DATAFILE '/u01/app_data01.dbf' RESIZE 200M",
			"ALTER DATABASE DATAFILE '/u01/app_data01.dbf' AUTOEXTEND ON NEXT 10M MAXSIZE 1G",
			"ALTER TABLESPACE APP_DATA ADD DATAFILE '/u01/app_data03.dbf' SIZE 10M AUTOEXTEND OFF",
			"ALTER TABLESPACE APP_DATA DROP DATAFILE '/u01/app_data02.dbf'",
			"ALTER TABLESPACE APP_DATA LOGGING",
			"ALTER TABLESPACE APP_DATA READ ONLY",
			"ALTER TABLESPACE APP_DATA RENAME TO APP_DATA_2"
		}));
		foreach(OracleDataFile i in t2.Files) { typeof(OracleDataFile).GetProperty(nameof(OracleDataFile.Exists))!.SetValue(i, true); }
		OracleTablespaceDefinition t3 = t2.Clone();
		t3.Status = OracleTablespaceDefinition.OFFLINE;
		Assert.That(t3.GetStatements(t2), Is.EqualTo(new[] { "ALTER TABLESPACE APP_DATA_2 READ WRITE", "ALTER TABLESPACE APP_DATA_2 OFFLINE NORMAL" }));
		OracleTablespaceDefinition temp = new("TMP2", OracleTablespaceDefinition.TEMPORARY) { Status = OracleTablespaceDefinition.OFFLINE };
		temp.Files.Add(new("/u01/tmp2.dbf", 10L << 20));
		Assert.That(temp.GetError(null), Is.EqualTo("Only permanent tablespaces can be offline or read-only."));
		temp.Status = OracleTablespaceDefinition.ONLINE;
		Assert.That(temp.GetStatements(null), Is.EqualTo(new[] { "CREATE TEMPORARY TABLESPACE TMP2\n    TEMPFILE '/u01/tmp2.dbf' SIZE 10M AUTOEXTEND OFF" }));
		temp.Bigfile = true;
		temp.Files.Add(new("/u01/tmp3.dbf", 10L << 20));
		Assert.That(temp.GetError(null), Is.EqualTo("A bigfile tablespace has exactly one file."));
		Assert.That(new OracleTablespaceDefinition("X").GetError(null), Is.EqualTo("The tablespace needs at least one file."));

		OracleObjectPrivileges op = new("HR", "EMP", OracleObjectPrivileges.TABLE);
		op.Grants.AddRange([new("APP", "SELECT"), new("APP", "UPDATE", true), new("PUBLIC", "SELECT")]);
		OracleObjectPrivileges before = new("HR", "EMP", OracleObjectPrivileges.TABLE);
		before.Grants.AddRange([new("APP", "SELECT", true), new("APP", "DELETE"), new("OLD", "SELECT")]);
		Assert.That(op.GetError(), Is.Null);
		Assert.That(op.GetStatements(before), Is.EqualTo(new[]
		{
			"REVOKE SELECT, DELETE ON HR.EMP FROM APP",
			"GRANT SELECT ON HR.EMP TO APP",
			"GRANT UPDATE ON HR.EMP TO APP WITH GRANT OPTION",
			"GRANT SELECT ON HR.EMP TO PUBLIC",
			"REVOKE SELECT ON HR.EMP FROM OLD"
		}));
		op.Grants.Add(new("APP", "EXECUTE"));
		Assert.That(op.GetError(), Is.EqualTo("EXECUTE cannot be granted on this object."));
		Assert.That(new OracleObjectPrivileges("SYS", "DATA_DIR", OracleObjectPrivileges.DIRECTORY).Target, Is.EqualTo("DIRECTORY DATA_DIR"));
		Assert.That(OracleObjectPrivileges.GetPrivileges(OracleObjectPrivileges.SEQUENCE), Is.EqualTo(new[] { "SELECT", "ALTER" }));
		Assert.That(() => new OracleObjectPrivileges("HR", "X", "INDEX"), Throws.ArgumentException);
	}


	/// <summary>Tests creating, reading and changing users, roles, profiles and tablespaces with an administrator
	///          (<c>RQOON_TEST_ORACLE_ADMIN</c>), the actions of the server folders, object privileges and the grant wizard.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Security_LoadAndChange()
	{
		OracleProvider p = await _OpenAdminAsync();
		ICatalog c = p.Catalog;
		string user = _Prefix + "_U", role = _Prefix + "_R", profile = _Prefix + "_P", ts = _Prefix + "_TS";
		_Drops.AddRange(["DROP USER " + user + " CASCADE", "DROP ROLE " + role, "DROP PROFILE " + profile + " CASCADE", "DROP TABLESPACE " + ts + " INCLUDING CONTENTS AND DATAFILES"]);

		Assert.That(await OracleSecurity.GetSystemPrivilegesAsync(c), Does.Contain("CREATE TABLE"));
		Assert.That(await OracleSecurity.GetProfileNamesAsync(c), Does.Contain("DEFAULT"));
		Assert.That(await OracleSecurity.GetTablespaceNamesAsync(c, true), Does.Contain("TEMP"));
		Assert.That(await OracleSecurity.GetTablespaceNamesAsync(c, false), Does.Contain("USERS").And.Not.Contain("TEMP"));

		OracleTablespaceDefinition tsNew = await OracleTablespaceDefinition.CreateAsync(c, ts);
		Assert.That(tsNew.Files.Single().FileName, Does.EndWith(ts.ToLowerInvariant().Replace("_", string.Empty) + "01.dbf"));
		tsNew.Files[0].Size = 10L << 20;
		tsNew.Files[0].Next = 1L << 20;
		tsNew.Files[0].MaxSize = 50L << 20;
		Assert.That(tsNew.GetError(null), Is.Null);
		await _ApplyAsync(p, tsNew.GetStatements(null));
		OracleTablespaceDefinition tsLoaded = (await OracleTablespaceDefinition.LoadAsync(c, ts))!;
		Assert.That((tsLoaded.Contents, tsLoaded.Status, tsLoaded.Logging), Is.EqualTo((OracleTablespaceDefinition.PERMANENT, OracleTablespaceDefinition.ONLINE, true)));
		Assert.That(tsLoaded.Files.Select(m => (m.Size, m.AutoExtend, m.Next, m.MaxSize, m.Exists)), Is.EqualTo(new (long?, bool, long?, long?, bool)[] { (10L << 20, true, 1L << 20, 50L << 20, true) }));
		OracleTablespaceDefinition tsChanged = tsLoaded.Clone();
		tsChanged.Files[0].Size = 12L << 20;
		tsChanged.Files[0].MaxSize = null;
		tsChanged.Logging = false;
		tsChanged.Status = OracleTablespaceDefinition.READ_ONLY;
		Assert.That(tsChanged.GetError(tsLoaded), Is.Null);
		await _ApplyAsync(p, tsChanged.GetStatements(tsLoaded));
		tsLoaded = (await OracleTablespaceDefinition.LoadAsync(c, ts))!;
		Assert.That((tsLoaded.Status, tsLoaded.Logging, tsLoaded.Files[0].Size, tsLoaded.Files[0].MaxSize), Is.EqualTo((OracleTablespaceDefinition.READ_ONLY, false, (long?) (12L << 20), (long?) null)));
		Assert.That(tsLoaded.GetStatements(tsLoaded), Is.Empty);
		OracleTablespaceDefinition tsOnline = tsLoaded.Clone();
		tsOnline.Status = OracleTablespaceDefinition.ONLINE;
		await _ApplyAsync(p, tsOnline.GetStatements(tsLoaded));
		Assert.That((await OracleTablespaceDefinition.LoadAsync(c, "SYSTEM"))!.ReadOnlyReason, Is.Not.Null);

		OracleProfileDefinition prNew = await OracleProfileDefinition.CreateAsync(c, profile);
		prNew.Limits.First(m => m.Resource == "FAILED_LOGIN_ATTEMPTS").Value = "4";
		prNew.Limits.First(m => m.Resource == "PASSWORD_LOCK_TIME").Value = "1/24";
		prNew.Limits.First(m => m.Resource == "SESSIONS_PER_USER").Value = "UNLIMITED";
		await _ApplyAsync(p, prNew.GetStatements(null));
		OracleProfileDefinition prLoaded = (await OracleProfileDefinition.LoadAsync(c, profile))!;
		Assert.That(prLoaded.Limits.First(m => m.Resource == "FAILED_LOGIN_ATTEMPTS").Value, Is.EqualTo("4"));
		Assert.That(prLoaded.Limits.First(m => m.Resource == "IDLE_TIME").Value, Is.EqualTo("DEFAULT"));
		Assert.That(prLoaded.Limits.First(m => m.Resource == "FAILED_LOGIN_ATTEMPTS").IsPassword, Is.True);
		OracleProfileDefinition prChanged = prLoaded.Clone();
		prChanged.Limits.First(m => m.Resource == "IDLE_TIME").Value = "45";
		Assert.That(prChanged.GetStatements(prLoaded), Has.Count.EqualTo(1));
		await _ApplyAsync(p, prChanged.GetStatements(prLoaded));
		Assert.That((await OracleProfileDefinition.LoadAsync(c, profile))!.Limits.First(m => m.Resource == "IDLE_TIME").Value, Is.EqualTo("45"));

		OracleRoleDefinition roNew = new(role);
		roNew.Privileges.Add(new("CREATE SESSION"));
		roNew.Roles.Add(new("CONNECT"));
		await _ApplyAsync(p, roNew.GetStatements(null));
		OracleRoleDefinition roLoaded = (await OracleRoleDefinition.LoadAsync(c, role))!;
		Assert.That(roLoaded.Authentication, Is.EqualTo(OracleAuthentication.NONE));
		Assert.That(roLoaded.Privileges.Select(m => m.Privilege), Is.EqualTo(new[] { "CREATE SESSION" }));
		Assert.That(roLoaded.Roles.Select(m => m.Role), Is.EqualTo(new[] { "CONNECT" }));
		OracleRoleDefinition roChanged = roLoaded.Clone();
		roChanged.Authentication = OracleAuthentication.PASSWORD;
		roChanged.Password = "Role pw 1";
		roChanged.Privileges.Add(new("CREATE VIEW", true));
		await _ApplyAsync(p, roChanged.GetStatements(roLoaded));
		roLoaded = (await OracleRoleDefinition.LoadAsync(c, role))!;
		Assert.That(roLoaded.Authentication, Is.EqualTo(OracleAuthentication.PASSWORD));
		Assert.That(roLoaded.Privileges.Select(m => (m.Privilege, m.AdminOption)), Is.EqualTo(new[] { ("CREATE SESSION", false), ("CREATE VIEW", true) }));
		Assert.That((await OracleRoleDefinition.LoadAsync(c, "DBA"))!.ReadOnlyReason, Is.Not.Null);

		OracleUserDefinition usNew = new(user) { Password = "Init pw 1", DefaultTablespace = ts, Profile = profile, PasswordExpired = true };
		usNew.Quotas.Add(new(ts, 2L << 20));
		usNew.Roles.AddRange([new(role, false, false), new("CONNECT")]);
		usNew.Privileges.Add(new("CREATE TABLE"));
		Assert.That(usNew.GetError(null), Is.Null);
		await _ApplyAsync(p, usNew.GetStatements(null));
		OracleUserDefinition usLoaded = (await OracleUserDefinition.LoadAsync(c, user))!;
		Assert.That((usLoaded.Authentication, usLoaded.DefaultTablespace, usLoaded.TemporaryTablespace, usLoaded.Profile, usLoaded.PasswordExpired, usLoaded.Locked),
					Is.EqualTo((OracleAuthentication.PASSWORD, ts, (string?) null, profile, true, false)));
		Assert.That(usLoaded.Quotas.Select(m => (m.Tablespace, m.Bytes)), Is.EqualTo(new[] { (ts, (long?) (2L << 20)) }));
		Assert.That(usLoaded.Roles.Select(m => (m.Role, m.AdminOption, m.IsDefault)).OrderBy(m => m.Role), Is.EqualTo(new[] { ("CONNECT", false, true), (role, false, false) }.OrderBy(m => m.Item1)));
		Assert.That(usLoaded.Privileges.Select(m => m.Privilege), Is.EqualTo(new[] { "CREATE TABLE" }));
		Assert.That(usLoaded.GetStatements(usLoaded), Is.Empty);

		OracleUserDefinition usChanged = usLoaded.Clone();
		usChanged.Password = "New pw 2";
		usChanged.Locked = true;
		usChanged.DefaultTablespace = null;
		usChanged.Quotas[0].Bytes = null;
		usChanged.Roles.First(m => m.Role == "CONNECT").IsDefault = false;
		usChanged.Roles.First(m => m.Role == role).AdminOption = true;
		usChanged.Privileges.Clear();
		usChanged.Privileges.Add(new("CREATE VIEW"));
		await _ApplyAsync(p, usChanged.GetStatements(usLoaded));
		usLoaded = (await OracleUserDefinition.LoadAsync(c, user))!;
		Assert.That((usLoaded.DefaultTablespace, usLoaded.Locked, usLoaded.PasswordExpired, usLoaded.Quotas[0].Bytes), Is.EqualTo(((string?) null, true, false, (long?) null)));
		Assert.That(usLoaded.Roles.Select(m => (m.Role, m.AdminOption, m.IsDefault)).OrderBy(m => m.Role), Is.EqualTo(new[] { ("CONNECT", false, false), (role, true, false) }.OrderBy(m => m.Item1)));
		Assert.That(usLoaded.Privileges.Select(m => m.Privilege), Is.EqualTo(new[] { "CREATE VIEW" }));
		Assert.That((await OracleUserDefinition.LoadAsync(c, "SYS"))!.ReadOnlyReason, Is.Not.Null);
		Assert.That(await OracleUserDefinition.LoadAsync(c, user + "_NONE"), Is.Null);

		OracleUserDefinition usQuota = usLoaded.Clone();
		usQuota.Quotas.Clear();
		usQuota.Profile = "DEFAULT";
		await _ApplyAsync(p, usQuota.GetStatements(usLoaded));
		usLoaded = (await OracleUserDefinition.LoadAsync(c, user))!;
		Assert.That((usLoaded.Quotas.Count, usLoaded.Profile), Is.EqualTo((0, "DEFAULT")));

		ICatalogItem users = await _ChildAsync(c.Items.First(m => m.DisplayName == "Users" || m.Name == "Users"), user);
		Assert.That(users.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop", "dropcascade", "unlock" }));
		ICatalogItem tsItem = await _ChildAsync(c.Items.First(m => m.Name == "Tablespaces"), ts);
		Assert.That(tsItem.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop", "dropcascade" }));
		ICatalogItem defaultProfile = await _ChildAsync(c.Items.First(m => m.Name == "Profiles"), "DEFAULT");
		Assert.That(defaultProfile.Actions, Is.Empty);

		ISqlInterpreter it = p.CreateInterpreter();
		string table = _Prefix + "_T", view = _Prefix + "_V", seq = _Prefix + "_S";
		_Drops.InsertRange(0, ["DROP VIEW " + view, "DROP TABLE " + table + " PURGE", "DROP SEQUENCE " + seq]);
		await _ExecuteAsync(it, "CREATE TABLE " + table + " (id NUMBER PRIMARY KEY, name VARCHAR2(20));\nCREATE VIEW " + view + " AS SELECT id FROM " + table + ";\nCREATE SEQUENCE " + seq);
		string owner = await _SessionUserAsync(p);

		OracleObjectPrivileges opLoaded = await OracleObjectPrivileges.LoadAsync(c, owner, table, OracleObjectPrivileges.TABLE);
		Assert.That(opLoaded.Grants, Is.Empty);
		OracleObjectPrivileges opChanged = opLoaded.Clone();
		opChanged.Grants.AddRange([new(user, "SELECT"), new(user, "UPDATE", true), new(role, "SELECT")]);
		await _ApplyAsync(p, [.. opChanged.GetStatements(opLoaded), "GRANT UPDATE (name) ON " + table + " TO " + role]);
		opLoaded = await OracleObjectPrivileges.LoadAsync(c, owner, table, OracleObjectPrivileges.TABLE);
		Assert.That(opLoaded.Grants.Select(m => (m.Grantee, m.Privilege, m.Grantable)).OrderBy(m => m.Grantee).ThenBy(m => m.Privilege),
					Is.EqualTo(new[] { (role, "SELECT", false), (user, "SELECT", false), (user, "UPDATE", true) }.OrderBy(m => m.Item1).ThenBy(m => m.Item2)));
		Assert.That(opLoaded.ColumnGrants, Is.EqualTo(new[] { "UPDATE (NAME) TO " + role }));
		opChanged = opLoaded.Clone();
		opChanged.Grants.RemoveAll(m => m.Grantee == user);
		await _ApplyAsync(p, opChanged.GetStatements(opLoaded));
		Assert.That((await OracleObjectPrivileges.LoadAsync(c, owner, table, OracleObjectPrivileges.TABLE)).Grants.Select(m => m.Grantee), Is.EqualTo(new[] { role }));

		OracleGrantWizard wizard = await OracleGrantWizard.LoadAsync(c, owner);
		Assert.That(wizard.Objects.Where(m => m.Name.StartsWith(_Prefix, StringComparison.Ordinal)).Select(m => (m.Name, m.ObjectType)),
					Is.EqualTo(new[] { (table, "TABLE"), (view, "VIEW"), (seq, "SEQUENCE") }));
		foreach(OracleGrantWizardObject i in wizard.Objects) { i.IsSelected = i.Name.StartsWith(_Prefix, StringComparison.Ordinal); }
		wizard.Grantees.AddRange([user, role]);
		wizard.Privileges.UnionWith(["SELECT", "INSERT"]);
		Assert.That(wizard.GetError(), Is.Null);
		Assert.That(wizard.GetStatements(), Has.Count.EqualTo(3));
		await _ApplyAsync(p, wizard.GetStatements());
		Assert.That((await OracleObjectPrivileges.LoadAsync(c, owner, seq, OracleObjectPrivileges.SEQUENCE)).Grants.Select(m => m.Privilege).Distinct(), Is.EqualTo(new[] { "SELECT" }));

		wizard = await OracleGrantWizard.LoadAsync(c, owner);
		foreach(OracleGrantWizardObject i in wizard.Objects) { i.IsSelected = i.Name.StartsWith(_Prefix, StringComparison.Ordinal); }
		wizard.Grantees.Add(user);
		wizard.Privileges.Add("INSERT");
		wizard.Revoke = true;
		Assert.That(wizard.GetStatements(), Is.EqualTo(new[] { "REVOKE INSERT ON " + owner + "." + table + " FROM " + user, "REVOKE INSERT ON " + owner + "." + view + " FROM " + user }));
		await _ApplyAsync(p, wizard.GetStatements());
		Assert.That((await OracleObjectPrivileges.LoadAsync(c, owner, table, OracleObjectPrivileges.TABLE)).Grants.Where(m => m.Grantee == user).Select(m => m.Privilege),
					Is.EqualTo(new[] { "SELECT" }));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: OR6                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the bulk insert with array binding: numbers, text with quotes, a long CLOB, times stamps, dates, binary
	///          values, intervals (also from text), floating point numbers, booleans as numbers and NULL.</summary>
	[Test]
	public async Task Bulk_Insert()
	{
		OracleProvider p = await _OpenAsync();
		string t = _Prefix + "_T";
		_Drops.Add("DROP TABLE " + t + " PURGE");
		ISqlInterpreter ip = p.CreateInterpreter();
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (x NUMBER(10), n NUMBER(10,1), s VARCHAR2(100), c CLOB, ts TIMESTAMP, d DATE, b RAW(4), " +
								"iv INTERVAL DAY TO SECOND, ym INTERVAL YEAR TO MONTH, f BINARY_DOUBLE, flag NUMBER(1), bb BLOB)");
		string clob = new('z', 40000);
		byte[] blob = Enumerable.Range(0, 5000).Select(m => (byte) m).ToArray();

		// the Oracle ODBC driver does not support intervals, and reads NUMBER without precision as floating-point number
		bool intervals = (!_Odbc);
		int rowCount = (_Odbc ? 2000 : 20000);
		string[] columns = ["X", "N", "S", "C", "TS", "D", "B", "IV", "YM", "F", "FLAG", "BB"];
		object number(decimal value) => (_Odbc ? (double) value : value);
		T[] keep<T>(T[] values) => (intervals ? values : values.Where((m, i) => (i is not (7 or 8))).ToArray());

		System.Diagnostics.Stopwatch watch = System.Diagnostics.Stopwatch.StartNew();
		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync(t, keep(columns)))
		{
			Assert.That(bulk, Is.InstanceOf<OracleBulkInsert>());
			for(int i = 0; i < rowCount; i++)
			{
				await bulk.WriteAsync(keep(new object?[] { i, (i + 0.5m), ((i == 7) ? "it's a \"test\"\n" : null), ((i == 8) ? clob : null), new DateTime(2024, 1, 2, 3, 4, 5, 678),
														  new DateTime(2024, 1, 2), new byte[] { 1, 2 }, TimeSpan.FromHours(i % 30), ((i == 9) ? "+01-02" : null), 1.25, (i == 3),
														  ((i == 8) ? blob : null) }));
			}
			Assert.That(await bulk.CompleteAsync(), Is.EqualTo(rowCount));
		}
		watch.Stop();
		TestContext.Out.WriteLine(rowCount.ToString("N0") + " rows in " + watch.ElapsedMilliseconds + " ms");
		Assert.That(p.Transaction, Is.Null);

		decimal sum = Enumerable.Range(0, rowCount).Sum(m => (m + 0.5m));
		List<object?[]> rows = _Rows(await _RunAsync(ip, "SELECT COUNT(*), SUM(n), MAX(CASE WHEN x = 7 THEN s END), MAX(CASE WHEN x = 8 THEN LENGTH(c) END), " +
														  "MIN(ts), MIN(d), RAWTOHEX(MIN(b)), " + (intervals ? "MAX(iv), MAX(CASE WHEN x = 9 THEN TO_CHAR(ym) END), " : "") + "SUM(f), SUM(flag), MAX(CASE WHEN x = 8 THEN DBMS_LOB.GETLENGTH(bb) END) FROM " + t));
		Assert.That(rows[0], Is.EqualTo(keep(new object?[] { number(rowCount), number(sum), "it's a \"test\"\n", number(40000), new DateTime(2024, 1, 2, 3, 4, 5, 678),
															 new DateTime(2024, 1, 2), "0102", new TimeSpan(1, 5, 0, 0), "+01-02", (rowCount * 1.25d), number(1), number(5000) })));
	}


	/// <summary>Tests that a failed batch of a bulk insert in an open transaction does not end the transaction, and that text is
	///          converted to numbers with the invariant culture.</summary>
	[Test]
	public async Task Bulk_FailedBatch()
	{
		OracleProvider p = await _OpenAsync();
		string t = _Prefix + "_T";
		_Drops.Add("DROP TABLE " + t + " PURGE");
		ISqlInterpreter ip = p.CreateInterpreter();
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (x NUMBER(10,2) PRIMARY KEY)");
		ip.TransactionMode = SqlTransactionMode.MANUAL;
		await _RunAsync(ip, "INSERT INTO " + t + " VALUES (100)");

		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync(t, ["X"], new SqlBulkOptions() { BatchSize = 2 }))
		{
			Assert.That(bulk.OwnsTransaction, Is.False);
			await bulk.WriteAsync([1]);
			await bulk.WriteAsync(["2.5"]);
			await bulk.WriteAsync([3]);
			Assert.That(async () => await bulk.WriteAsync([100]), Throws.InstanceOf<SqlBulkInsertException>());
			Assert.That(bulk.RowCount, Is.EqualTo(2));
		}

		Assert.That(p.Transaction, Is.Not.Null);
		Assert.That(_Rows(await _RunAsync(ip, "SELECT COUNT(*), SUM(x) FROM " + t))[0], Is.EqualTo(new object?[] { 3m, 103.5m }));
		await p.RollbackAsync();
		Assert.That(_Rows(await _RunAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(0m));
	}


	/// <summary>Tests the commit interval: a bulk insert in a transaction of its own commits every 3 rows; when it is disposed
	///          without completing, the rows after the last commit are rolled back.</summary>
	[Test]
	public async Task Bulk_CommitInterval()
	{
		OracleProvider p = await _OpenAsync();
		string t = _Prefix + "_T";
		_Drops.Add("DROP TABLE " + t + " PURGE");
		ISqlInterpreter ip = p.CreateInterpreter();
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (x NUMBER)");

		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync(t, ["X"], new SqlBulkOptions() { CommitInterval = 3 }))
		{
			Assert.That(bulk.OwnsTransaction, Is.True);
			for(int i = 0; i < 7; i++) { await bulk.WriteAsync([i]); }
			Assert.That(bulk.CommittedCount, Is.EqualTo(6));
		}
		Assert.That(_Rows(await _RunAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(6m));
	}


	/// <summary>Tests that an export with drops can be imported over the exported objects and gives the same objects and rows:
	///          long CLOB and BLOB values, time stamps with time zone, intervals, special floating point values, national text,
	///          line breaks, identity columns that go on after their last value, sequences that start after their last value,
	///          foreign keys, indexes, triggers, comments, views and packages.</summary>
	[Test]
	public async Task Export_RoundTrip()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string[] names = await _CreateExportObjectsAsync(ip);
		List<object?[]> before = await _ReadExportRowsAsync(ip, names);
		Assert.That(before, Has.Count.EqualTo(6));

		OracleExportOptions options = new() { Drop = true, RowsPerInsert = 2 };
		foreach((string Name, CatalogKind Kind) i in new[] { (names[0], CatalogKind.Table), (names[1], CatalogKind.Table), (names[2], CatalogKind.View), (names[3], CatalogKind.Sequence),
															(names[4], CatalogKind.Package), (names[5], CatalogKind.Function) })
		{
			options.Items.Add((await p.Catalog.FindAsync(i.Name, i.Kind))!);
		}
		string script = await new OracleExporter(p.Catalog, options).GetScriptAsync();
		TestContext.Out.WriteLine(script);

		Assert.That(script, Does.Contain("CREATE TABLE").And.Contain("COMMENT ON TABLE").And.Contain("CREATE INDEX").And.Contain("TRIGGER")
								.And.Contain("FOREIGN KEY").And.Contain("DBMS_LOB.APPEND").And.Not.Contain("TABLESPACE"));
		Assert.That(script.IndexOf("CREATE TABLE \"" + names[0] + "\"", StringComparison.Ordinal), Is.LessThan(script.IndexOf("FOREIGN KEY", StringComparison.Ordinal)));

		OracleScriptResult result = await new OracleImporter(p.Catalog).ExecuteScriptAsync(script);
		Assert.That(result.Errors.Select(m => m.Line + ": " + m.Message + "\n" + m.Statement), Is.Empty);
		Assert.That(result.Stopped || result.RolledBack, Is.False);
		Assert.That(result.Skipped, Is.GreaterThan(0));

		p.Catalog.Invalidate();
		Assert.That(await _ReadExportRowsAsync(ip, names), Is.EqualTo(before));
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT " + names[3] + ".NEXTVAL FROM DUAL"))[0][0], Is.GreaterThan(5m));
		await _ExecuteAsync(ip, "INSERT INTO " + names[0] + " (name) VALUES ('New');\n" +
								"INSERT INTO " + names[1] + " (id, s) VALUES (4, 'low')");
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT MAX(id) FROM " + names[0] + ";\nSELECT s FROM " + names[1] + " WHERE id = 4")),
					Is.EqualTo(new List<object?[]> { new object?[] { 3m }, new object?[] { "LOW" } }));
		Assert.That(before[2][6], Is.EqualTo(6000m));
		Assert.That(before[0][2], Is.EqualTo(8000m));
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT generation_type FROM user_tab_identity_cols WHERE table_name = '" + names[0] + "'"))[0][0], Is.EqualTo("ALWAYS"));
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM user_objects WHERE object_name LIKE '" + _Prefix + "%' AND status <> 'VALID'"))[0][0], Is.EqualTo(0m));
	}


	/// <summary>Tests exports of the structure alone and of the data alone.</summary>
	[Test]
	public async Task Export_StructureOrData()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string[] names = await _CreateExportObjectsAsync(ip);

		ICatalogItem table = (await p.Catalog.FindAsync(names[1], CatalogKind.Table))!;
		OracleExportOptions options = new() { Data = false, Indexes = false, Triggers = false };
		options.Items.Add(table);
		string script = await new OracleExporter(p.Catalog, options).GetScriptAsync();
		Assert.That(script, Does.Contain("CREATE TABLE \"" + names[1] + "\"").And.Contain("COMMENT ON COLUMN").And.Not.Contain("INSERT").And.Not.Contain("CREATE INDEX")
								.And.Not.Contain("TRIGGER").And.Not.Contain("DROP"));

		options = new() { Structure = false };
		options.Items.Add(table);
		script = await new OracleExporter(p.Catalog, options).GetScriptAsync();
		Assert.That(script, Does.Not.Contain("CREATE TABLE").And.Contain("INSERT").And.Contain("COMMIT"));
	}


	/// <summary>Tests the export of users, roles, profiles and tablespaces with an administrator (<c>RQOON_TEST_ORACLE_ADMIN</c>):
	///          the objects that can be exported, the order of the statements, quotas, granted roles, system and object
	///          privileges and default roles, the folders, and that the script creates the objects again after they have been
	///          dropped, with the password of the user if the administrator may read the hashes (<c>SELECT</c> on
	///          <c>SYS.USER$</c>), otherwise with a note.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Export_ServerObjects()
	{
		OracleProvider p = await _OpenAdminAsync();
		ICatalog c = p.Catalog;
		ISqlInterpreter ip = p.CreateInterpreter();
		string user = _Prefix + "_U", role = _Prefix + "_R", pwRole = _Prefix + "_RP", profile = _Prefix + "_P", ts = _Prefix + "_TS", table = _Prefix + "_T";
		string dropServer = "DROP USER " + user + " CASCADE;\nDROP ROLE " + pwRole + ";\nDROP ROLE " + role + ";\nDROP PROFILE " + profile + " CASCADE;\n" +
							"DROP TABLESPACE " + ts + " INCLUDING CONTENTS AND DATAFILES";
		_Drops.AddRange(["DROP TABLE " + table + " PURGE", .. dropServer.Split(";\n")]);
		string owner = await ((OracleCatalog) c).GetCurrentSchemaAsync();

		await _ExecuteAsync(ip, "CREATE TABLESPACE " + ts + " DATAFILE '" + ts.ToLowerInvariant() + ".dbf' SIZE 10M AUTOEXTEND ON NEXT 1M MAXSIZE 20M;\n" +
								"CREATE PROFILE " + profile + " LIMIT FAILED_LOGIN_ATTEMPTS 4;\n" +
								"CREATE ROLE " + role + ";\n" +
								"CREATE ROLE " + pwRole + " IDENTIFIED BY \"Role pw 1\";\n" +
								"GRANT CREATE SESSION TO " + role + ";\n" +
								"GRANT " + role + " TO " + pwRole + ";\n" +
								"CREATE USER " + user + " IDENTIFIED BY \"User pw 1\" DEFAULT TABLESPACE " + ts + " QUOTA 2M ON " + ts + " PROFILE " + profile + ";\n" +
								"GRANT " + role + " TO " + user + " WITH ADMIN OPTION;\n" +
								"GRANT " + pwRole + " TO " + user + ";\n" +
								"ALTER USER " + user + " DEFAULT ROLE " + role + ";\n" +
								"GRANT CREATE VIEW TO " + user + " WITH ADMIN OPTION;\n" +
								"CREATE TABLE " + table + " (x NUMBER);\n" +
								"GRANT SELECT ON " + table + " TO " + user + ";\n" +
								"GRANT INSERT ON " + table + " TO " + role);

		ICatalogItem users = c.Items.First(m => m.Name == "Users"), roles = c.Items.First(m => m.Name == "Roles");
		ICatalogItem profiles = c.Items.First(m => m.Name == "Profiles"), tablespaces = c.Items.First(m => m.Name == "Tablespaces");
		ICatalogItem userItem = await _ChildAsync(users, user), roleItem = await _ChildAsync(roles, role), pwRoleItem = await _ChildAsync(roles, pwRole);
		ICatalogItem profileItem = await _ChildAsync(profiles, profile), tsItem = await _ChildAsync(tablespaces, ts);
		Assert.That(new[] { userItem, roleItem, profileItem, tsItem, await _ChildAsync(tablespaces, "USERS") }.All(OracleExporter.IsExportable), Is.True);
		Assert.That(new[] { await _ChildAsync(users, "SYS"), await _ChildAsync(roles, "DBA"), await _ChildAsync(profiles, "DEFAULT"), await _ChildAsync(tablespaces, "SYSTEM"),
							(await tablespaces.GetChildrenAsync()).First(m => m.Name.StartsWith("UNDO", StringComparison.Ordinal)), (await c.FindAsync(table, CatalogKind.Table))! }
					.Any(OracleExporter.IsExportable), Is.False);
		Assert.That(OracleExporter.IsExportable(CatalogKind.User) && OracleExporter.IsExportable(OracleKinds.Tablespace), Is.True);

		OracleExportOptions options = new();
		options.Items.AddRange([userItem, pwRoleItem, roleItem, tsItem, profileItem]);
		string script = await new OracleExporter(c, options).GetScriptAsync();
		TestContext.Out.WriteLine(script);

		int at(string text)
		{
			int rval = script.IndexOf(text, StringComparison.Ordinal);
			Assert.That(rval, Is.GreaterThanOrEqualTo(0), text);
			return rval;
		}
		bool hashes = script.Contains("IDENTIFIED BY VALUES", StringComparison.Ordinal);
		Assert.That(script, Does.StartWith("-- Oracle export of users, roles, profiles and tablespaces\n").And.Not.Contain("DROP ").And.Not.Contain("CURRENT_SCHEMA"));
		if(hashes) { Assert.That(script, Does.Contain("keep the script safe").And.Not.Contain("cannot be read")); }
		else
		{
			Assert.That(script, Does.Contain("-- The password hash of " + user + " cannot be read").And.Contain("-- The password hash of " + pwRole + " cannot be read")
									.And.Not.Contain("hash of " + role + " ").And.Not.Contain("keep the script safe"));
		}
		Assert.That(new[] { at("TABLESPACE \"" + ts + "\""), at("CREATE PROFILE \"" + profile + "\""), at("CREATE ROLE \"" + pwRole + "\""), at("CREATE ROLE \"" + role + "\""),
							at("CREATE USER \"" + user + "\""), at("QUOTA 2097152 ON \"" + ts + "\""), at("GRANT \"" + role + "\" TO \"" + pwRole + "\""),
							at("GRANT \"" + role + "\" TO \"" + user + "\" WITH ADMIN OPTION"), at("GRANT CREATE SESSION TO \"" + role + "\""),
							at("GRANT CREATE VIEW TO \"" + user + "\" WITH ADMIN OPTION"), at("ALTER USER \"" + user + "\" DEFAULT ROLE \"" + role + "\""),
							at("-- Object privileges of the users and roles"), at("GRANT SELECT ON \"" + owner + "\".\"" + table + "\" TO \"" + user + "\"") },
					Is.Ordered, "Tablespaces, profiles, roles, users, quotas, granted roles, system privileges, default roles, object privileges.");
		at("GRANT INSERT ON \"" + owner + "\".\"" + table + "\" TO \"" + role + "\"");

		OracleExportOptions withTable = new() { Data = false };
		withTable.Items.AddRange([userItem, (await c.FindAsync(table, CatalogKind.Table))!]);
		string both = await new OracleExporter(c, withTable).GetScriptAsync();
		Assert.That(both, Does.StartWith("-- Oracle export of " + owner + "\n"));
		Assert.That(both.IndexOf("CREATE USER", StringComparison.Ordinal), Is.LessThan(both.IndexOf("CREATE TABLE", StringComparison.Ordinal)));
		Assert.That(System.Text.RegularExpressions.Regex.Matches(both, "GRANT SELECT ON [^\\n]*\"" + table + "\" TO \"" + user + "\"").Count, Is.EqualTo(1),
					"Privileges on exported objects are written with the objects only.");
		Assert.That(both, Does.Not.Contain("-- Object privileges of the users and roles"));

		OracleExportOptions noPrivileges = new() { Privileges = false };
		noPrivileges.Items.Add(userItem);
		Assert.That(await new OracleExporter(c, noPrivileges).GetScriptAsync(), Does.Contain("CREATE USER").And.Contain("QUOTA").And.Not.Contain("GRANT").And.Not.Contain("DEFAULT ROLE"));
		OracleExportOptions dataOnly = new() { Structure = false };
		dataOnly.Items.Add(userItem);
		Assert.That(await new OracleExporter(c, dataOnly).GetScriptAsync(), Does.Not.Contain("CREATE USER"));

		OracleExportOptions folders = new() { Privileges = false };
		folders.Items.AddRange([users, roles, profiles, tablespaces]);
		string all = await new OracleExporter(c, folders).GetScriptAsync();
		Assert.That(all, Does.Contain("CREATE USER \"" + user + "\"").And.Contain("CREATE ROLE \"" + role + "\"").And.Contain("CREATE PROFILE \"" + profile + "\"")
							 .And.Contain("TABLESPACE \"" + ts + "\"").And.Contain("TABLESPACE \"USERS\""));
		Assert.That(all, Does.Not.Contain("CREATE USER \"SYS\"").And.Not.Contain("CREATE ROLE \"DBA\"").And.Not.Contain("PROFILE \"DEFAULT\"").And.Not.Contain("TABLESPACE \"SYSTEM\"")
							 .And.Not.Contain("UNDO"));

		await _ExecuteAsync(ip, dropServer);
		OracleScriptResult result = await new OracleImporter(c).ExecuteScriptAsync(script);
		Assert.That(result.Errors.Select(m => m.Line + ": " + m.Message + "\n" + m.Statement), Is.Empty);

		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT default_tablespace, profile FROM dba_users WHERE username = '" + user + "';\n" +
												  "SELECT max_bytes FROM dba_ts_quotas WHERE username = '" + user + "';\n" +
												  "SELECT granted_role || ':' || admin_option || ':' || default_role FROM dba_role_privs WHERE grantee = '" + user + "' ORDER BY granted_role;\n" +
												  "SELECT privilege || ':' || admin_option FROM dba_sys_privs WHERE grantee = '" + user + "';\n" +
												  "SELECT privilege FROM dba_tab_privs WHERE grantee = '" + user + "' AND table_name = '" + table + "';\n" +
												  "SELECT privilege FROM dba_tab_privs WHERE grantee = '" + role + "' AND table_name = '" + table + "';\n" +
												  "SELECT authentication_type FROM dba_roles WHERE role = '" + pwRole + "'")),
					Is.EqualTo(new List<object?[]> { new object?[] { ts, profile }, new object?[] { _Odbc ? 2097152d : 2097152m },
													 new object?[] { role + ":YES:YES" }, new object?[] { pwRole + ":NO:NO" }, new object?[] { "CREATE VIEW:YES" },
													 new object?[] { "SELECT" }, new object?[] { "INSERT" }, new object?[] { hashes ? "PASSWORD" : "NONE" } }));

		if(_Odbc || (!hashes)) { return; }
		System.Data.Common.DbConnectionStringBuilder login = new() { ConnectionString = Environment.GetEnvironmentVariable(_ADMIN_VARIABLE)! };
		login["User Id"] = user;
		login["Password"] = "User pw 1";
		login.Remove("DBA Privilege");
		await using OracleProvider up = new() { EnhancedConnectionString = login.ConnectionString };
		await up.OpenAsync();
		Assert.That(await ((OracleCatalog) up.Catalog).GetCurrentSchemaAsync(), Is.EqualTo(user), "The password hash has been exported.");
	}


	/// <summary>Tests the import of a script: SQL*Plus commands are skipped or executed (<c>EXEC</c>), errors are reported with
	///          their lines, compilation errors are errors, the script goes on after errors or stops and rolls back, and the
	///          current schema is reset.</summary>
	[Test]
	public async Task Import_Script()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		string t = _Prefix + "_T", r = _Prefix + "_R";
		_Drops.AddRange(["DROP PROCEDURE " + r, "DROP TABLE " + t + " PURGE"]);
		await _ExecuteAsync(ip, "CREATE TABLE " + t + " (x NUMBER PRIMARY KEY)");

		string script = "SET DEFINE OFF\nPROMPT go\n" +
						"INSERT INTO " + t + " VALUES (1);\n" +
						"INSERT INTO " + t + " VALUES (1);\n" +
						"CREATE PROCEDURE " + r + " AS BEGIN INSERT INTO " + t + " VALUES (missing); END;\n/\n" +
						"EXEC INSERT INTO " + t + " VALUES (2)\n" +
						"INSERT INTO " + t + " VALUES (3);\n";
		OracleImporter importer = new(p.Catalog);
		OracleScriptResult result = await importer.ExecuteScriptAsync(script, new OracleScriptOptions() { StopOnError = false });
		Assert.That(result.Statements, Is.EqualTo(7));
		Assert.That(result.Skipped, Is.EqualTo(2));
		Assert.That(result.Executed, Is.EqualTo(3));
		Assert.That(result.Errors.Select(m => (m.Number, m.Line)), Is.EqualTo(new[] { (4, 4), (5, 5) }));
		Assert.That(result.Errors[0].Message, Does.Contain("ORA-00001"));
		Assert.That(result.Errors[1].Message, Does.Contain("compilation errors"));
		Assert.That(result.Stopped || result.RolledBack, Is.False);
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(3m));

		result = await importer.ExecuteScriptAsync("INSERT INTO " + t + " VALUES (10);\nINSERT INTO " + t + " VALUES (1);\nINSERT INTO " + t + " VALUES (11);\n");
		Assert.That(result.Executed, Is.EqualTo(1));
		Assert.That(result.Stopped && result.RolledBack, Is.True);
		Assert.That(result.Errors.Single().Line, Is.EqualTo(2));
		Assert.That(_Rows(await _ExecuteAsync(ip, "SELECT COUNT(*) FROM " + t))[0][0], Is.EqualTo(3m));

		result = await importer.ExecuteScriptAsync("ALTER SESSION SET CURRENT_SCHEMA = SYSTEM;\nSELECT 1 FROM DUAL;\n");
		Assert.That(result.Errors, Is.Empty);
		Assert.That(await ((OracleCatalog) p.Catalog).GetCurrentSchemaAsync(), Is.EqualTo(await _SessionUserAsync(p)));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods: OR7                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the text that the Oracle ODBC driver sends, the positions in it, the text that is sent for stored PL/SQL
	///          objects through other drivers and the detection of Oracle errors by message.</summary>
	[Test]
	public void Guest_Texts()
	{
		string text = "BEGIN\n  x  :=\t'a  b'; /* c\n d */ \"Q  R\" := 1;\r\nEND;";
		(string sent, int[] map) = OracleInterpreter._GetDriverText(text);
		Assert.That(sent, Is.EqualTo("BEGIN\n x := 'a  b'; \"Q  R\" := 1; \nEND;"));
		Assert.That(map[sent.IndexOf("\"Q")], Is.EqualTo(text.IndexOf("\"Q")));
		Assert.That(OracleInterpreter._GetDriverText("a/**/b */c").Text, Is.EqualTo("a c"));

		Exception error = new("ORA-06550: line 2, column 15:\nPLS-00201");
		Assert.That(OracleInterpreter._GetPlSqlPosition(error, text, true), Is.EqualTo(text.IndexOf("\"Q")));
		Assert.That(OracleInterpreter._GetPlSqlPosition(new Exception("ORA-06550: line 2, column 2:"), text, true), Is.EqualTo(text.IndexOf("x")));

		Assert.That(OracleCatalog._GetGuestText("SELECT 1 FROM dual"), Is.EqualTo("SELECT 1 FROM dual"));
		Assert.That(OracleCatalog._GetGuestText("CREATE PROCEDURE p AS\nBEGIN x := 'a'; END;"), Is.EqualTo("BEGIN EXECUTE IMMEDIATE 'CREATE PROCEDURE p AS\nBEGIN x := ''a''; END;'; END;"));
		string large = OracleCatalog._GetGuestText("CREATE VIEW v AS SELECT '" + new string('y', 20000) + "' x FROM dual");
		Assert.That(large, Does.StartWith("DECLARE s CLOB; BEGIN s := 'CREATE VIEW"));
		Assert.That(large, Does.Contain("; s := s || '"));
		Assert.That(large, Does.EndWith("; EXECUTE IMMEDIATE s; END;"));

		Exception odbc = new("Bulk failed", new Exception("[HY000] [Oracle][ODBC][Ora]ORA-01466: unable to read data - table definition has changed"));
		Assert.That(OracleCatalog._IsError(odbc, 1466), Is.True);
		Assert.That(OracleCatalog._IsError(odbc, 1465), Is.False);
	}


	/// <summary>Tests that PL/SQL source is stored as written, with comments and indentation, through the interpreter, the
	///          catalog and the importer; also source longer than a literal.</summary>
	[Test]
	public async Task Source_StoredAsWritten()
	{
		OracleProvider p = await _OpenAsync();
		ISqlInterpreter it = p.CreateInterpreter();
		string a = _Prefix + "_A", b = _Prefix + "_B", c = _Prefix + "_C";
		_Drops.AddRange(["DROP PROCEDURE " + a, "DROP PROCEDURE " + b, "DROP PROCEDURE " + c]);

		string source(string name, int lines) => ("PROCEDURE " + name + " AS\n    -- it's   a  comment\n    x  NUMBER;\t/* block\n   comment */\nBEGIN\n" +
												  string.Concat(Enumerable.Range(0, lines).Select(m => "    x  :=  " + m + ";   -- 'line'  " + m + "\n")) + "END;");
		async Task<string> stored(string name)
		{
			List<object?[]> rows = _Rows(await _RunAsync(it, "SELECT text FROM user_source WHERE name = '" + name + "' AND type = 'PROCEDURE' ORDER BY line"));
			return string.Concat(rows.Select(m => (string) m[0]!));
		}

		await _ExecuteAsync(it, "CREATE OR REPLACE " + source(a, 2) + "\n/");
		Assert.That(await stored(a), Is.EqualTo(source(a, 2)));

		await ((OracleCatalog) p.Catalog).ExecuteScriptAsync(["CREATE OR REPLACE " + source(b, 400)]);
		Assert.That(await stored(b), Is.EqualTo(source(b, 400)));

		OracleScriptResult result = await new OracleImporter(p.Catalog).ExecuteScriptAsync("CREATE OR REPLACE " + source(c, 3) + "\n/\n");
		Assert.That(result.Errors, Is.Empty);
		Assert.That(await stored(c), Is.EqualTo(source(c, 3)));
	}
}
