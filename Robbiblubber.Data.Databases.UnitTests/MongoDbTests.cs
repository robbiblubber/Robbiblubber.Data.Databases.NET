namespace Robbiblubber.Data.Databases.UnitTests;

using MongoDB.Bson;
using MongoDB.Driver;

using Robbiblubber.Data.Databases.MongoDb;
using Robbiblubber.Data.MongoDb;
using Robbiblubber.Spellbook;

using SqlError = Robbiblubber.Data.Databases.SqlError;



/// <summary>This class tests the MongoDB provider, its language and its interpreter.</summary>
/// <remarks><para>The tests that need a server run only if the environment variable <c>RQOON_TEST_MONGODB</c> holds a connection
///          string of a replica set, for example <c>mongodb://127.0.0.1:27017/?replicaSet=rs0</c>; otherwise they are ignored. Each
///          test works in a database of its own, which is dropped afterwards.</para>
///          <para>Optional: <c>RQOON_TEST_MONGODB_SHARDED</c> with the connection string of a <c>mongos</c>,
///          <c>RQOON_TEST_MONGODB_AUTH</c> with the URI of a server with access control including user and password (for example
///          <c>mongodb://root:secret@127.0.0.1:27040/?authSource=admin</c>; a replica set whose members are known under names the
///          test machine cannot resolve needs <c>directConnection=true</c>), and <c>RQOON_TEST_MONGODB_TLS</c> with host and
///          port of a server that requires TLS and accepts X.509 users, followed by a semicolon and a folder with <c>ca.pem</c>
///          and <c>client.pem</c> (for example <c>localhost:27050;C:\certs</c>).</para></remarks>
[NonParallelizable]
public class MongoDbTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_MONGODB";

	/// <summary>Name of the environment variable with the connection string of a mongos.</summary>
	private const string _SHARDED_VARIABLE = "RQOON_TEST_MONGODB_SHARDED";

	/// <summary>Name of the environment variable with the URI of a server with access control.</summary>
	private const string _AUTH_VARIABLE = "RQOON_TEST_MONGODB_AUTH";

	/// <summary>Name of the environment variable with the server and the certificates for TLS.</summary>
	private const string _TLS_VARIABLE = "RQOON_TEST_MONGODB_TLS";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Providers to close after the test.</summary>
	private readonly List<MongoDbProvider> _Providers = [];

	/// <summary>Database of the test.</summary>
	private string _Database = string.Empty;



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Executes a script and collects its results.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <param name="script">Script.</param>
	/// <param name="stopOnError">Determines if the script stops at the first error.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns the run.</returns>
	private static async Task<SqlRun> _RunAsync(ISqlInterpreter interpreter, string script, bool stopOnError = true, CancellationToken cancellationToken = default)
	{
		SqlRun rval = new(script);
		await rval.CollectAsync(interpreter.ExecuteAsync(script, new SqlExecutionOptions() { StopOnError = stopOnError }, cancellationToken), cancellationToken);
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


	/// <summary>Gets the texts of the messages of a run.</summary>
	/// <param name="run">Run.</param>
	/// <returns>Returns the texts.</returns>
	private static List<string> _Messages(SqlRun run)
	{
		return run.Results.OfType<SqlMessage>().Select(m => m.Text).ToList();
	}


	/// <summary>Gets the value of a column in the first row of the last table of a run.</summary>
	/// <param name="run">Run.</param>
	/// <param name="column">Column name.</param>
	/// <returns>Returns the value.</returns>
	private static object? _Value(SqlRun run, string column)
	{
		SqlTable t = run.Tables[^1];
		int i = t.Columns.ToList().FindIndex(m => (m.Name == column));
		Assert.That(i, Is.GreaterThanOrEqualTo(0), "Column " + column + " not found: " + string.Join(", ", t.Columns.Select(m => m.Name)));
		return t.Rows[0][i];
	}


	/// <summary>Gets the statements of a script.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns the statements.</returns>
	private static List<SqlStatement> _Split(string script)
	{
		return MongoDbLanguage.Instance.Split(script).ToList();
	}


	/// <summary>Creates a provider for the hosts of a URI without its user information; the options <c>directConnection</c> and
	///          <c>replicaSet</c> of the URI are taken over.</summary>
	/// <param name="uri">URI.</param>
	/// <returns>Returns the provider.</returns>
	/// <remarks>Without <c>directConnection</c>, the driver contacts the members of a replica set under the names of the replica
	///          set configuration (for example a container name), which the test machine may not resolve.</remarks>
	private static MongoDbProvider _HostProvider(string uri)
	{
		string rest = MongoDbProvider._SplitUserInfo(uri)!.Value.Uri.Split("://", 2)[1];
		int query = rest.IndexOf('?');
		MongoDbProvider rval = new() { Server = rest.Split('/', '?')[0] };

		if(query >= 0)
		{
			foreach(string i in rest[(query + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
			{
				string[] pair = i.Split('=', 2);
				string value = ((pair.Length > 1) ? Uri.UnescapeDataString(pair[1]) : string.Empty);

				if(pair[0].Equals("directConnection", StringComparison.OrdinalIgnoreCase))
				{
					rval.DirectConnection = value.Equals("true", StringComparison.OrdinalIgnoreCase);
				}
				else if(pair[0].Equals("replicaSet", StringComparison.OrdinalIgnoreCase)) { rval.ReplicaSet = value; }
			}
		}
		return rval;
	}


	/// <summary>Gets a connection string from the environment, or ignores the test.</summary>
	/// <param name="variable">Name of the environment variable.</param>
	/// <returns>Returns the connection string.</returns>
	private static string _GetConnectionString(string variable)
	{
		string? rval = Environment.GetEnvironmentVariable(variable);
		if(string.IsNullOrWhiteSpace(rval)) { Assert.Ignore("No test server (" + variable + ")."); }
		return rval!;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider on the test server in the database of the test, or ignores the test.</summary>
	/// <param name="variable">Name of the environment variable.</param>
	/// <returns>Returns the provider.</returns>
	private async Task<MongoDbProvider> _OpenAsync(string variable = _ENVIRONMENT_VARIABLE)
	{
		MongoDbProvider rval = new() { EnhancedConnectionString = "Uri=" + _GetConnectionString(variable) + ";Database=" + _Database };
		await rval.OpenAsync();
		_Providers.Add(rval);
		return rval;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider.</summary>
	[OneTimeSetUp]
	public void OneTimeSetUp()
	{
		if(DbProviders.Find(typeof(MongoDbProvider)) is null) { DbProviders.Register(new MongoDbProviderDescriptor()); }
	}


	/// <summary>Chooses the database of the test.</summary>
	[SetUp]
	public void SetUp()
	{
		_Database = "rqoon_test_" + Guid.NewGuid().ToString("N")[..8];
	}


	/// <summary>Drops the database of the test and closes the providers.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownAsync()
	{
		foreach(MongoDbProvider i in _Providers)
		{
			try
			{
				if(i.State == DbProviderState.OPEN)
				{
					if(i.Transaction is not null) { await i.RollbackAsync(); }
					var db = ((MongoDbConnection) i.Connection).Client.GetDatabase(_Database);
					await db.RunCommandAsync<BsonDocument>(new BsonDocument("dropAllUsersFromDatabase", 1));
					await db.RunCommandAsync<BsonDocument>(new BsonDocument("dropAllRolesFromDatabase", 1));
					await ((MongoDbConnection) i.Connection).Client.DropDatabaseAsync(_Database);
				}
				await i.CloseAsync();
			}
			catch(Exception) {}
		}
		_Providers.Clear();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// language                                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Statements end at semicolons and line ends; chains on the next line, open brackets and operators go on.</summary>
	[Test]
	public void Split_LinesAndSemicolons()
	{
		List<SqlStatement> s = _Split("use shop\n" +
									  "db.people.find({ age: { $gt: 30 } })\n" +
									  "  .sort({ name: 1 })\n" +
									  "\n" +
									  "db.people.insertOne({\n  name: 'Ann',\n  age: 31\n}); db.people.countDocuments({})\n" +
									  "const x = 1 +\n  2\n" +
									  "show collections");

		Assert.That(s.Select(m => m.Text), Is.EqualTo(new[]
		{
			"use shop",
			"db.people.find({ age: { $gt: 30 } })\n  .sort({ name: 1 })",
			"db.people.insertOne({\n  name: 'Ann',\n  age: 31\n})",
			"db.people.countDocuments({})",
			"const x = 1 +\n  2",
			"show collections"
		}));
		Assert.That(s.Select(m => m.Kind), Is.EqualTo(new[]
		{
			SqlStatementKind.OTHER, SqlStatementKind.QUERY, SqlStatementKind.DML, SqlStatementKind.QUERY, SqlStatementKind.OTHER, SqlStatementKind.OTHER
		}));
		Assert.That(s.Select(m => m.Verb), Is.EqualTo(new[] { "USE", "FIND", "INSERTONE", "COUNTDOCUMENTS", "CONST", "SHOW" }));
		Assert.That(s[2].Start, Is.EqualTo("use shop\ndb.people.find({ age: { $gt: 30 } })\n  .sort({ name: 1 })\n\n".Length));
	}


	/// <summary>Blocks of JavaScript stay together.</summary>
	[Test]
	public void Split_JavaScriptBlocks()
	{
		List<SqlStatement> s = _Split("function add(a, b)\n{\n  return a + b\n}\n" +
									  "if (add(1, 2) > 2)\n  print('big')\nelse\n  print('small')\n" +
									  "for (const p of db.people.find())\n{\n  printjson(p)\n}\n" +
									  "try {\n  db.x.drop()\n}\ncatch (e) {\n  print(e)\n}\nfinally {\n  print('done')\n}\n" +
									  "let i = 0\ndo {\n  i++\n}\nwhile (i < 3)\n" +
									  "const f = (x) =>\n  x * 2\n" +
									  "/set n = 5\n" +
									  "db.a.find(); // comment ; here\n" +
									  "db.a.find({ s: 'a;b', r: /;/ })");

		Assert.That(s.Select(m => m.Text.Split('\n')[0]), Is.EqualTo(new[]
		{
			"function add(a, b)", "if (add(1, 2) > 2)", "for (const p of db.people.find())", "try {", "let i = 0", "do {", "const f = (x) =>", "/set n = 5",
			"db.a.find()", "db.a.find({ s: 'a;b', r: /;/ })"
		}));
		Assert.That(s[1].Text, Does.EndWith("print('small')"));
		Assert.That(s[3].Text, Does.EndWith("print('done')\n}"));
		Assert.That(s[5].Text, Does.EndWith("while (i < 3)"));
		Assert.That(s[7].Kind, Is.EqualTo(SqlStatementKind.CLIENT_COMMAND));
		Assert.That(s[7].Verb, Is.EqualTo("set"));
		Assert.That(s[3].Kind, Is.EqualTo(SqlStatementKind.DDL));
	}


	/// <summary>The language reads the tokens of JavaScript.</summary>
	[Test]
	public void Tokens()
	{
		string text = "db.a.find({ n: /^A\\/b/i, d: x / 2 / y, s: \"q\\\"\", t: `a${b}`, p: @age, $gt: 1.5e3 }) // c\n/* b */ 'open";
		List<(SqlTokenKind Kind, string Text)> t = MongoDbLanguage.Instance.Tokenize(text).Where(m => m.Kind != SqlTokenKind.WHITESPACE)
															   .Select(m => (m.Kind, m.GetText(text))).ToList();

		Assert.That(t, Does.Contain((SqlTokenKind.STRING, "/^A\\/b/i")));
		Assert.That(t, Does.Contain((SqlTokenKind.OPERATOR, "/")));
		Assert.That(t, Does.Contain((SqlTokenKind.STRING, "\"q\\\"\"")));
		Assert.That(t, Does.Contain((SqlTokenKind.STRING, "`a${b}`")));
		Assert.That(t, Does.Contain((SqlTokenKind.PARAMETER, "@age")));
		Assert.That(t, Does.Contain((SqlTokenKind.IDENTIFIER, "$gt")));
		Assert.That(t, Does.Contain((SqlTokenKind.NUMBER, "1.5e3")));
		Assert.That(t, Does.Contain((SqlTokenKind.COMMENT, "// c")));
		Assert.That(t, Does.Contain((SqlTokenKind.COMMENT, "/* b */")));
		Assert.That(t[^1], Is.EqualTo((SqlTokenKind.UNKNOWN, "'open")));

		Assert.That(MongoDbLanguage.Instance.DataTypes.Contains("$gt"), Is.True);
		Assert.That(MongoDbLanguage.Instance.Functions.Contains("insertOne"), Is.True);
		Assert.That(MongoDbLanguage.Instance.Functions.Contains("ObjectId"), Is.True);
		Assert.That(MongoDbLanguage.Instance.Keywords.Contains("const"), Is.True);
		Assert.That(MongoDbLanguage.Instance.GetSignatures("find"), Has.Count.EqualTo(4));
		Assert.That(MongoDbLanguage.Instance.GetBindReferences("db.a.find({ a: @age, b: '@x' })", "@").Select(m => m.Name), Is.EqualTo(new[] { "age" }));
	}


	/// <summary>Statements are classified by their methods; transaction methods are transaction control.</summary>
	[Test]
	public void Classify()
	{
		(SqlStatementKind, string) c(string text)
		{
			SqlStatement s = _Split(text).Single();
			return (s.Kind, s.Verb);
		}

		Assert.That(c("db.a.updateMany({}, { $set: { x: 1 } })"), Is.EqualTo((SqlStatementKind.DML, "UPDATEMANY")));
		Assert.That(c("db.a.aggregate([{ $match: {} }])"), Is.EqualTo((SqlStatementKind.QUERY, "AGGREGATE")));
		Assert.That(c("db.a.aggregate([{ $match: {} }, { $out: 'b' }])"), Is.EqualTo((SqlStatementKind.DDL, "AGGREGATE")));
		Assert.That(c("db.a.createIndex({ x: 1 })"), Is.EqualTo((SqlStatementKind.DDL, "CREATEINDEX")));
		Assert.That(c("db.createUser({ user: 'u', pwd: 'p', roles: [] })"), Is.EqualTo((SqlStatementKind.DCL, "CREATEUSER")));
		Assert.That(c("rs.status()"), Is.EqualTo((SqlStatementKind.OTHER, "STATUS")));
		Assert.That(c("db.getMongo().startSession().startTransaction()"), Is.EqualTo((SqlStatementKind.TRANSACTION, MongoDbLanguage.BEGIN_VERB)));
		Assert.That(c("db.getMongo().startSession().commitTransaction()"), Is.EqualTo((SqlStatementKind.TRANSACTION, MongoDbLanguage.COMMIT_VERB)));
		Assert.That(c("db.getMongo().startSession().abortTransaction()"), Is.EqualTo((SqlStatementKind.TRANSACTION, MongoDbLanguage.ROLLBACK_VERB)));
		Assert.That(c("db.getMongo().startSession().withTransaction(s => s.getDatabase('x').a.insertOne({}))").Item1, Is.EqualTo(SqlStatementKind.DML));
		Assert.That(MongoDbLanguage.Instance._ManagesTransaction(_Split("db.getMongo().startSession().withTransaction(s => s.getDatabase('x').a.insertOne({}))")[0]), Is.True);
	}


	/// <summary>Statements with names the shell syntax does not know need JavaScript.</summary>
	[Test]
	public void NeedsJavaScript()
	{
		MongoDbLanguage l = MongoDbLanguage.Instance;

		Assert.That(l._NeedsJavaScript("db.people.find({ age: { $gt: 30 }, _id: ObjectId('6566e4c2a1b2c3d4e5f60718') }).sort({ name: -1 })"), Is.False);
		Assert.That(l._NeedsJavaScript("show dbs"), Is.False);
		Assert.That(l._NeedsJavaScript("use shop"), Is.False);
		Assert.That(l._NeedsJavaScript("rs.status()"), Is.False);
		Assert.That(l._NeedsJavaScript("db.a.find({ a: @age, b: true, c: null })"), Is.False);
		Assert.That(l._NeedsJavaScript("x"), Is.True);
		Assert.That(l._NeedsJavaScript("db.a.find({ age: limit })"), Is.True);
		Assert.That(l._NeedsJavaScript("print('a')"), Is.True);
		Assert.That(l._NeedsJavaScript("const a = 1"), Is.True);
		Assert.That(l._NeedsJavaScript("db.a.find().forEach(p => printjson(p))"), Is.True);
	}


	/// <summary>Complete and incomplete input, as the shell and the editor test it.</summary>
	[Test]
	public void Completeness()
	{
		bool complete(string text) => (_Split(text + "\nSELECT 1").Count > _Split(text).Count);

		Assert.That(complete("db.a.find()"), Is.True);
		Assert.That(complete("db.a.find({"), Is.False);
		Assert.That(complete("db.a.find({ a: 1 })\n  .sort({ a: 1 })"), Is.True);
		Assert.That(complete("const x = 1 +"), Is.False);
		Assert.That(complete("function f() {"), Is.False);
		Assert.That(complete("db.a.find({ s: 'abc"), Is.True);
	}


	/// <summary>Names and literals are written in the shell syntax.</summary>
	[Test]
	public void QuoteAndLiterals()
	{
		MongoDbLanguage l = MongoDbLanguage.Instance;

		Assert.That(l.QuoteIdentifier("people"), Is.EqualTo("people"));
		Assert.That(l.QuoteIdentifier("order items"), Is.EqualTo("\"order items\""));
		Assert.That(l.QuoteQualifiedName("db", "people"), Is.EqualTo("db.people"));
		Assert.That(l.QuoteQualifiedName("db", "order-items"), Is.EqualTo("db[\"order-items\"]"));
		Assert.That(l.FormatLiteral("O'Brien \"x\""), Is.EqualTo("\"O'Brien \\\"x\\\"\""));
		Assert.That(l.FormatLiteral(null), Is.EqualTo("null"));
		Assert.That(l.FormatLiteral(5000000000L), Is.EqualTo("NumberLong(\"5000000000\")"));
		Assert.That(l.FormatLiteral(1.5m), Is.EqualTo("NumberDecimal(\"1.5\")"));
		Assert.That(l.FormatLiteral(new DateTime(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc)), Is.EqualTo("ISODate(\"2026-11-28T10:00:00.000Z\")"));
		Assert.That(l.FormatLiteral(new byte[] { 1, 2 }), Is.EqualTo("BinData(0, \"AQI=\")"));
		Assert.That(l.GetSavepointStatement("x"), Is.Null);
		Assert.That(l.GetExpressionQuery("1 + 1"), Is.EqualTo("1 + 1"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// provider                                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>The settings make up the connection string.</summary>
	[Test]
	public void ConnectionString()
	{
		MongoDbProvider p = new() { Server = "h1:27017, h2:27018", Database = "shop", Username = "ann", Password = "pw;1", AuthSource = "admin", ReplicaSet = "rs0",
									ReadPreference = MongoDbReadPreference.SECONDARY_PREFERRED, WriteConcern = "majority", ResultShape = MongoDbResultShape.DOCUMENT };
		MongoDbConnectionStringBuilder cs = new(p.ConnectionString);

		Assert.That(cs.Host, Is.EqualTo("h1:27017, h2:27018"));
		Assert.That(cs.Database, Is.EqualTo("shop"));
		Assert.That(cs.User, Is.EqualTo("ann"));
		Assert.That(cs.Password, Is.EqualTo("pw;1"));
		Assert.That(cs.AuthSource, Is.EqualTo("admin"));
		Assert.That(cs.ReplicaSet, Is.EqualTo("rs0"));
		Assert.That(cs.ReadPreference, Is.EqualTo("SecondaryPreferred"));
		Assert.That(cs.WriteConcern, Is.EqualTo("majority"));
		Assert.That(cs.ResultShape, Is.EqualTo(MongoDbResultShape.DOCUMENT));
		Assert.That(cs.AppName, Is.EqualTo("rqoon"));
		Assert.That(cs.AllowFileAccess, Is.True);
		Assert.That(p.SupportsCredentials, Is.True);
		Assert.That(p.GetUserName(), Is.EqualTo("ann"));

		p = new() { Server = "cluster0.example.mongodb.net", UseSrv = true, Authentication = MongoDbAuthentication.X509, TlsCertificateFile = "c:\\certs\\me.pem" };
		cs = new(p.ConnectionString);
		Assert.That(cs.UseSrv, Is.True);
		Assert.That(cs.AuthMechanism, Is.EqualTo("MONGODB-X509"));
		Assert.That(cs.AuthSource, Is.EqualTo("$external"));
		Assert.That(cs.Tls, Is.True);
		Assert.That(cs.TlsCertificateFile, Is.EqualTo("c:\\certs\\me.pem"));
		Assert.That(cs.User, Is.Empty);
		Assert.That(p.SupportsCredentials, Is.False);

		p = new() { Authentication = MongoDbAuthentication.NONE, Username = "x" };
		Assert.That(new MongoDbConnectionStringBuilder(p.ConnectionString).User, Is.Empty);
		Assert.That(p.SupportsCredentials, Is.False);
	}


	/// <summary>User and password of a URI become keywords; the sign-in dialog can replace them, and they are not saved.</summary>
	[Test]
	public void EnhancedUri()
	{
		MongoDbProvider p = new() { EnhancedConnectionString = "mongodb://ann:p%40ss@db1:27017,db2:27017/shop?replicaSet=rs0" };
		MongoDbConnectionStringBuilder cs = new(p.ConnectionString);

		Assert.That(cs.Uri, Is.EqualTo("mongodb://db1:27017,db2:27017/shop?replicaSet=rs0"));
		Assert.That(cs.User, Is.EqualTo("ann"));
		Assert.That(cs.Password, Is.EqualTo("p@ss"));
		Assert.That(cs.AppName, Is.EqualTo("rqoon"));
		Assert.That(p.GetUserName(), Is.EqualTo("ann"));
		Assert.That(p.SupportsCredentials, Is.True);

		p.SetCredentials("bob", "secret");
		cs = new(p.ConnectionString);
		Assert.That(cs.User, Is.EqualTo("bob"));
		Assert.That(cs.Password, Is.EqualTo("secret"));
		p.ClearCredentials();

		DdnElement e = Ddn.Create();
		p.Save(e);
		MongoDbProvider q = new();
		q.Load(e);
		Assert.That(q.EnhancedConnectionString, Is.EqualTo("mongodb://ann@db1:27017,db2:27017/shop?replicaSet=rs0"));

		p = new() { EnhancedConnectionString = "Uri=\"mongodb://ann:pw@db1/?tls=true\";Tls Certificate Password=x;App Name=me" };
		e = Ddn.Create();
		p.Save(e);
		q = new();
		q.Load(e);
		cs = new(q.EnhancedConnectionString);
		Assert.That(cs.Uri, Is.EqualTo("mongodb://ann@db1/?tls=true"));
		Assert.That(cs.TlsCertificatePassword, Is.Empty);
		Assert.That(cs.AppName, Is.EqualTo("me"));

		p.SaveSecrets = true;
		e = Ddn.Create();
		p.Save(e);
		q = new();
		q.Load(e);
		Assert.That(q.EnhancedConnectionString, Is.EqualTo(p.EnhancedConnectionString));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// server                                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>The catalog shows the server with its properties.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Server()
	{
		MongoDbProvider p = await _OpenAsync();
		ICatalogItem server = p.Catalog.Items.Single();
		IReadOnlyList<CatalogProperty> props = await server.GetPropertiesAsync();

		Assert.That(server.Kind, Is.EqualTo(CatalogKind.Server));
		Assert.That(props.Single(m => m.Key == "version").Value, Does.StartWith("8."));
		Assert.That(props.Single(m => m.Key == "topology").Value, Does.Contain("rs0").Or.Contain("Replica"));
		Assert.That(props.Single(m => m.Key == "database").Value, Is.EqualTo(_Database));
		Assert.That(props.Single(m => m.Key == "transactions").Value, Is.EqualTo("Yes").Or.EqualTo("Ja"));
	}


	/// <summary>The shell syntax and JavaScript, results, messages and variables of the window.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Execute()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter i = p.CreateInterpreter();

		SqlRun run = await _ExecuteAsync(i, "db.people.insertMany([{ _id: 1, name: 'Ann', age: 31 }, { _id: 2, name: 'Bob', age: 25 }, { _id: 3, name: 'Cid', age: 40 }])\n" +
											"db.people.find({ age: { $gt: 30 } }).sort({ name: 1 })\n" +
											"db.people.countDocuments({})");
		Assert.That(run.Tables, Has.Count.EqualTo(3));
		Assert.That(run.Tables[1].Rows.Select(m => m[1]), Is.EqualTo(new[] { "Ann", "Cid" }));
		Assert.That(run.Tables[1].Columns.Select(m => m.Name), Is.EqualTo(new[] { "_id", "name", "age" }));
		Assert.That(Convert.ToInt64(run.Tables[2].Rows[0][0]), Is.EqualTo(3));

		run = await _ExecuteAsync(i, "const names = db.people.find().sort({ _id: 1 }).toArray().map(m => m.name)\n" +
									 "print('first', names[0])\n" +
									 "for (const n of names) { if (n != 'Bob') print(n) }\n" +
									 "names.length * 10");
		Assert.That(_Messages(run), Is.EqualTo(new[] { "first Ann", "Ann", "Cid" }));
		Assert.That(Convert.ToInt64(run.Tables[^1].Rows[0][0]), Is.EqualTo(30));

		run = await _ExecuteAsync(i, "names.join('-')");
		Assert.That(run.Tables[^1].Rows[0][0], Is.EqualTo("Ann-Bob-Cid"));

		run = await _ExecuteAsync(i, "use rqoon_other_" + _Database[^8..] + "\ndb.getName()");
		Assert.That(_Messages(run).Single(), Does.StartWith("switched to db"));
		Assert.That(run.Tables[^1].Rows[0][0], Is.EqualTo("rqoon_other_" + _Database[^8..]));
		await _ExecuteAsync(i, "use " + _Database);
	}


	/// <summary>Bind variables are parameters with <c>@</c>.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task BindVariables()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter i = p.CreateInterpreter();

		await _ExecuteAsync(i, "db.people.insertMany([{ name: 'Ann', age: 31 }, { name: 'Bob', age: 25 }])");
		i.BindVariables.Set(SqlBindVariable.FromValue("age", 30L), SqlBindVariable.FromValue("name", "Bob"));

		SqlRun run = await _ExecuteAsync(i, "db.people.find({ age: { $gt: @age } }, { _id: 0 })");
		Assert.That(run.Tables[0].Rows.Single()[0], Is.EqualTo("Ann"));
		run = await _ExecuteAsync(i, "db.people.find({ name: @name }, { _id: 0, age: 1 })");
		Assert.That(Convert.ToInt64(run.Tables[0].Rows.Single()[0]), Is.EqualTo(25));
	}


	/// <summary>Errors are marked at the position the provider reports.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task ErrorPositions()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter i = p.CreateInterpreter();

		string script = "db.a.find()\ndb.a.find({ a: 1 }).sortt({ a: 1 })";
		SqlRun run = await _RunAsync(i, script);
		SqlError e = run.Results.OfType<SqlError>().Single();
		Assert.That(e.Message, Does.Contain("sortt"));
		Assert.That(e.Position, Is.Not.Null);
		Assert.That(e.Statement!.Text[e.Position!.Value..], Does.StartWith("sortt"));

		run = await _RunAsync(i, "db.a.find({ a: })");
		e = run.Results.OfType<SqlError>().Single();
		Assert.That(e.Position, Is.Not.Null);
		Assert.That(e.Statement!.Text[e.Position!.Value..], Does.StartWith("})"));

		run = await _RunAsync(i, "let q = 1\nq + undefinedName");
		e = run.Results.OfType<SqlError>().Single();
		Assert.That(e.Message, Does.Contain("undefinedName"));
	}


	/// <summary>In manual mode, writes begin the transaction; other commands run outside it,
	///          changes to the structure are refused; rollback undoes the writes only.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task ManualTransactions()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter i = p.CreateInterpreter();
		await _ExecuteAsync(i, "db.t.insertOne({ _id: 0 })");

		i.TransactionMode = SqlTransactionMode.MANUAL;
		await _ExecuteAsync(i, "db.t.find()\nshow collections");
		Assert.That(p.Transaction, Is.Null);

		await _ExecuteAsync(i, "db.t.insertOne({ _id: 1 })");
		Assert.That(p.Transaction, Is.Not.Null);

		SqlRun run = await _ExecuteAsync(i, "show collections\ndb.getCollectionNames()\ndb.t.getIndexes()\ndb.t.countDocuments({})");
		Assert.That(p.Transaction, Is.Not.Null);
		Assert.That(Convert.ToInt64(run.Tables[^1].Rows[0][0]), Is.EqualTo(2));

		run = await _RunAsync(i, "db.t.createIndex({ x: 1 })");
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("transaction"));
		Assert.That(p.Transaction, Is.Not.Null);

		await p.RollbackAsync();
		i.TransactionMode = SqlTransactionMode.AUTO_COMMIT;
		run = await _ExecuteAsync(i, "db.t.countDocuments({})\ndb.t.createIndex({ x: 1 })\ndb.t.getIndexes().length");
		Assert.That(Convert.ToInt64(run.Tables[0].Rows[0][0]), Is.EqualTo(1));
		Assert.That(Convert.ToInt64(run.Tables[^1].Rows[0][0]), Is.EqualTo(2));
		Assert.That(i.TransactionLog.Entries.Count, Is.GreaterThan(0));
	}


	/// <summary>Transaction methods of the session work through the provider; errors of the server abort the transaction.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task TransactionStatements()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter i = p.CreateInterpreter();
		await _ExecuteAsync(i, "db.t.insertOne({ _id: 0 })");

		await _ExecuteAsync(i, "db.getMongo().startSession().startTransaction()\ndb.t.insertOne({ _id: 1 })");
		Assert.That(p.Transaction, Is.Not.Null);
		await _ExecuteAsync(i, "db.getMongo().startSession().abortTransaction()");
		Assert.That(p.Transaction, Is.Null);

		await _ExecuteAsync(i, "db.getMongo().startSession().startTransaction()\ndb.t.insertOne({ _id: 2 })\ndb.getMongo().startSession().commitTransaction()");
		Assert.That(p.Transaction, Is.Null);

		i.TransactionMode = SqlTransactionMode.MANUAL;
		SqlRun run = await _RunAsync(i, "db.t.insertOne({ _id: 3 })\ndb.t.insertOne({ _id: 0 })");
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("duplicate key"));
		Assert.That(run.Results.OfType<SqlMessage>().Any(m => (m.Severity == SqlMessageSeverity.WARNING)), Is.True);
		Assert.That(p.Transaction, Is.Null);
		i.TransactionMode = SqlTransactionMode.AUTO_COMMIT;

		run = await _ExecuteAsync(i, "db.t.find().sort({ _id: 1 }).toArray().map(m => m._id).join(',')");
		Assert.That(run.Tables[^1].Rows[0][0], Is.EqualTo("0,2"));

		run = await _ExecuteAsync(i, "db.getMongo().startSession().withTransaction(s => { s.getDatabase('" + _Database + "').t.insertOne({ _id: 4 }) })\n" +
									 "db.t.countDocuments({})");
		Assert.That(Convert.ToInt64(run.Tables[^1].Rows[0][0]), Is.EqualTo(3));
		Assert.That(run.Results.OfType<SqlMessage>().Where(m => (m.Severity == SqlMessageSeverity.WARNING)), Is.Empty);
		Assert.That(p.Transaction, Is.Null);
	}


	/// <summary>Cancelling stops a running script; the interpreter works afterwards.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Cancel()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter i = p.CreateInterpreter();
		using CancellationTokenSource cts = new(TimeSpan.FromSeconds(1));

		SqlRun cancelled = await _RunAsync(i, "let n = 0\nwhile (true) { n++ }", true, cts.Token);
		Assert.That(cancelled.IsCancelled, Is.True);

		SqlRun run = await _ExecuteAsync(i, "1 + 1");
		Assert.That(Convert.ToInt64(run.Tables[0].Rows[0][0]), Is.EqualTo(2));
	}


	/// <summary>Without JavaScript, only the shell syntax runs.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task WithoutJavaScript()
	{
		_GetConnectionString(_ENVIRONMENT_VARIABLE);
		MongoDbProvider p = new() { EnhancedConnectionString = "Uri=" + _GetConnectionString(_ENVIRONMENT_VARIABLE) + ";Database=" + _Database, JavaScript = false };
		await p.OpenAsync();
		_Providers.Add(p);
		ISqlInterpreter i = p.CreateInterpreter();

		await _ExecuteAsync(i, "db.a.insertOne({ x: 1 })\ndb.a.find()");
		SqlRun run = await _RunAsync(i, "const a = 1");
		Assert.That(run.Results.OfType<SqlError>(), Has.Exactly(1).Items);
	}


	/// <summary>The catalog of a sharded cluster.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Sharded()
	{
		MongoDbProvider p = await _OpenAsync(_SHARDED_VARIABLE);
		IReadOnlyList<CatalogProperty> props = await p.Catalog.Items.Single().GetPropertiesAsync();

		Assert.That(props.Single(m => m.Key == "topology").Value, Does.Contain("Sharded"));

		ISqlInterpreter i = p.CreateInterpreter();
		i.TransactionMode = SqlTransactionMode.MANUAL;
		await _ExecuteAsync(i, "db.t.insertOne({ _id: 1 })\nshow collections");
		Assert.That(p.Transaction, Is.Not.Null);
		await p.CommitAsync();

		SqlRun run = new("x");
		await run.CollectAsync(i.ExecuteAsync("db.t.find({ _id: 1 })\ndb.t.aggregate([{ $group: { _id: null, n: { $sum: 1 } } }])", new SqlExecutionOptions() { Explain = true }));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));
		List<SqlPlan> plans = run.Results.OfType<SqlPlan>().ToList();
		TestContext.Out.WriteLine(string.Join("\n---\n", plans.Select(m => m.ToText())));
		Assert.That(plans.Select(m => m.ToText()), Has.All.Contain("SHARD "));
	}


	/// <summary>Sign-in with user and password; a wrong password is an authentication error.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task SignIn()
	{
		string uri = _GetConnectionString(_AUTH_VARIABLE);
		MongoDbProvider p = new() { EnhancedConnectionString = uri };

		await p.TestAsync();
		string user = p.GetUserName();
		Assert.That(user, Is.Not.Empty);

		p.SetCredentials(user, "wrong-password");
		Exception? error = null;
		try { await p.TestAsync(); }
		catch(Exception ex) { error = ex; }
		Assert.That(error, Is.Not.Null);
		Assert.That(p.IsAuthenticationError(error!), Is.True);

		MongoDbProvider q = _HostProvider(uri);
		q.Username = user;
		q.Password = "wrong";
		q.AuthSource = "admin";
		error = null;
		try { await q.TestAsync(); }
		catch(Exception ex) { error = ex; }
		Assert.That(error, Is.Not.Null);
		Assert.That(q.IsAuthenticationError(error!), Is.True);
	}


	/// <summary>TLS with an own authority and sign-in with a client certificate.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task X509()
	{
		string[] tls = _GetConnectionString(_TLS_VARIABLE).Split(';');
		string folder = tls[1];

		MongoDbProvider p = new() { Server = tls[0], Authentication = MongoDbAuthentication.X509, TlsCAFile = Path.Combine(folder, "ca.pem"),
									TlsCertificateFile = Path.Combine(folder, "client.pem"), DirectConnection = true };
		await p.OpenAsync();
		_Providers.Add(p);
		IReadOnlyList<CatalogProperty> props = await p.Catalog.Items.Single().GetPropertiesAsync();
		Assert.That(props.Single(m => m.Key == "user").Value, Does.StartWith("CN="));

		MongoDbProvider q = new() { Server = tls[0], Authentication = MongoDbAuthentication.NONE, Tls = true, DirectConnection = true, Timeout = 3 };
		Assert.That(async () => await q.TestAsync(), Throws.Exception);

		q.TlsCAFile = Path.Combine(folder, "ca.pem");
		q.TlsCertificateFile = Path.Combine(folder, "client.pem");
		await q.TestAsync();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// catalog                                                                                                          //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets a folder of an item.</summary>
	/// <param name="item">Item.</param>
	/// <param name="symbol">Locale symbol of the folder.</param>
	/// <returns>Returns the children of the folder.</returns>
	private static async Task<IReadOnlyList<ICatalogItem>> _FolderAsync(ICatalogItem item, string symbol)
	{
		CatalogFolder folder = (await item.GetChildrenAsync()).OfType<CatalogFolder>().Single(m => m.LocaleSymbol == symbol);
		return await folder.GetChildrenAsync();
	}


	/// <summary>Creates the objects of the catalog tests.</summary>
	/// <param name="interpreter">Interpreter.</param>
	/// <returns>Returns a task.</returns>
	private static async Task _CreateObjectsAsync(ISqlInterpreter interpreter)
	{
		await _ExecuteAsync(interpreter, "db.createCollection('people', { validator: { $jsonSchema: { required: ['name'], properties: { name: { bsonType: 'string', description: 'Full name' } } } } })\n" +
										 "db.people.insertMany([{ _id: 1, name: 'Ann', age: 31, address: { city: 'Wien', zip: '1010' } }, { _id: 2, name: 'Bob', age: null }, " +
										 "{ _id: 3, name: 'Cid', age: 40, address: { city: 'Graz' } }])\n" +
										 "db.people.createIndex({ name: 1 }, { unique: true })\n" +
										 "db.people.createIndex({ age: -1 }, { name: 'by_age', hidden: true })\n" +
										 "db.createView('adults', 'people', [{ $match: { age: { $gte: 18 } } }])\n" +
										 "db.createCollection('weather', { timeseries: { timeField: 'ts', metaField: 'station', granularity: 'hours' } })\n" +
										 "db.getCollection('order items').insertOne({ _id: 1, qty: 2 })");
	}


	/// <summary>The catalog shows databases, collections, views, time series, fields and indexes.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Catalog()
	{
		MongoDbProvider p = await _OpenAsync();
		await _CreateObjectsAsync(p.CreateInterpreter());

		ICatalogItem server = p.Catalog.Items.Single();
		IReadOnlyList<ICatalogItem> databases = await server.GetChildrenAsync();
		MongoDbDatabaseItem db = databases.OfType<MongoDbDatabaseItem>().Single(m => m.Name == _Database);
		Assert.That(db.Flags.HasFlag(CatalogItemFlag.ON_DEMAND), Is.False);
		Assert.That(databases.Single(m => m.Name == "admin").Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.True);
		Assert.That(db.QualifiedName, Is.EqualTo("db"));
		Assert.That((await db.GetPropertiesAsync()).Single(m => m.Key == "collections").Value, Is.GreaterThanOrEqualTo(3L));

		IReadOnlyList<ICatalogItem> collections = await _FolderAsync(db, "mongodb:folder.collections");
		Assert.That(collections.Select(m => m.Name), Is.EqualTo(new[] { "order items", "people" }));
		Assert.That((await _FolderAsync(db, "databases:folder.views")).Single().Kind, Is.EqualTo(MongoDbKinds.View));
		Assert.That((await _FolderAsync(db, "mongodb:folder.timeseries")).Single().Name, Is.EqualTo("weather"));

		MongoDbCollectionItem people = (MongoDbCollectionItem) collections[1];
		Assert.That(people.QualifiedName, Is.EqualTo("db.people"));
		Assert.That(((MongoDbCollectionItem) collections[0]).QualifiedName, Is.EqualTo("db.getCollection(\"order items\")"));
		Assert.That(SqlCatalogCache.IsTable(people), Is.True);
		Assert.That(people.IsUpdatable, Is.True);
		Assert.That(await people.GetKeyColumnsAsync(), Is.EqualTo(new[] { "_id" }));

		IReadOnlyList<IColumnItem> fields = await people.GetColumnsAsync();
		Assert.That(fields.Select(m => m.Name), Is.EqualTo(new[] { "_id", "name", "age", "address" }));
		Assert.That(fields[0].Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY), Is.True);
		Assert.That(fields[1].Flags.HasFlag(CatalogItemFlag.NOT_NULL), Is.True);
		Assert.That(fields[2].Flags.HasFlag(CatalogItemFlag.NOT_NULL), Is.False);
		Assert.That(fields[2].DataType, Is.EqualTo("int | null"));
		Assert.That(fields[3].QualifiedName, Is.EqualTo("db.people.address"));
		IReadOnlyList<ICatalogItem> city = await fields[3].GetChildrenAsync();
		Assert.That(city.Select(m => m.Name), Is.EqualTo(new[] { "city", "zip" }));
		Assert.That(((MongoDbFieldItem) city[0]).Path, Is.EqualTo("address.city"));
		IReadOnlyList<CatalogProperty> fp = await fields[1].GetPropertiesAsync();
		Assert.That(fp.Single(m => m.Key == "description").Value, Is.EqualTo("Full name"));
		Assert.That(fp.Single(m => m.Key == "required").Value, Is.EqualTo(true));

		IReadOnlyList<ICatalogItem> indexes = await _FolderAsync(people, "databases:folder.indexes");
		Assert.That(indexes.Select(m => m.Name), Is.EqualTo(new[] { "_id_", "by_age", "name_1" }));
		Assert.That(indexes[0].Flags.HasFlag(CatalogItemFlag.PRIMARY_KEY), Is.True);
		Assert.That(indexes[1].Flags.HasFlag(CatalogItemFlag.INVALID), Is.True);
		Assert.That(indexes[2].Flags.HasFlag(CatalogItemFlag.UNIQUE), Is.True);
		Assert.That(await indexes[0].GetDefinitionAsync(), Is.Null);
		Assert.That(await indexes[2].GetDefinitionAsync(), Is.EqualTo("db.people.createIndex({ name: 1 }, { name: \"name_1\", unique: true })"));
		Assert.That((await indexes[2].GetPropertiesAsync()).Single(m => m.Key == "size").Value, Is.GreaterThan(0L));

		string definition = (await people.GetDefinitionAsync())!;
		Assert.That(definition, Does.StartWith("db.createCollection(\"people\", {"));
		Assert.That(definition, Does.Contain("$jsonSchema"));
		Assert.That(definition, Does.Contain("db.people.createIndex({ age: -1 }, { name: \"by_age\", hidden: true })"));
		IReadOnlyList<CatalogProperty> props = await people.GetPropertiesAsync();
		Assert.That(props.Single(m => m.Key == "documents").Value, Is.EqualTo(3L));
		Assert.That(props.Single(m => m.Key == "validationlevel").Value, Is.EqualTo("strict"));

		MongoDbCollectionItem adults = (MongoDbCollectionItem) (await _FolderAsync(db, "databases:folder.views")).Single();
		Assert.That(await adults.GetDefinitionAsync(), Is.EqualTo("db.createView(\"adults\", \"people\", [{ $match: { age: { $gte: 18 } } }])"));
		Assert.That(adults.IsUpdatable, Is.False);
		Assert.That((await adults.GetChildrenAsync()).Count, Is.EqualTo(1));

		MongoDbCollectionItem weather = (MongoDbCollectionItem) (await _FolderAsync(db, "mongodb:folder.timeseries")).Single();
		Assert.That((await weather.GetPropertiesAsync()).Single(m => m.Key == "timefield").Value, Is.EqualTo("ts"));
		Assert.That(await weather.GetDefinitionAsync(), Does.StartWith("db.createCollection(\"weather\", {"));

		ICatalogItem admin = databases.Single(m => m.Name == "admin");
		Assert.That(admin.Actions, Is.Empty);
		Assert.That(p.Catalog.Items.Single().Actions, Is.Empty);
	}


	/// <summary>The actions of databases, collections and indexes, and renaming collections.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Actions()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		await _CreateObjectsAsync(ip);

		MongoDbDatabaseItem db = (await p.Catalog.Items.Single().GetChildrenAsync()).OfType<MongoDbDatabaseItem>().Single(m => m.Name == _Database);
		IReadOnlyList<ICatalogItem> collections = await _FolderAsync(db, "mongodb:folder.collections");
		MongoDbCollectionItem people = (MongoDbCollectionItem) collections.Single(m => m.Name == "people");

		Assert.That(people.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop", "deleteall", "validate", "compact" }));
		Assert.That(people.Actions[0].GetSql(people), Is.EqualTo("db.people.drop()"));
		Assert.That(await people.Actions[0].GetNoticeAsync(people), Does.Contain("adults"));
		Assert.That(await db.Actions.Single().GetNoticeAsync(db), Does.Contain("3 ").And.Contain("1 "));
		Assert.That(db.Actions.Single().GetSql(db), Is.EqualTo("db.dropDatabase()"));

		await people.Actions.Single(m => m.Key == "validate").ExecuteAsync(people);
		await people.Actions.Single(m => m.Key == "compact").ExecuteAsync(people);

		ICatalogItem byAge = (await _FolderAsync(people, "databases:folder.indexes")).Single(m => m.Name == "by_age");
		Assert.That(byAge.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop", "unhide" }));
		await byAge.Actions.Single(m => m.Key == "unhide").ExecuteAsync(byAge);
		byAge = (await _FolderAsync(people, "databases:folder.indexes")).Single(m => m.Name == "by_age");
		Assert.That(byAge.Flags.HasFlag(CatalogItemFlag.INVALID), Is.False);
		Assert.That(byAge.Actions[1].Key, Is.EqualTo("hide"));
		await byAge.Actions[0].ExecuteAsync(byAge);
		Assert.That((await _FolderAsync(people, "databases:folder.indexes")).Select(m => m.Name), Is.EqualTo(new[] { "_id_", "name_1" }));
		Assert.That((await _FolderAsync(people, "databases:folder.indexes"))[0].Actions, Is.Empty);

		await people.Actions.Single(m => m.Key == "deleteall").ExecuteAsync(people);
		SqlRun run = await _ExecuteAsync(ip, "db.people.countDocuments({})");
		Assert.That(Convert.ToInt64(run.Tables[^1].Rows[0][0]), Is.EqualTo(0));

		MongoDbCollectionItem order = (MongoDbCollectionItem) collections.Single(m => m.Name == "order items");
		Assert.That(order.CanRename, Is.True);
		Assert.That(await order.GetRenameStatementsAsync("orders"), Is.EqualTo(new[] { "db.getCollection(\"order items\").renameCollection(\"orders\")" }));
		await order.RenameAsync("orders");
		db.Invalidate();
		Assert.That((await _FolderAsync(db, "mongodb:folder.collections")).Select(m => m.Name), Is.EqualTo(new[] { "orders", "people" }));

		MongoDbCollectionItem weather = (MongoDbCollectionItem) (await _FolderAsync(db, "mongodb:folder.timeseries")).Single();
		Assert.That(weather.CanRename, Is.False);
		Assert.That(weather.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop", "deleteall", "validate" }));

		ICatalogItem adults = (await _FolderAsync(db, "databases:folder.views")).Single();
		Assert.That(adults.Actions.Select(m => m.Key), Is.EqualTo(new[] { "drop" }));
		await adults.Actions[0].ExecuteAsync(adults);
		Assert.That(await _FolderAsync(db, "databases:folder.views"), Is.Empty);
	}


	/// <summary>The data window reads collections with <c>find</c> and <c>sort</c>; the results can be edited.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task TableQuery()
	{
		Assert.That(MongoDbInterpreter._GetSortDocument("name"), Is.EqualTo("{ name: 1 }"));
		Assert.That(MongoDbInterpreter._GetSortDocument("name, age DESC"), Is.EqualTo("{ name: 1, age: -1 }"));
		Assert.That(MongoDbInterpreter._GetSortDocument("\"address.city\" asc"), Is.EqualTo("{ \"address.city\": 1 }"));
		Assert.That(MongoDbInterpreter._GetSortDocument("{ a: -1 }"), Is.EqualTo("{ a: -1 }"));

		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		await _CreateObjectsAsync(ip);

		MongoDbDatabaseItem db = (await p.Catalog.Items.Single().GetChildrenAsync()).OfType<MongoDbDatabaseItem>().Single(m => m.Name == _Database);
		MongoDbCollectionItem people = (MongoDbCollectionItem) (await _FolderAsync(db, "mongodb:folder.collections")).Single(m => m.Name == "people");

		Assert.That(await ip.GetTableQueryAsync(people), Is.EqualTo("db.people.find()"));
		string query = await ip.GetTableQueryAsync(people, "age: { $gt: 30 }", "name DESC");
		Assert.That(query, Is.EqualTo("db.people.find({ age: { $gt: 30 } }).sort({ name: -1 })"));
		Assert.That(async () => await ip.GetTableQueryAsync(people, "}); db.people.drop("), Throws.ArgumentException);

		SqlRun run = await _ExecuteAsync(ip, query);
		SqlTable table = run.Tables.Single();
		Assert.That(table.Rows.Select(m => m[1]), Is.EqualTo(new[] { "Cid", "Ann" }));
		SqlEditTarget target = await ip.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog));
		Assert.That(target.IsEditable, Is.True, target.RestrictionText);
	}


	/// <summary>Gets the edit target of a query.</summary>
	/// <param name="p">Provider.</param>
	/// <param name="ip">Interpreter.</param>
	/// <param name="query">Query.</param>
	/// <returns>Returns the target.</returns>
	private static async Task<SqlEditTarget> _TargetAsync(MongoDbProvider p, ISqlInterpreter ip, string query)
	{
		SqlTable table = (await _ExecuteAsync(ip, query)).Tables.Single();
		return await ip.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog));
	}


	/// <summary>Results of <c>find()</c> on collections can be edited; aggregations, computed projections and views cannot.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task EditTarget()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		await _CreateObjectsAsync(ip);

		SqlEditTarget t = await _TargetAsync(p, ip, "db.people.find({ age: { $gt: 0 } }).sort({ name: 1 }).limit(10)");
		Assert.That(t.IsEditable, Is.True, t.RestrictionText);
		Assert.That(t.Columns.Select(m => m.Restriction), Is.All.EqualTo(SqlEditRestriction.NONE));
		Assert.That(t.Tables.Single().KeyColumns, Is.EqualTo(new[] { "_id" }));
		Assert.That(t.CanInsert && t.CanDelete, Is.True);

		Assert.That((await _TargetAsync(p, ip, "db.people.find({}, { name: 1 })")).IsEditable, Is.True);
		Assert.That((await _TargetAsync(p, ip, "db.getSiblingDB(\"" + _Database + "\").getCollection(\"order items\").find()")).IsEditable, Is.True);
		Assert.That((await _TargetAsync(p, ip, "db.people.find({}, { _id: 0, name: 1 })")).Columns.Select(m => m.Restriction), Is.All.EqualTo(SqlEditRestriction.NO_KEY));
		Assert.That((await _TargetAsync(p, ip, "db.people.find({}, { n: { $toUpper: \"$name\" } })")).Columns.Select(m => m.Restriction),
					Is.All.EqualTo(SqlEditRestriction.EXPRESSION));
		Assert.That((await _TargetAsync(p, ip, "db.people.aggregate([{ $match: {} }])")).Columns.Select(m => m.Restriction), Is.All.EqualTo(SqlEditRestriction.EXPRESSION));
		Assert.That((await _TargetAsync(p, ip, "db.adults.find()")).Columns.Select(m => m.Restriction), Is.All.EqualTo(SqlEditRestriction.VIEW));
		Assert.That((await _TargetAsync(p, ip, "db.missing.insertOne({ _id: 1 }); db.nothere.find()")).IsEditable, Is.False);

		await _ExecuteAsync(ip, "db.many.insertMany(Array.from({ length: 150 }, (_, i) => ({ _id: i, n: i })))\ndb.many.insertOne({ _id: 500, extra: 1 })");
		t = await _TargetAsync(p, ip, "db.many.find().sort({ _id: 1 })");
		Assert.That(t.Columns.Select(m => m.Column.Name), Is.EqualTo(new[] { "_id", "n", "$more" }));
		Assert.That(t.Columns.Select(m => m.Restriction), Is.EqualTo(new[] { SqlEditRestriction.NONE, SqlEditRestriction.NONE, SqlEditRestriction.EXPRESSION }));
	}


	/// <summary>Changes are written with <c>updateOne</c>, <c>insertOne</c> and <c>deleteOne</c> and read again.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Edit()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		await _CreateObjectsAsync(ip);

		SqlTable table = (await _ExecuteAsync(ip, "db.people.find().sort({ _id: 1 })")).Tables.Single();
		Assert.That(table.Columns.Select(m => m.Name), Is.EqualTo(new[] { "_id", "name", "age", "address" }));
		SqlTableChanges changes = new(await ip.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog)));
		void set(SqlEditRow r, int ordinal, string? text)
		{
			changes.SetValue(r, ordinal, (text is null) ? null : ip.Language.ParseValue(text, table.Columns[ordinal]));
		}

		set(changes.Rows[0], 2, "32");
		set(changes.Rows[0], 3, null);
		set(changes.Rows[1], 1, "Bert");
		set(changes.Rows[1], 3, "{ city: \"Linz\", zip: \"4020\" }");
		changes.DeleteRow(changes.Rows[2]);
		SqlEditRow added = changes.AddRow();
		set(added, 1, "Dan");
		set(added, 2, "50");

		string script = changes.GetScript(ip.Language);
		Assert.That(script, Does.Contain("db.getSiblingDB(\"" + _Database + "\").people.updateOne({ _id: 1, age: 31, address: { city: \"Wien\", zip: \"1010\" } }, " +
										 "{ $set: { age: 32 }, $unset: { address: \"\" } })"));
		Assert.That(script, Does.Contain(".updateOne({ _id: 2, name: \"Bob\", address: null }, { $set: { name: \"Bert\", address: { city: \"Linz\", zip: \"4020\" } } })"));
		Assert.That(script, Does.Contain(".deleteOne({ _id: 3, name: \"Cid\", age: 40, address: { city: \"Graz\" } })"));
		Assert.That(script, Does.Contain(".insertOne({ _id: ObjectId(\""));

		SqlRun run = new(script);
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Statement?.Text + ": " + m.Exception)));
		Assert.That(changes.HasChanges, Is.False);
		Assert.That(changes.Rows.Count, Is.EqualTo(3));
		Assert.That(changes.Rows[2][0], Is.TypeOf<MongoDB.Bson.ObjectId>());
		Assert.That(changes.Rows[2][1], Is.EqualTo("Dan"));
		Assert.That(changes.Rows[2][3], Is.Null);

		Assert.That(_Value(await _ExecuteAsync(ip, "db.people.countDocuments({ _id: 1, age: 32, address: { $exists: false } })"), "value"), Is.EqualTo(1));
		Assert.That(_Value(await _ExecuteAsync(ip, "db.people.countDocuments({ _id: 2, name: \"Bert\", \"address.city\": \"Linz\" })"), "value"), Is.EqualTo(1));
		Assert.That(_Value(await _ExecuteAsync(ip, "db.people.countDocuments({ _id: 3 })"), "value"), Is.EqualTo(0));
		Assert.That(_Value(await _ExecuteAsync(ip, "db.people.countDocuments({ name: \"Dan\", age: 50 })"), "value"), Is.EqualTo(1));

		set(changes.Rows[0], 0, "7");
		run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(1), "_id cannot be changed.");
	}


	/// <summary>A document changed since it has been read is a conflict; it is read again.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Edit_Conflict()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		await _CreateObjectsAsync(ip);

		SqlTable table = (await _ExecuteAsync(ip, "db.people.find().sort({ _id: 1 })")).Tables.Single();
		SqlTableChanges changes = new(await ip.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog)));

		await _ExecuteAsync(ip, "db.people.updateOne({ _id: 1 }, { $set: { name: \"Other\" } })");
		changes.SetValue(changes.Rows[0], 1, "Mine");
		SqlRun run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(changes.Rows[0].IsConflict, Is.True);

		Assert.That(await ip.ResolveConflictsAsync(changes, true), Is.EqualTo(1));
		Assert.That(changes.Rows[0].Original![1], Is.EqualTo("Other"));
		Assert.That(changes.Rows[0][1], Is.EqualTo("Mine"));
		run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That(_Value(await _ExecuteAsync(ip, "db.people.countDocuments({ _id: 1, name: \"Mine\" })"), "value"), Is.EqualTo(1));

		await _ExecuteAsync(ip, "db.people.deleteOne({ _id: 2 })");
		changes.SetValue(changes.Rows[1], 1, "Gone");
		run = new(changes.GetScript(ip.Language));
		await run.CollectAsync(ip.ApplyChangesAsync(changes));
		Assert.That(changes.Rows[1].IsConflict, Is.True);
		Assert.That(await ip.ResolveConflictsAsync(changes, false), Is.EqualTo(1));
		Assert.That(changes.Rows.Count, Is.EqualTo(2), "The deleted document is removed.");
	}


	/// <summary>Edited texts become values of MongoDB.</summary>
	[Test]
	public void ParseValue()
	{
		ISqlLanguage l = MongoDbLanguage.Instance;
		SqlColumn column(Type type) => new(0, "x", string.Empty, type, null, null, null, null, false, null, true);

		MongoDB.Bson.ObjectId oid = new("6570a1b2c3d4e5f601234567");
		Assert.That(l.ParseValue("6570a1b2c3d4e5f601234567", column(typeof(MongoDB.Bson.ObjectId))), Is.EqualTo(oid));
		Assert.That(l.ParseValue("ObjectId(\"6570a1b2c3d4e5f601234567\")", column(typeof(MongoDB.Bson.ObjectId))), Is.EqualTo(oid));
		Assert.That(() => l.ParseValue("xyz", column(typeof(MongoDB.Bson.ObjectId))), Throws.TypeOf<FormatException>());
		Assert.That(l.ParseValue("{ a: 1, b: [1, 2] }", column(typeof(MongoDB.Bson.BsonValue))), Is.EqualTo(MongoDB.Bson.BsonDocument.Parse("{ a: 1, b: [1, 2] }")));
		Assert.That(() => l.ParseValue("[1]", column(typeof(MongoDB.Bson.BsonDocument))), Throws.TypeOf<FormatException>());
		Assert.That(l.ParseValue("new Date(\"2026-11-28T10:00:00Z\")", column(typeof(object))), Is.EqualTo(new DateTime(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc)));
		Assert.That(l.ParseValue("12.5", column(typeof(MongoDB.Bson.Decimal128))), Is.EqualTo(MongoDB.Bson.Decimal128.Parse("12.5")));
		Assert.That(l.ParseValue("hello world", column(typeof(object))), Is.EqualTo("hello world"));
		Assert.That(l.ParseValue("42", column(typeof(object))), Is.EqualTo(42));
		Assert.That(l.ParseValue("42", column(typeof(int))), Is.EqualTo(42));
		Assert.That(l.FormatLiteral(MongoDB.Bson.Decimal128.Parse("12.5")), Is.EqualTo("NumberDecimal(\"12.5\")"));
	}


	/// <summary>The language tables hold texts with braces, commas and semicolons as they are.</summary>
	[Test]
	public void LanguageTables()
	{
		string folder = Path.Combine(AppContext.BaseDirectory, "locale");
		foreach(string i in new[] { "en", "de" })
		{
			Robbiblubber.Localization.Definition.LanguageTable t = Robbiblubber.Localization.Definition.LanguageTable.Load(Path.Combine(folder, "databases.mongodb." + i + ".ltab"));
			string tip = t.Entries.Single(m => m.Symbol == "editor.order.tip").Text;
			Assert.That(tip, Does.Contain((i == "en") ? "{ name: 1, age: -1 }, or" : "{ name: 1, age: -1 }, oder"));
			Assert.That(t.Entries.Single(m => m.Symbol == "editor.filter.tip").Text, Does.Contain("{ age: { $gt: 30 } };"));
		}
		ISqlLanguage l = MongoDbLanguage.Instance;
		Assert.That(l.TableFilterHint, Does.Contain("$gt"));
		Assert.That(l.TableOrderHint, Does.Contain("DESC"));
		Assert.That(l.TableOrderLabel, Is.EqualTo("&Sort:"));
		Assert.That(l.TableFilterLabel, Is.Null);
		Assert.That((l.StatementsTitle, l.LineCommentPrefix), Is.EqualTo(("Shell", "//")));
	}


	/// <summary>Statements on collections are explained with <c>explain("executionStats")</c>.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Explain()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		await _CreateObjectsAsync(ip);

		Assert.That(ip.CanExplain, Is.True);
		SqlRun run = new("x");
		await run.CollectAsync(ip.ExecuteAsync("db.people.find({ name: \"Ann\" }).limit(5)\n" +
											   "db.people.find({ age: { $gt: 30 } })\n" +
											   "db.people.aggregate([{ $match: { age: { $gt: 0 } } }, { $facet: { n: [{ $count: \"n\" }] } }])\n" +
											   "db.people.updateOne({ _id: 1 }, { $set: { age: 99 } })\n" +
											   "show collections", new SqlExecutionOptions() { Explain = true }));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));
		List<SqlPlan> plans = run.Results.OfType<SqlPlan>().ToList();
		Assert.That(plans.Count, Is.EqualTo(5));
		TestContext.Out.WriteLine(string.Join("\n---\n", plans.Select(m => m.ToText())));

		SqlPlanNode root = plans[0].Nodes.Single();
		Assert.That(root.Text, Is.EqualTo("find " + _Database + ".people"));
		Assert.That(root.Properties.Single(m => m.Key == "nReturned").Value, Is.EqualTo(1L));
		string text = plans[0].ToText();
		Assert.That(text, Does.Contain("IXSCAN").And.Contain("name_1"));
		Assert.That(plans[0].Document!.Extension, Is.EqualTo(".json"));
		Assert.That(plans[0].Document!.Text, Does.Contain("\"executionStats\""));

		Assert.That(plans[1].ToText(), Does.Contain("COLLSCAN"));
		Assert.That(_AllNodes(plans[1].Nodes).Any(m => m.Warning is not null), Is.True);
		Assert.That(plans[2].Nodes.Single().Children.Select(m => m.Text), Is.EqualTo(new[] { "$cursor", "$facet" }));
		Assert.That(plans[3].ToText(), Does.Contain("UPDATE"));
		Assert.That(plans[4].Nodes, Is.Empty);
		Assert.That(_Value(await _ExecuteAsync(ip, "db.people.countDocuments({ age: 99 })"), "value"), Is.EqualTo(0), "Explained writes change nothing.");

		ip.TransactionMode = SqlTransactionMode.MANUAL;
		await _ExecuteAsync(ip, "db.people.insertOne({ _id: 4, name: \"Dan\" })");
		Assert.That(p.Transaction, Is.Not.Null);
		run = new("x");
		await run.CollectAsync(ip.ExecuteAsync("db.people.explain(\"queryPlanner\").find({ name: \"Dan\" })", new SqlExecutionOptions() { Explain = true }));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That(run.Results.OfType<SqlPlan>().Single().ToText(), Does.Contain("IXSCAN"));
		Assert.That(p.Transaction, Is.Not.Null);
		await p.RollbackAsync();
	}


	/// <summary>Executes the statements of a definition on the catalog connection.</summary>
	/// <param name="p">Provider.</param>
	/// <param name="statements">Statements.</param>
	/// <returns>Returns a task.</returns>
	private static Task _ApplyAsync(MongoDbProvider p, IReadOnlyList<string> statements)
	{
		return ((MongoDbCatalog) p.Catalog).ExecuteScriptAsync(statements);
	}


	/// <summary>Collections are created, changed with <c>collMod</c> and renamed by their definition.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task CollectionDefinition()
	{
		MongoDbProvider p = await _OpenAsync();
		MongoDbCollectionDefinition d = new(_Database, "people") { Validator = "{ $jsonSchema: { required: ['name'] } }", ValidationAction = "warn" };
		Assert.That(d.GetError(null), Is.Null);
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("db.getSiblingDB(\"" + _Database + "\").createCollection(\"people\", " +
															   "{ validator: { $jsonSchema: { required: [\"name\"] } }, validationAction: \"warn\" })"));
		await _ApplyAsync(p, d.GetStatements(null));

		MongoDbCollectionDefinition o = (await MongoDbCollectionDefinition.LoadAsync(p.Catalog, _Database, "people"))!;
		Assert.That(o.Type, Is.EqualTo(MongoDbCollectionType.NORMAL));
		Assert.That(o.Validator, Does.Contain("$jsonSchema"));
		Assert.That(o.ValidationAction, Is.EqualTo("warn"));
		Assert.That(o.ReadOnlyReason, Is.Null);
		Assert.That(o.Clone().GetStatements(o), Is.Empty);

		MongoDbCollectionDefinition c = o.Clone();
		c.Validator = null;
		c.ValidationAction = null;
		c.Name = "persons";
		IReadOnlyList<string> s = c.GetStatements(o);
		Assert.That(s, Is.EqualTo(new[] { "db.getSiblingDB(\"" + _Database + "\").runCommand({ collMod: \"people\", validator: {}, validationAction: \"error\" })",
										   "db.getSiblingDB(\"" + _Database + "\").people.renameCollection(\"persons\")" }));
		await _ApplyAsync(p, s);
		o = (await MongoDbCollectionDefinition.LoadAsync(p.Catalog, _Database, "persons"))!;
		Assert.That(o.Validator, Is.Null);
		Assert.That(await MongoDbCollectionDefinition.LoadAsync(p.Catalog, _Database, "people"), Is.Null);

		c = o.Clone();
		c.Type = MongoDbCollectionType.CAPPED;
		Assert.That(c.GetError(o), Does.Contain("cannot be changed"));
		c = o.Clone();
		c.Validator = "{ a: ";
		Assert.That(c.GetError(o), Does.Contain("no document"));
		Assert.That(new MongoDbCollectionDefinition(_Database, "system.x").GetError(null), Does.Contain("reserved"));
		Assert.That(new MongoDbCollectionDefinition(_Database, "x") { Type = MongoDbCollectionType.CAPPED }.GetError(null), Does.Contain("maximum size"));

		MongoDbCollectionDefinition capped = new(_Database, "log") { Type = MongoDbCollectionType.CAPPED, CappedSize = 100000, CappedMax = 10 };
		await _ApplyAsync(p, capped.GetStatements(null));
		o = (await MongoDbCollectionDefinition.LoadAsync(p.Catalog, _Database, "log"))!;
		Assert.That((o.Type, o.CappedSize, o.CappedMax), Is.EqualTo((MongoDbCollectionType.CAPPED, 100000L, 10L)));
		c = o.Clone();
		c.CappedSize = 200000;
		c.CappedMax = null;
		await _ApplyAsync(p, c.GetStatements(o));
		o = (await MongoDbCollectionDefinition.LoadAsync(p.Catalog, _Database, "log"))!;
		Assert.That((o.CappedSize, o.CappedMax), Is.EqualTo((200000L, (long?) null)));

		MongoDbCollectionDefinition ts = new(_Database, "weather") { Type = MongoDbCollectionType.TIME_SERIES, TimeField = "ts", MetaField = "station", Granularity = "seconds",
																	 ExpireAfterSeconds = 3600 };
		await _ApplyAsync(p, ts.GetStatements(null));
		o = (await MongoDbCollectionDefinition.LoadAsync(p.Catalog, _Database, "weather"))!;
		Assert.That((o.Type, o.TimeField, o.MetaField, o.Granularity, o.ExpireAfterSeconds), Is.EqualTo((MongoDbCollectionType.TIME_SERIES, "ts", "station", "seconds", 3600L)));
		c = o.Clone();
		c.Granularity = "minutes";
		c.ExpireAfterSeconds = null;
		Assert.That(c.GetStatements(o).Count, Is.EqualTo(2));
		await _ApplyAsync(p, c.GetStatements(o));
		o = (await MongoDbCollectionDefinition.LoadAsync(p.Catalog, _Database, "weather"))!;
		Assert.That((o.Granularity, o.ExpireAfterSeconds), Is.EqualTo(("minutes", (long?) null)));
		c = o.Clone();
		c.Granularity = "seconds";
		Assert.That(c.GetError(o), Does.Contain("coarser"));

		MongoDbCollectionDefinition clustered = new(_Database, "events") { Type = MongoDbCollectionType.CLUSTERED, ExpireAfterSeconds = 60, Collation = "{ locale: 'de', strength: 2 }" };
		await _ApplyAsync(p, clustered.GetStatements(null));
		o = (await MongoDbCollectionDefinition.LoadAsync(p.Catalog, _Database, "events"))!;
		Assert.That((o.Type, o.ExpireAfterSeconds), Is.EqualTo((MongoDbCollectionType.CLUSTERED, 60L)));
		Assert.That(o.Collation, Does.Contain("locale: \"de\""));
		Assert.That(o.Clone().GetError(o), Is.Null, "The collation as read back is the same.");
	}


	/// <summary>Indexes are created, changed with <c>collMod</c> or dropped and created again.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task IndexDefinition()
	{
		MongoDbProvider p = await _OpenAsync();
		await _CreateObjectsAsync(p.CreateInterpreter());

		MongoDbIndexDefinition d = (await MongoDbIndexDefinition.LoadAsync(p.Catalog, _Database, "people", null))!;
		Assert.That(d.CollectionFields, Is.SupersetOf(new[] { "_id", "name", "address.city" }));
		d.Name = "city_age";
		d.Keys = [("address.city", "1"), ("age", "-1")];
		d.Sparse = true;
		d.PartialFilter = "{ age: { $gt: 0 } }";
		Assert.That(d.GetError(null), Does.Contain("sparse or partial"));
		d.Sparse = false;
		Assert.That(d.GetError(null), Is.Null);
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("db.getSiblingDB(\"" + _Database + "\").people.createIndex({ \"address.city\": 1, age: -1 }, " +
															   "{ name: \"city_age\", partialFilterExpression: { age: { $gt: 0 } } })"));
		await _ApplyAsync(p, d.GetStatements(null));

		MongoDbIndexDefinition o = (await MongoDbIndexDefinition.LoadAsync(p.Catalog, _Database, "people", "city_age"))!;
		Assert.That(o.Keys, Is.EqualTo(new[] { ("address.city", "1"), ("age", "-1") }));
		Assert.That(o.PartialFilter, Is.EqualTo("{ age: { $gt: 0 } }"));
		Assert.That(o.OtherOptions.ElementCount, Is.EqualTo(0));
		Assert.That(o.Clone().GetStatements(o), Is.Empty);

		MongoDbIndexDefinition c = o.Clone();
		c.Hidden = true;
		Assert.That(c.IsRebuilt(o), Is.False);
		await _ApplyAsync(p, c.GetStatements(o));
		o = (await MongoDbIndexDefinition.LoadAsync(p.Catalog, _Database, "people", "city_age"))!;
		Assert.That(o.Hidden, Is.True);

		c = o.Clone();
		c.Keys = [("age", "1")];
		c.Name = "by_age2";
		c.PartialFilter = null;
		c.Sparse = true;
		Assert.That(c.IsRebuilt(o), Is.True);
		await _ApplyAsync(p, c.GetStatements(o));
		Assert.That(await MongoDbIndexDefinition.LoadAsync(p.Catalog, _Database, "people", "city_age"), Is.Null);
		o = (await MongoDbIndexDefinition.LoadAsync(p.Catalog, _Database, "people", "by_age2"))!;
		Assert.That((o.Hidden, o.Sparse), Is.EqualTo((true, true)));

		MongoDbIndexDefinition text = new(_Database, "people", "fts") { Keys = [("name", "text"), ("address.city", "text")] };
		await _ApplyAsync(p, text.GetStatements(null));
		o = (await MongoDbIndexDefinition.LoadAsync(p.Catalog, _Database, "people", "fts"))!;
		Assert.That(o.Keys, Is.EquivalentTo(new[] { ("name", "text"), ("address.city", "text") }));
		Assert.That(o.OtherOptions.ElementCount, Is.EqualTo(0), o.OtherOptions.ToString());

		MongoDbIndexDefinition ttl = new(_Database, "people", "ttl") { Keys = [("created", "1")] };
		await _ApplyAsync(p, ttl.GetStatements(null));
		o = (await MongoDbIndexDefinition.LoadAsync(p.Catalog, _Database, "people", "ttl"))!;
		c = o.Clone();
		c.ExpireAfterSeconds = 60;
		Assert.That(c.IsRebuilt(o), Is.False);
		await _ApplyAsync(p, c.GetStatements(o));
		Assert.That((await MongoDbIndexDefinition.LoadAsync(p.Catalog, _Database, "people", "ttl"))!.ExpireAfterSeconds, Is.EqualTo(60));

		o = (await MongoDbIndexDefinition.LoadAsync(p.Catalog, _Database, "people", "_id_"))!;
		Assert.That(o.ReadOnlyReason, Is.Not.Null);
		Assert.That(new MongoDbIndexDefinition(_Database, "people", "x").GetError(null), Does.Contain("at least one"));
		Assert.That(new MongoDbIndexDefinition(_Database, "people", "x") { Keys = [("a", "up")] }.GetError(null), Does.Contain("type"));
		Assert.That(await MongoDbIndexDefinition.LoadAsync(p.Catalog, _Database, "nothere", null), Is.Null);
	}


	/// <summary>Whole documents are read, replaced with a check for changes in the meantime, inserted and taken over into the
	///          rows of the result.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task DocumentTarget()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		await _CreateObjectsAsync(ip);

		SqlTable table = (await _ExecuteAsync(ip, "db.people.find().sort({ _id: 1 })")).Tables.Single();
		SqlTableChanges changes = new(await ip.GetEditTargetAsync(table, new SqlCatalogCache(p.Catalog)));
		MongoDbDocumentTarget t = MongoDbDocumentTarget.FromTarget(changes.Target)!;
		Assert.That(t, Is.Not.Null);
		Assert.That((t.QualifiedName, t.KeyOrdinal), Is.EqualTo((_Database + ".people", 0)));
		Assert.That(MongoDbDocumentTarget.FromTarget(await _TargetAsync(p, ip, "db.adults.find()")), Is.Null);
		Assert.That(MongoDbDocumentTarget.FromTarget(await _TargetAsync(p, ip, "db.people.aggregate([])")), Is.Null);

		SqlEditRow ann = changes.Rows[0];
		BsonDocument original = (await t.LoadAsync(ip, ann))!;
		Assert.That(original["address"]["city"].AsString, Is.EqualTo("Wien"));
		string text = t.Format(original);
		Assert.That(text, Does.Contain("\n"));
		Assert.That(t.Parse(text, original, out string? error), Is.EqualTo(original));
		Assert.That(error, Is.Null);

		BsonDocument edited = t.Parse("{ name: 'Ann', age: 32, tags: ['a', 'b'], born: ISODate('1990-05-01T00:00:00Z') }", original, out error)!;
		Assert.That(error, Is.Null);
		Assert.That(edited.GetElement(0).Name, Is.EqualTo("_id"));
		Assert.That(t.GetReplaceStatement(original, edited), Does.StartWith("db.getSiblingDB(\"" + _Database + "\").people.replaceOne({ _id: 1, $expr: { $eq: [\"$$ROOT\", { $literal: { _id: 1, name: \"Ann\""));
		(bool written, BsonDocument? current) = await t.ReplaceAsync(ip, original, edited);
		Assert.That(written, Is.True);
		Assert.That(current, Is.EqualTo(edited));
		object?[] values = t.GetRowValues(current!);
		Assert.That(values, Is.EqualTo(new object?[] { 1, "Ann", 32, null }));
		Assert.That(changes.RefreshRow(ann, values), Is.True);
		Assert.That((ann[2], ann.HasChanges, table.Rows[0][2]), Is.EqualTo((32, false, 32)));

		await _ExecuteAsync(ip, "db.people.updateOne({ _id: 1 }, { $set: { age: 33 } })");
		BsonDocument stale = t.Parse("{ name: 'Ann', age: 40 }", edited, out _)!;
		(written, current) = await t.ReplaceAsync(ip, edited, stale);
		Assert.That(written, Is.False, "Changed in the meantime.");
		Assert.That(current!["age"].AsInt32, Is.EqualTo(33));
		(written, _) = await t.ReplaceAsync(ip, current, current);
		Assert.That(written, Is.True, "An unchanged document is written as well.");

		Assert.That(t.Parse("{ _id: 5, name: 'Ann' }", current, out error), Is.Null);
		Assert.That(error, Does.Contain("_id"));
		Assert.That(t.Parse("[1]", current, out error), Is.Null);
		Assert.That(error, Does.Contain("no document"));
		Assert.That(t.Parse(" ", null, out error), Is.Null);
		Assert.That(error, Is.Not.Null);
		await Assert.ThrowsAsync<InvalidOperationException>(() => t.ReplaceAsync(ip, current, t.Parse("{ age: 1 }", current, out _)!), "The validator requires name.");

		BsonDocument dan = t.Parse("{ name: 'Dan', age: 50, hobby: 'chess' }", null, out error)!;
		Assert.That(dan["_id"].BsonType, Is.EqualTo(BsonType.ObjectId));
		Assert.That(t.GetInsertStatement(dan), Does.Contain(".insertOne({ _id: ObjectId(\""));
		current = await t.InsertAsync(ip, dan);
		Assert.That(current, Is.EqualTo(dan));
		SqlEditRow added = changes.AddExistingRow(t.GetRowValues(current!));
		Assert.That((changes.Rows.Count, table.Rows.Count, added.State, added[1]), Is.EqualTo((4, 4, SqlEditRowState.UNCHANGED, "Dan")));
		await Assert.ThrowsAsync<InvalidOperationException>(() => t.InsertAsync(ip, dan), "The _id exists already.");

		await _ExecuteAsync(ip, "db.people.deleteOne({ _id: 2 })");
		Assert.That(await t.LoadAsync(ip, changes.Rows[1]), Is.Null);
		Assert.That(changes.RefreshRow(changes.Rows[1], null), Is.True);
		Assert.That((changes.Rows.Count, table.Rows.Count), Is.EqualTo((3, 3)));

		ip.TransactionMode = SqlTransactionMode.MANUAL;
		original = (await t.LoadAsync(ip, changes.Rows[0]))!;
		(written, current) = await t.ReplaceAsync(ip, original, t.Parse("{ name: 'Ann', age: 77 }", original, out _)!);
		Assert.That((written, current!["age"].AsInt32, p.Transaction is not null), Is.EqualTo((true, 77, true)), "Read back in the transaction.");
		await p.RollbackAsync();
		ip.TransactionMode = SqlTransactionMode.AUTO_COMMIT;
		Assert.That((await t.LoadAsync(ip, changes.Rows[0]))!["age"].AsInt32, Is.EqualTo(33), "Rolled back.");
	}


	/// <summary>Views are created, changed with <c>collMod</c> and renamed by dropping and creating them.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task ViewDefinition()
	{
		MongoDbProvider p = await _OpenAsync();
		await _CreateObjectsAsync(p.CreateInterpreter());

		MongoDbViewDefinition d = (await MongoDbViewDefinition.LoadAsync(p.Catalog, _Database, null))!;
		Assert.That(d.Sources, Is.SupersetOf(new[] { "people", "adults", "order items" }));
		d.Name = "wien";
		d.Source = "people";
		d.Pipeline = "[{ $match: { 'address.city': 'Wien' } }]";
		Assert.That(d.GetError(null), Is.Null);
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("db.getSiblingDB(\"" + _Database + "\").createView(\"wien\", \"people\", [{ $match: { \"address.city\": \"Wien\" } }])"));
		await _ApplyAsync(p, d.GetStatements(null));

		MongoDbViewDefinition o = (await MongoDbViewDefinition.LoadAsync(p.Catalog, _Database, "wien"))!;
		Assert.That(o.Source, Is.EqualTo("people"));
		Assert.That(o.Sources, Does.Not.Contain("wien"));
		Assert.That(o.Clone().GetStatements(o), Is.Empty);

		MongoDbViewDefinition c = o.Clone();
		c.Pipeline = "[{ $match: { 'address.city': 'Graz' } }]";
		Assert.That(c.GetStatements(o).Single(), Does.Contain("collMod"));
		await _ApplyAsync(p, c.GetStatements(o));
		Assert.That((await MongoDbViewDefinition.LoadAsync(p.Catalog, _Database, "wien"))!.Pipeline, Does.Contain("Graz"));

		o = (await MongoDbViewDefinition.LoadAsync(p.Catalog, _Database, "wien"))!;
		c = o.Clone();
		c.Name = "graz";
		Assert.That(c.GetStatements(o)[0], Does.EndWith(".wien.drop()"));
		await _ApplyAsync(p, c.GetStatements(o));
		Assert.That(await MongoDbViewDefinition.LoadAsync(p.Catalog, _Database, "wien"), Is.Null);
		SqlRun run = await _ExecuteAsync(p.CreateInterpreter(), "db.graz.find()");
		Assert.That(run.Tables.Single().Rows.Count, Is.EqualTo(1));

		c.Pipeline = "{ $match: {} }";
		Assert.That(c.GetError(null), Does.Contain("no array"));
		c.Pipeline = "[]";
		c.Source = c.Name;
		Assert.That(c.GetError(null), Does.Contain("itself"));
	}


	/// <summary>Users and roles are shown in the catalog of their database and can be dropped.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task UsersAndRolesCatalog()
	{
		MongoDbProvider p = await _OpenAsync();
		await _CreateObjectsAsync(p.CreateInterpreter());
		await _ApplyAsync(p, new MongoDbRoleDefinition(_Database, "reader") { Privileges = [new MongoDbPrivilege(_Database, "people", "find")] }.GetStatements(null));
		await _ApplyAsync(p, new MongoDbUserDefinition(_Database, "ann") { Password = "secret-1", Roles = [new("reader", _Database)] }.GetStatements(null));

		MongoDbDatabaseItem db = (await p.Catalog.Items.Single().GetChildrenAsync()).OfType<MongoDbDatabaseItem>().Single(m => m.Name == _Database);
		MongoDbUserItem ann = (MongoDbUserItem) (await _FolderAsync(db, "databases:folder.users")).Single();
		Assert.That((ann.Name, ann.QualifiedName, ann.Kind), Is.EqualTo(("ann", "ann@" + _Database, CatalogKind.User)));
		IReadOnlyList<CatalogProperty> up = await ann.GetPropertiesAsync();
		Assert.That(up.Single(m => m.Key == "roles").Value, Is.EqualTo("reader@" + _Database));
		Assert.That(up.Single(m => m.Key == "mechanisms").Value, Does.Contain("SCRAM-SHA-256"));
		Assert.That(await ann.GetDefinitionAsync(), Is.EqualTo("db.getSiblingDB(\"" + _Database + "\").createUser({ user: \"ann\", pwd: passwordPrompt(), roles: [\"reader\"] })"));

		IReadOnlyList<ICatalogItem> roles = await _FolderAsync(db, "databases:folder.roles");
		Assert.That(roles[0].Name, Is.EqualTo("reader"));
		Assert.That(roles[0].Flags.HasFlag(CatalogItemFlag.SYSTEM), Is.False);
		Assert.That(roles.Skip(1).Select(m => m.Name), Is.SupersetOf(new[] { "read", "readWrite", "dbOwner" }));
		Assert.That(roles.Skip(1).All(m => m.Flags.HasFlag(CatalogItemFlag.SYSTEM)), Is.True);
		Assert.That(roles.Single(m => m.Name == "read").Actions, Is.Empty);
		Assert.That(await roles[0].GetDefinitionAsync(), Does.Contain(".createRole({ role: \"reader\", privileges: [{ resource: { db: \"" + _Database + "\", collection: \"people\" }, actions: [\"find\"] }], roles: [] })"));
		Assert.That((await roles[0].GetPropertiesAsync()).Single(m => m.Key == "privileges").Value, Is.EqualTo(1L));
		Assert.That((await roles.Single(m => m.Name == "read").GetPropertiesAsync()).Single(m => m.Key == "builtin").Value, Is.EqualTo(true));

		ICatalogAction dropRole = roles[0].Actions.Single();
		Assert.That(dropRole.GetSql(roles[0]), Is.EqualTo("db.getSiblingDB(\"" + _Database + "\").dropRole(\"reader\")"));
		Assert.That(await dropRole.GetNoticeAsync(roles[0]), Does.Contain("ann"));
		Assert.That(ann.Actions.Single().GetSql(ann), Is.EqualTo("db.getSiblingDB(\"" + _Database + "\").dropUser(\"ann\")"));
		Assert.That(await ann.Actions.Single().GetNoticeAsync(ann), Is.Null);

		await ann.Actions.Single().ExecuteAsync(ann);
		await dropRole.ExecuteAsync(roles[0]);
		Assert.That(await _FolderAsync(db, "databases:folder.users"), Is.Empty);
		Assert.That((await _FolderAsync(db, "databases:folder.roles")).Any(m => m.Name == "reader"), Is.False);

		ICatalogItem local = (await p.Catalog.Items.Single().GetChildrenAsync()).Single(m => m.Name == "local");
		Assert.That((await local.GetChildrenAsync()).OfType<CatalogFolder>().Any(m => m.ContentKind == CatalogKind.User), Is.False);
	}


	/// <summary><c>$external</c> is shown with its users if they can be read; its users have no password.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task ExternalUsers()
	{
		MongoDbProvider p = await _OpenAsync();
		string name = "CN=" + _Database + ",OU=clients,O=rqoon";
		try
		{
			MongoDbUserDefinition t = (await MongoDbUserDefinition.LoadAsync(p.Catalog, MongoDbUserDefinition.EXTERNAL, null))!;
			Assert.That(t.IsExternal, Is.True);
			Assert.That(t.Mechanisms, Is.Empty);
			Assert.That(t.AvailableRoles, Has.Member("readAnyDatabase@admin").And.No.Member("read@" + _Database));

			MongoDbUserDefinition d = t.Clone();
			d.Name = name;
			d.Roles = [new("read", _Database)];
			Assert.That(d.GetError(null), Is.Null);
			d.Password = "x";
			Assert.That(d.GetError(null), Does.Contain("no password"));
			d.Password = null;
			Assert.That(d.GetStatements(null).Single(), Is.EqualTo("db.getSiblingDB(\"$external\").createUser({ user: \"" + name + "\", roles: [{ role: \"read\", db: \"" + _Database + "\" }] })"));
			await _ApplyAsync(p, d.GetStatements(null));

			IReadOnlyList<ICatalogItem> databases = await p.Catalog.Items.Single().GetChildrenAsync();
			MongoDbDatabaseItem ext = databases.OfType<MongoDbDatabaseItem>().Single(m => m.IsExternal);
			Assert.That((ext.Name, ext.Flags.HasFlag(CatalogItemFlag.SYSTEM), ext.Actions.Count), Is.EqualTo(("$external", true, 0)));
			Assert.That((await ext.GetChildrenAsync()).Cast<CatalogFolder>().Select(m => m.ContentKind), Is.EqualTo(new[] { CatalogKind.User }));
			Assert.That((await ext.GetPropertiesAsync()).Single().Value, Is.EqualTo("$external"));

			MongoDbUserItem user = (MongoDbUserItem) (await _FolderAsync(ext, "databases:folder.users")).Single(m => m.Name == name);
			Assert.That(await user.GetDefinitionAsync(), Is.EqualTo(d.GetStatements(null).Single()));
			Assert.That((await user.GetPropertiesAsync()).Single(m => m.Key == "mechanisms").Value, Is.EqualTo("external"));
			Assert.That((await MongoDbUserDefinition.LoadAsync(p.Catalog, MongoDbUserDefinition.EXTERNAL, name))!.Mechanisms, Is.Empty);

			MongoDbUserDefinition o = (await MongoDbUserDefinition.LoadAsync(p.Catalog, MongoDbUserDefinition.EXTERNAL, name))!;
			MongoDbUserDefinition c = o.Clone();
			c.Roles = [new("readAnyDatabase", "admin")];
			Assert.That(c.GetStatements(o).Single(), Is.EqualTo("db.getSiblingDB(\"$external\").updateUser(\"" + name + "\", { roles: [{ role: \"readAnyDatabase\", db: \"admin\" }] })"));
			await _ApplyAsync(p, c.GetStatements(o));

			MongoDbGrantWizard w = await MongoDbGrantWizard.LoadAsync(p.Catalog, MongoDbUserDefinition.EXTERNAL);
			Assert.That((w.IsExternal, w.Collections.Count, w.Roles.Count), Is.EqualTo((true, 0, 0)));
			Assert.That(w.Users, Has.Member(name));
			IReadOnlyList<string> s = w.GetRolesStatements([name], [new("read", _Database)], false);
			Assert.That(s.Single(), Is.EqualTo("db.getSiblingDB(\"$external\").grantRolesToUser(\"" + name + "\", [{ role: \"read\", db: \"" + _Database + "\" }])"));
			await _ApplyAsync(p, s);
			Assert.That((await MongoDbUserDefinition.LoadAsync(p.Catalog, MongoDbUserDefinition.EXTERNAL, name))!.Roles.Count, Is.EqualTo(2));

			await user.Actions.Single().ExecuteAsync(user);
			Assert.That(await MongoDbUserDefinition.LoadAsync(p.Catalog, MongoDbUserDefinition.EXTERNAL, name), Is.Null);
		}
		finally
		{
			try { await ((MongoDbConnection) p.Connection).Client.GetDatabase(MongoDbUserDefinition.EXTERNAL).RunCommandAsync<BsonDocument>(new BsonDocument("dropUser", name)); }
			catch(Exception) {}
		}
	}


	/// <summary>Without the right to read its users, <c>$external</c> is not shown (x.509 user with <c>readWriteAnyDatabase</c>).</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task ExternalHidden()
	{
		string[] tls = _GetConnectionString(_TLS_VARIABLE).Split(';');
		MongoDbProvider p = new() { Server = tls[0], Authentication = MongoDbAuthentication.X509, TlsCAFile = Path.Combine(tls[1], "ca.pem"),
									TlsCertificateFile = Path.Combine(tls[1], "client.pem"), DirectConnection = true };
		await p.OpenAsync();
		_Providers.Add(p);

		IReadOnlyList<ICatalogItem> databases = await p.Catalog.Items.Single().GetChildrenAsync();
		Assert.That(databases, Is.Not.Empty);
		Assert.That(databases.Any(m => m.Name == MongoDbUserDefinition.EXTERNAL), Is.False);
	}


	/// <summary>Users are created with <c>createUser</c> and changed with <c>updateUser</c>; the new user can sign in.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task UserDefinition()
	{
		MongoDbProvider p = await _OpenAsync();
		await _CreateObjectsAsync(p.CreateInterpreter());

		MongoDbUserDefinition t = (await MongoDbUserDefinition.LoadAsync(p.Catalog, _Database, null))!;
		Assert.That(t.AvailableRoles, Is.SupersetOf(new[] { "read@" + _Database, "readWrite@" + _Database, "readAnyDatabase@admin" }));
		Assert.That(t.AvailableRoles.ToList().IndexOf("read@" + _Database), Is.LessThan(t.AvailableRoles.ToList().IndexOf("readAnyDatabase@admin")));
		Assert.That(t.Mechanisms, Is.EqualTo(MongoDbUserDefinition.AllMechanisms));

		MongoDbUserDefinition d = t.Clone();
		d.Name = "ann";
		Assert.That(d.GetError(null), Does.Contain("password"));
		d.Password = "secret-1";
		d.Roles = [new("read", _Database), new("clusterMonitor", "admin")];
		d.CustomData = "{ team: 'sales' }";
		d.AuthenticationRestrictions = "[{ clientSource: ['0.0.0.0/0'] }]";
		Assert.That(d.GetError(null), Is.Null);
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("db.getSiblingDB(\"" + _Database + "\").createUser({ user: \"ann\", pwd: \"secret-1\", customData: { team: \"sales\" }, " +
															   "roles: [\"read\", { role: \"clusterMonitor\", db: \"admin\" }], authenticationRestrictions: [{ clientSource: [\"0.0.0.0/0\"] }] })"));
		await _ApplyAsync(p, d.GetStatements(null));

		MongoDbUserDefinition o = (await MongoDbUserDefinition.LoadAsync(p.Catalog, _Database, "ann"))!;
		Assert.That(o.Roles.Select(m => m.ToString()), Is.EqualTo(new[] { "clusterMonitor@admin", "read@" + _Database }));
		Assert.That(o.CustomData, Does.Contain("team: \"sales\""));
		Assert.That(o.AuthenticationRestrictions, Does.Contain("0.0.0.0/0"));
		Assert.That(o.UserId, Is.Not.Null);
		Assert.That(o.Users, Is.EqualTo(new[] { "ann" }));
		Assert.That(o.Clone().GetStatements(o), Is.Empty);
		Assert.That((await MongoDbUserDefinition.LoadAsync(p.Catalog, _Database, null))!.Users, Has.Member("ann"));

		MongoDbUserDefinition c = o.Clone();
		c.Roles = [new("readWrite", _Database)];
		c.CustomData = null;
		c.Mechanisms = ["SCRAM-SHA-256"];
		Assert.That(c.GetStatements(o).Single(), Is.EqualTo("db.getSiblingDB(\"" + _Database + "\").updateUser(\"ann\", { customData: {}, roles: [\"readWrite\"], mechanisms: [\"SCRAM-SHA-256\"] })"));
		await _ApplyAsync(p, c.GetStatements(o));
		o = (await MongoDbUserDefinition.LoadAsync(p.Catalog, _Database, "ann"))!;
		Assert.That((o.Roles.Single().Role, o.CustomData, o.Mechanisms.Single()), Is.EqualTo(("readWrite", (string?) null, "SCRAM-SHA-256")));

		c = o.Clone();
		c.Mechanisms = [.. MongoDbUserDefinition.AllMechanisms];
		Assert.That(c.GetError(o), Does.Contain("new password"));
		c.Password = "secret-2";
		Assert.That(c.GetError(o), Is.Null);
		Assert.That(c.GetStatements(o).Single(), Does.Contain("updateUser(\"ann\", { pwd: \"secret-2\", mechanisms: [\"SCRAM-SHA-256\", \"SCRAM-SHA-1\"] })"));
		await _ApplyAsync(p, c.GetStatements(o));
		Assert.That((await MongoDbUserDefinition.LoadAsync(p.Catalog, _Database, "ann"))!.Mechanisms.Count, Is.EqualTo(2));

		c.Name = "bob";
		Assert.That(c.GetError(o), Does.Contain("renamed"));
		Assert.That(new MongoDbUserDefinition(_Database, "ann") { Password = "x", Users = ["ann"] }.GetError(null), Does.Contain("already exists"));
		Assert.That(new MongoDbUserDefinition(_Database, "x") { Password = "x", CustomData = "[1]" }.GetError(null), Does.Contain("no document"));
		Assert.That(new MongoDbUserDefinition(_Database, "x") { Password = "x", Mechanisms = [] }.GetError(null), Does.Contain("mechanism"));

		MongoDbUserDefinition ext = new(MongoDbUserDefinition.EXTERNAL, "CN=client");
		Assert.That(ext.GetError(null), Is.Null);
		Assert.That(ext.GetStatements(null).Single(), Is.EqualTo("db.getSiblingDB(\"$external\").createUser({ user: \"CN=client\", roles: [] })"));
		Assert.That(MongoDbRoleReference.Parse(" read @ shop ", "x")!.ToString(), Is.EqualTo("read@shop"));
		Assert.That(MongoDbRoleReference.Parse("read", "shop")!.ToBson("shop").ToString(), Is.EqualTo("read"));
	}


	/// <summary>A user that has been created on a server with authentication can sign in and has its roles.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task UserSignIn()
	{
		MongoDbProvider p = await _OpenAsync(_AUTH_VARIABLE);
		MongoDbUserDefinition d = new(_Database, "ann") { Password = "secret-1", Roles = [new("read", _Database)] };
		await _ApplyAsync(p, d.GetStatements(null));
		await _ExecuteAsync(p.CreateInterpreter(), "db.people.insertOne({ _id: 1 })");

		string uri = _GetConnectionString(_AUTH_VARIABLE);
		MongoDbProvider q = _HostProvider(uri);
		q.Username = "ann";
		q.Password = "secret-1";
		q.AuthSource = _Database;
		q.Database = _Database;
		await q.OpenAsync();
		_Providers.Add(q);
		ISqlInterpreter ip = q.CreateInterpreter();
		SqlRun run = await _ExecuteAsync(ip, "db.people.countDocuments({})");
		Assert.That(Convert.ToInt64(run.Tables[^1].Rows[0][0]), Is.EqualTo(1));
		run = await _RunAsync(ip, "db.people.insertOne({ _id: 2 })", false);
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("not authorized"));

		MongoDbActivity own = await MongoDbActivity.LoadAsync(q.Catalog, idle: true, own: true);
		Assert.That(own.Operations.Where(m => m.User is not null).Select(m => m.User), Has.All.EqualTo("ann@" + _Database));
		await q.CloseAsync();
	}


	/// <summary>Roles are created with <c>createRole</c> and changed with <c>updateRole</c>; built-in roles are read-only.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task RoleDefinition()
	{
		MongoDbProvider p = await _OpenAsync();
		await _CreateObjectsAsync(p.CreateInterpreter());

		MongoDbRoleDefinition t = (await MongoDbRoleDefinition.LoadAsync(p.Catalog, _Database, null))!;
		Assert.That(t.Collections, Is.SupersetOf(new[] { "people", "adults" }));
		Assert.That(t.AvailableRoles, Has.Member("read@" + _Database).And.No.Member("readAnyDatabase@admin"));
		Assert.That(t.RoleNames, Has.Member("dbOwner"));

		MongoDbRoleDefinition d = t.Clone();
		d.Name = "sales";
		d.Privileges = [new MongoDbPrivilege(_Database, "people", "update", "find", "insert"), new MongoDbPrivilege(_Database, string.Empty, "listCollections")];
		d.Roles = [new("read", _Database)];
		Assert.That(d.GetError(null), Is.Null);
		Assert.That(d.GetStatements(null).Single(), Is.EqualTo("db.getSiblingDB(\"" + _Database + "\").createRole({ role: \"sales\", privileges: [" +
															   "{ resource: { db: \"" + _Database + "\", collection: \"people\" }, actions: [\"find\", \"insert\", \"update\"] }, " +
															   "{ resource: { db: \"" + _Database + "\", collection: \"\" }, actions: [\"listCollections\"] }], roles: [\"read\"] })"));
		await _ApplyAsync(p, d.GetStatements(null));

		MongoDbRoleDefinition o = (await MongoDbRoleDefinition.LoadAsync(p.Catalog, _Database, "sales"))!;
		Assert.That(o.IsBuiltin, Is.False);
		Assert.That(o.ReadOnlyReason, Is.Null);
		Assert.That(o.Privileges.Select(m => m.ToString()), Is.EquivalentTo(new[] { _Database + ".people: find, insert, update", _Database + ".*: listCollections" }));
		Assert.That(o.Roles.Single().ToString(), Is.EqualTo("read@" + _Database));
		Assert.That(o.InheritedPrivileges.Count, Is.GreaterThan(o.Privileges.Count));
		Assert.That(o.AvailableRoles, Has.No.Member("sales@" + _Database));
		Assert.That(o.Clone().GetStatements(o), Is.Empty);

		MongoDbRoleDefinition c = o.Clone();
		c.Privileges = [new MongoDbPrivilege(_Database, "people", "find")];
		c.Roles = [];
		c.AuthenticationRestrictions = "[{ clientSource: ['127.0.0.1'] }]";
		Assert.That(c.GetStatements(o).Single(), Is.EqualTo("db.getSiblingDB(\"" + _Database + "\").updateRole(\"sales\", { privileges: [{ resource: { db: \"" + _Database +
															"\", collection: \"people\" }, actions: [\"find\"] }], roles: [], authenticationRestrictions: [{ clientSource: [\"127.0.0.1\"] }] })"));
		await _ApplyAsync(p, c.GetStatements(o));
		o = (await MongoDbRoleDefinition.LoadAsync(p.Catalog, _Database, "sales"))!;
		Assert.That((o.Privileges.Single().ToString(), o.Roles.Count), Is.EqualTo((_Database + ".people: find", 0)));
		Assert.That(o.AuthenticationRestrictions, Does.Contain("127.0.0.1"));
		Assert.That(o.Clone().GetStatements(o), Is.Empty);

		c = o.Clone();
		c.Privileges = [new MongoDbPrivilege(MongoDbResourceType.CLUSTER, string.Empty, string.Empty, ["inprog"])];
		Assert.That(c.GetError(o), Does.Contain("may only hold privileges"));
		c.Privileges = [new MongoDbPrivilege(_Database, "people")];
		Assert.That(c.GetError(o), Does.Contain("no actions"));
		c.Privileges = [];
		c.Roles = [new("sales", _Database)];
		Assert.That(c.GetError(o), Does.Contain("itself"));
		c.Roles = [new("read", "other")];
		Assert.That(c.GetError(o), Does.Contain("may only inherit"));
		Assert.That(new MongoDbRoleDefinition(_Database, "sales") { RoleNames = o.RoleNames }.GetError(null), Does.Contain("already exists"));

		MongoDbRoleDefinition builtin = (await MongoDbRoleDefinition.LoadAsync(p.Catalog, _Database, "readWrite"))!;
		Assert.That(builtin.IsBuiltin, Is.True);
		Assert.That(builtin.ReadOnlyReason, Does.Contain("Built-in"));
		Assert.That(builtin.Privileges.Any(m => m.Actions.Contains("insert")), Is.True);

		MongoDbRoleDefinition admin = new("admin", "rqoon_test_monitor") { Privileges = [new MongoDbPrivilege(MongoDbResourceType.CLUSTER, string.Empty, string.Empty, ["inprog", "killop"]),
																						   new MongoDbPrivilege(string.Empty, "people", "find")] };
		Assert.That(admin.GetError(null), Is.Null);
		Assert.That(admin.GetStatements(null).Single(), Does.Contain("{ resource: { cluster: true }, actions: [\"inprog\", \"killop\"] }, { resource: { db: \"\", collection: \"people\" }"));
	}


	/// <summary>The grant wizard grants and revokes privileges for many roles and roles for many users.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task GrantWizard()
	{
		MongoDbProvider p = await _OpenAsync();
		await _CreateObjectsAsync(p.CreateInterpreter());
		await _ApplyAsync(p, [.. new MongoDbRoleDefinition(_Database, "a").GetStatements(null), .. new MongoDbRoleDefinition(_Database, "b").GetStatements(null),
							  .. new MongoDbUserDefinition(_Database, "ann") { Password = "x" }.GetStatements(null),
							  .. new MongoDbUserDefinition(_Database, "bob") { Password = "x", Roles = [new("read", _Database)] }.GetStatements(null)]);

		MongoDbGrantWizard w = await MongoDbGrantWizard.LoadAsync(p.Catalog, _Database);
		Assert.That(w.Collections, Is.EqualTo(new[] { "adults", "order items", "people", "weather" }));
		Assert.That(w.Roles, Is.EqualTo(new[] { "a", "b" }));
		Assert.That(w.Users, Is.EqualTo(new[] { "ann", "bob" }));
		Assert.That(w.AvailableRoles.Select(m => m.ToString()), Has.Member("a@" + _Database).And.Member("read@" + _Database).And.Member("readAnyDatabase@admin"));

		Assert.That(w.GetPrivilegesError([], ["a"], ["find"]), Does.Contain("collection"));
		Assert.That(w.GetPrivilegesError(["people"], [], ["find"]), Does.Contain("role"));
		Assert.That(w.GetPrivilegesError(["people"], ["a"], []), Does.Contain("action"));
		Assert.That(w.GetPrivilegesError(["people"], ["a"], ["find"]), Is.Null);

		IReadOnlyList<string> s = w.GetPrivilegesStatements(["people", "order items"], ["a", "b"], ["insert", "find"], false);
		Assert.That(s.Count, Is.EqualTo(2));
		Assert.That(s[0], Is.EqualTo("db.getSiblingDB(\"" + _Database + "\").grantPrivilegesToRole(\"a\", [{ resource: { db: \"" + _Database + "\", collection: \"people\" }, " +
									 "actions: [\"find\", \"insert\"] }, { resource: { db: \"" + _Database + "\", collection: \"order items\" }, actions: [\"find\", \"insert\"] }])"));
		await _ApplyAsync(p, s);
		MongoDbRoleDefinition b = (await MongoDbRoleDefinition.LoadAsync(p.Catalog, _Database, "b"))!;
		Assert.That(b.Privileges.Select(m => m.ToString()), Is.EquivalentTo(new[] { _Database + ".people: find, insert", _Database + ".order items: find, insert" }));

		await _ApplyAsync(p, w.GetPrivilegesStatements(["people", "order items"], ["b"], ["insert"], true));
		b = (await MongoDbRoleDefinition.LoadAsync(p.Catalog, _Database, "b"))!;
		Assert.That(b.Privileges.Select(m => m.ToString()), Is.EquivalentTo(new[] { _Database + ".people: find", _Database + ".order items: find" }));
		await _ApplyAsync(p, w.GetPrivilegesStatements([string.Empty], ["b"], ["update"], true));

		Assert.That(w.GetRolesError(["ann"], []), Does.Contain("role"));
		Assert.That(w.GetRolesError([], [new("a", _Database)]), Does.Contain("user"));
		s = w.GetRolesStatements(["ann", "bob"], [new("a", _Database), new("readAnyDatabase", "admin")], false);
		Assert.That(s[1], Is.EqualTo("db.getSiblingDB(\"" + _Database + "\").grantRolesToUser(\"bob\", [\"a\", { role: \"readAnyDatabase\", db: \"admin\" }])"));
		await _ApplyAsync(p, s);
		MongoDbUserDefinition bob = (await MongoDbUserDefinition.LoadAsync(p.Catalog, _Database, "bob"))!;
		Assert.That(bob.Roles.Select(m => m.ToString()), Is.EqualTo(new[] { "a@" + _Database, "read@" + _Database, "readAnyDatabase@admin" }.Order(StringComparer.Ordinal)
																			.OrderBy(m => m.Split('@')[1], StringComparer.Ordinal)));

		await _ApplyAsync(p, w.GetRolesStatements(["ann", "bob"], [new("readAnyDatabase", "admin"), new("read", _Database)], true));
		Assert.That((await MongoDbUserDefinition.LoadAsync(p.Catalog, _Database, "bob"))!.Roles.Single().ToString(), Is.EqualTo("a@" + _Database));
		Assert.That((await MongoDbUserDefinition.LoadAsync(p.Catalog, _Database, "ann"))!.Roles.Single().ToString(), Is.EqualTo("a@" + _Database));
	}


	/// <summary>The activity reads the operations of the server with filters and kills an operation.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Activity()
	{
		MongoDbProvider p = await _OpenAsync();
		await _CreateObjectsAsync(p.CreateInterpreter());

		MongoDbProvider q = await _OpenAsync();
		ISqlInterpreter slow = q.CreateInterpreter();
		Task<SqlRun> running = _RunAsync(slow, "db.people.find({ $where: 'sleep(500) || true' }).comment('rqoon-test-slow')", false);

		MongoDbOperation? op = null;
		for(int i = 0; (i < 50) && (op is null); i++)
		{
			await Task.Delay(100);
			MongoDbActivity a = await MongoDbActivity.LoadAsync(p.Catalog, filter: "{ 'command.comment': 'rqoon-test-slow' }");
			op = a.Operations.FirstOrDefault();
		}
		Assert.That(op, Is.Not.Null, "The slow operation has not been found.");
		Assert.That((op!.IsActive, op.CanKill, op.IsSystem, op.Namespace, op.Database), Is.EqualTo((true, true, false, _Database + ".people", _Database)));
		Assert.That(op.Command, Does.StartWith("{ find: \"people\""));
		Assert.That(op.Command, Does.Not.Contain("lsid"));
		Assert.That(op.CommandStatement, Does.StartWith("db.getSiblingDB(\"" + _Database + "\").runCommand({ find: \"people\""));
		Assert.That(op.Duration, Is.Not.Null);
		Assert.That(MongoDbActivity.GetKillStatement(op.Opid!), Is.EqualTo("db.getSiblingDB(\"admin\").killOp(" + op.OpidText + ")"));

		MongoDbActivity all = await MongoDbActivity.LoadAsync(p.Catalog);
		Assert.That(all.GetOperation(op.OpidText), Is.Not.Null);
		Assert.That(all.Operations.Any(m => m.Command?.Contains("rqoon:currentOp") == true), Is.False, "The own $currentOp is left out.");
		Assert.That(all.Operations.Any(m => m.IsSystem), Is.False);
		Assert.That(all.ActiveCount, Is.GreaterThanOrEqualTo(1));
		Assert.That((await MongoDbActivity.LoadAsync(p.Catalog, system: true)).Operations.Any(m => m.IsSystem), Is.True);
		Assert.That((await MongoDbActivity.LoadAsync(p.Catalog, idle: true)).Operations.Any(m => !m.IsActive), Is.True);

		await MongoDbActivity.KillAsync(p.Catalog, op.Opid!);
		SqlRun run = await running;
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("interrupted").IgnoreCase);

		Assert.That(MongoDbActivity.GetFilterError("{ a: "), Does.Contain("no document"));
		Assert.That(MongoDbActivity.GetFilterError(" "), Is.Null);
		await Assert.ThrowsAsync<FormatException>(() => MongoDbActivity.LoadAsync(p.Catalog, filter: "[1]"));
	}


	/// <summary>The activity of a sharded cluster has the operations of the shards; a <c>mongos</c> has no profiler.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task ShardedActivity()
	{
		MongoDbProvider p = await _OpenAsync(_SHARDED_VARIABLE);
		MongoDbActivity a = await MongoDbActivity.LoadAsync(p.Catalog, system: true);
		Assert.That(a.Operations.Where(m => m.Opid is not null).Select(m => m.Shard), Has.Some.Not.Null);
		Assert.That(a.Operations.Where(m => m.Shard is not null && m.Opid is not null).Select(m => m.OpidText), Has.All.Contain(":"));

		MongoDbProfiler pr = await MongoDbProfiler.LoadAsync(p.Catalog, _Database);
		Assert.That(pr.IsRouter, Is.True);
		Assert.That(await pr.ReadAsync(p.Catalog), Is.Empty);

		await _ExecuteAsync(p.CreateInterpreter(), "db.t.insertMany([{ a: 1 }, { a: 2 }])\ndb.t.createIndex({ a: 1 })");
		MongoDbStatistics s = await MongoDbStatistics.LoadAsync(p.Catalog, _Database);
		MongoDbCollectionStatistics t = s.Collections.Single();
		Assert.That((t.Count, t.Shards.Count, t.Error), Is.EqualTo((2L, 1, (string?) null)));
		Assert.That(s.Indexes.Single(m => m.Name == "a_1").Size, Is.GreaterThan(0));
	}


	/// <summary>The profiler is turned on and off, records operations and is cleared.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Profiler()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		await _CreateObjectsAsync(ip);

		MongoDbProfiler pr = await MongoDbProfiler.LoadAsync(p.Catalog, _Database);
		Assert.That((pr.Level, pr.IsRouter, pr.SampleRate), Is.EqualTo((0, false, 1.0)));
		Assert.That(pr.GetStatement(), Is.EqualTo("db.getSiblingDB(\"" + _Database + "\").setProfilingLevel(0, { slowms: " + pr.SlowMs + ", sampleRate: 1 })"));

		MongoDbProfiler c = pr.Clone();
		c.Level = 2;
		c.SlowMs = 50;
		await c.ApplyAsync(p.Catalog);
		pr = await MongoDbProfiler.LoadAsync(p.Catalog, _Database);
		Assert.That((pr.Level, pr.SlowMs), Is.EqualTo((2, 50L)));

		await _ExecuteAsync(ip, "db.people.find({ age: { $gt: 30 } }).comment('rqoon-profiled')");
		IReadOnlyList<MongoDbProfileEntry> entries = await pr.ReadAsync(p.Catalog);
		MongoDbProfileEntry e = entries.First(m => m.Command?.Contains("rqoon-profiled") == true);
		Assert.That((e.Operation, e.Namespace, e.Returned, e.DocumentsExamined), Is.EqualTo(("query", _Database + ".people", 2L, 3L)));
		Assert.That((e.IsCollectionScan, e.Time is not null, e.Milliseconds is not null), Is.EqualTo((true, true, true)));
		Assert.That(e.CommandStatement, Does.StartWith("db.getSiblingDB(\"" + _Database + "\").runCommand({ find: \"people\""));
		Assert.That(entries.Select(m => m.Time), Is.Ordered.Descending);
		Assert.That(await pr.ReadAsync(p.Catalog, 1), Has.Count.EqualTo(1));
		Assert.That(await pr.ReadAsync(p.Catalog, minMilliseconds: 100000), Is.Empty);

		await pr.ClearAsync(p.Catalog);
		Assert.That((await pr.ReadAsync(p.Catalog)).Any(m => m.Command?.Contains("rqoon-profiled") == true), Is.False);
		Assert.That((await MongoDbProfiler.LoadAsync(p.Catalog, _Database)).Level, Is.EqualTo(2));

		c.Level = 0;
		await c.ApplyAsync(p.Catalog);
		Assert.That((await MongoDbProfiler.LoadAsync(p.Catalog, _Database)).Level, Is.EqualTo(0));

		c.Level = 3;
		Assert.That(c.GetError(), Does.Contain("0, 1 or 2"));
		c.Level = 1;
		c.SampleRate = 1.5;
		Assert.That(c.GetError(), Does.Contain("sample rate"));
		await Assert.ThrowsAsync<ArgumentException>(() => c.ApplyAsync(p.Catalog));
	}


	/// <summary>The statistics read the sizes of the collections and the sizes and use of their indexes.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Statistics()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		await _CreateObjectsAsync(ip);
		await _ExecuteAsync(ip, "db.people.find({ name: 'Ann' }).hint({ name: 1 }).toArray()");

		MongoDbStatistics s = await MongoDbStatistics.LoadAsync(p.Catalog, _Database);
		Assert.That(s.Database, Is.EqualTo(_Database));
		Assert.That(s.Collections.Select(m => m.Name), Is.EquivalentTo(new[] { "people", "order items", "weather" }));
		MongoDbCollectionStatistics people = s.Collections.Single(m => m.Name == "people");
		Assert.That((people.Count, people.IndexCount, people.Error, people.IsCapped), Is.EqualTo((3L, 3, (string?) null, false)));
		Assert.That(people.Size, Is.GreaterThan(0));
		Assert.That(people.AverageSize, Is.EqualTo(people.Size / 3));
		Assert.That(people.TotalSize, Is.EqualTo(people.StorageSize + people.IndexSize));
		Assert.That(s.Collections.Single(m => m.Name == "weather").Kind, Is.EqualTo(MongoDbKinds.TimeSeries));
		Assert.That(s.Collections.Select(m => m.TotalSize), Is.Ordered.Descending);

		List<MongoDbIndexStatistics> idx = s.Indexes.Where(m => m.Collection == "people").ToList();
		Assert.That(idx.Select(m => m.Name), Is.EquivalentTo(new[] { "_id_", "name_1", "by_age" }));
		MongoDbIndexStatistics name = idx.Single(m => m.Name == "name_1");
		Assert.That((name.Keys, name.Accesses, name.IsUnused), Is.EqualTo(("{ name: 1 }", 1L, false)));
		Assert.That(name.Size, Is.GreaterThan(0));
		Assert.That(name.Since, Is.Not.Null);
		Assert.That(idx.Single(m => m.Name == "by_age").IsUnused, Is.True);
		Assert.That(idx.Single(m => m.Name == "_id_").IsUnused, Is.False);
		Assert.That(s.UnusedCount, Is.GreaterThanOrEqualTo(1));
		Assert.That(s.DocumentCount, Is.GreaterThanOrEqualTo(4L), "dbStats counts the buckets of time series and system.views too.");
		Assert.That(s.ViewCount, Is.GreaterThanOrEqualTo(1L));
		Assert.That(s.TotalSize, Is.EqualTo(s.StorageSize + s.IndexSize));

		Assert.That(MongoDbStatistics.FormatSize(512), Is.EqualTo(512.ToString("N0") + " B"));
		Assert.That(MongoDbStatistics.FormatSize(1536), Is.EqualTo(1.5.ToString("N1") + " KB"));
		Assert.That(MongoDbStatistics.FormatSize(3L * 1024 * 1024 * 1024), Is.EqualTo(3.0.ToString("N1") + " GB"));
	}


	/// <summary>Gets all nodes of a plan.</summary>
	/// <param name="nodes">Nodes.</param>
	/// <returns>Returns the nodes and all nodes below them.</returns>
	private static IEnumerable<SqlPlanNode> _AllNodes(IEnumerable<SqlPlanNode> nodes)
	{
		foreach(SqlPlanNode i in nodes)
		{
			yield return i;
			foreach(SqlPlanNode j in _AllNodes(i.Children)) { yield return j; }
		}
	}


	/// <summary>Values are written in the shell syntax, long documents with one field per line.</summary>
	[Test]
	public void ShellWriter()
	{
		MongoDB.Bson.BsonDocument d = new()
		{
			{ "_id", new MongoDB.Bson.ObjectId("6570a1b2c3d4e5f601234567") }, { "n", 5000000000L }, { "i", 5 }, { "s", "x\"y" },
			{ "d", new DateTime(2026, 11, 28, 10, 0, 0, DateTimeKind.Utc) }, { "order items", true }, { "a", new MongoDB.Bson.BsonArray { 1, 2 } }
		};
		Assert.That(_MongoDbShellWriter.Write(d), Is.EqualTo("{ _id: ObjectId(\"6570a1b2c3d4e5f601234567\"), n: NumberLong(\"5000000000\"), i: 5, s: \"x\\\"y\", " +
															 "d: ISODate(\"2026-11-28T10:00:00.000Z\"), \"order items\": true, a: [1, 2] }"));
		Assert.That(_MongoDbShellWriter.Write(d, true), Does.StartWith("{\n  _id: ObjectId("));
		Assert.That(_MongoDbShellWriter.Write(new MongoDB.Bson.BsonDocument("a", 1), true), Is.EqualTo("{ a: 1 }"));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// completion                                                                                                       //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the completion at the end of a script or at the position of <c>|</c>.</summary>
	/// <param name="script">Script.</param>
	/// <param name="catalog">Catalog cache, NULL for none.</param>
	/// <param name="trigger">Trigger character.</param>
	/// <returns>Returns the list, NULL if nothing fits.</returns>
	private static async Task<SqlCompletionList?> _CompleteAsync(string script, SqlCatalogCache? catalog = null, char? trigger = null)
	{
		int position = script.IndexOf('|');
		if(position < 0) { position = script.Length; } else { script = script.Remove(position, 1); }
		return await MongoDbLanguage.Instance.GetCompletionsAsync(script, position, catalog, trigger);
	}


	/// <summary>Gets the texts of the completion.</summary>
	/// <param name="script">Script.</param>
	/// <param name="catalog">Catalog cache, NULL for none.</param>
	/// <param name="trigger">Trigger character.</param>
	/// <returns>Returns the texts, empty if nothing fits.</returns>
	private static async Task<List<string>> _TextsAsync(string script, SqlCatalogCache? catalog = null, char? trigger = null)
	{
		return ((await _CompleteAsync(script, catalog, trigger))?.Items.Select(m => m.Text).ToList() ?? []);
	}


	/// <summary>Members after a dot, operators in documents and stages in pipelines, without a catalog.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Completion()
	{
		Assert.That(MongoDbLanguage.Instance.HasMethodCalls, Is.True);

		List<string> texts = await _TextsAsync("db.", trigger: '.');
		Assert.That(texts, Does.Contain("getSiblingDB").And.Contain("createCollection").And.Not.Contain("insertOne"));
		texts = await _TextsAsync("db.people.", trigger: '.');
		Assert.That(texts, Does.Contain("find").And.Contain("insertOne").And.Contain("createIndex").And.Not.Contain("getSiblingDB"));
		texts = await _TextsAsync("db.people.find({ a: 1 })\n  .", trigger: '.');
		Assert.That(texts, Does.Contain("sort").And.Contain("limit").And.Not.Contain("insertOne"));
		Assert.That(await _TextsAsync("db.getSiblingDB('x').getCollection('y').aggregate([]).", trigger: '.'), Does.Contain("toArray").And.Not.Contain("sort"));
		Assert.That(await _TextsAsync("db.people.explain().", trigger: '.'), Does.Contain("find"));
		Assert.That(await _TextsAsync("rs.", trigger: '.'), Does.Contain("status"));
		Assert.That(await _TextsAsync("db.getMongo().", trigger: '.'), Does.Contain("startSession"));
		Assert.That(await _TextsAsync("x.", trigger: '.'), Is.Empty);
		Assert.That(await _TextsAsync("db.people.find({ ", trigger: ' '), Is.Empty);

		Assert.That(await _TextsAsync("db.people.find({ age: { $"), Does.Contain("$gt").And.Not.Contain("$match"));
		Assert.That(await _TextsAsync("db.people.find({ $"), Does.Contain("$or").And.Not.Contain("$gt"));
		Assert.That(await _TextsAsync("db.people.find({ $or: [{ age: { $"), Does.Contain("$lt"));
		Assert.That(await _TextsAsync("db.people.updateOne({ _id: 1 }, { $"), Does.Contain("$set").And.Not.Contain("$gt"));
		Assert.That(await _TextsAsync("db.people.aggregate([{ $match: {} }, { $"), Does.Contain("$group").And.Not.Contain("$gt"));
		Assert.That(await _TextsAsync("db.people.aggregate([{ $group: { _id: '$a', n: { $"), Does.Contain("$sum").And.Not.Contain("$group"));
		Assert.That(await _TextsAsync("db.people.aggregate([{ $match: { age: { $"), Does.Contain("$gte"));
		Assert.That(await _TextsAsync("db.people.aggregate([{ $lookup: { f"), Does.Contain("from").And.Contain("foreignField"));
		Assert.That(await _TextsAsync("db.people.aggregate([{ $project: { x: { $"), Does.Contain("$concat"));

		texts = await _TextsAsync("");
		Assert.That(texts, Does.Contain("db").And.Contain("show").And.Contain("ObjectId"));
		Assert.That(await _TextsAsync("db.people.find()\n"), Does.Contain("use"));
		Assert.That(await _TextsAsync("show ", trigger: ' '), Does.Contain("dbs").And.Contain("collections"));
		Assert.That(await _TextsAsync("db.a.find({ x: ", trigger: ' '), Is.Empty);
		Assert.That(await _TextsAsync("db.a.find({ x: O"), Does.Contain("ObjectId").And.Not.Contain("show"));
		Assert.That(await _TextsAsync("// db."), Is.Empty);

		SqlCompletionList list = (await _CompleteAsync("db.people.fi|nd()"))!;
		Assert.That((list.ReplaceStart, list.ReplaceLength), Is.EqualTo((10, 4)));
		SqlCompletionItem find = list.Items.Single(m => m.Text == "find");
		Assert.That(find.InsertText, Is.EqualTo("find()"));
		Assert.That(find.Description, Does.Contain("find(filter)"));
		Assert.That(list.Items.Single(m => m.Text == "insertOne").CaretPosition, Is.EqualTo(10));
	}


	/// <summary>Collections, databases and fields from the catalog.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task CompletionWithCatalog()
	{
		MongoDbProvider p = await _OpenAsync();
		await _CreateObjectsAsync(p.CreateInterpreter());
		SqlCatalogCache cache = new(p.Catalog);
		await cache.LoadAsync();

		SqlCompletionList list = (await _CompleteAsync("db.", cache, '.'))!;
		Assert.That(list.Items.Single(m => m.Text == "people").InsertText, Is.EqualTo("people"));
		Assert.That(list.Items.Single(m => m.Text == "order items").InsertText, Is.EqualTo("getCollection(\"order items\")"));
		Assert.That(list.Items.Single(m => m.Text == "people").CatalogItem, Is.InstanceOf<MongoDbCollectionItem>());
		Assert.That(await _TextsAsync("db.getSiblingDB(\"" + _Database + "\").", cache, '.'), Does.Contain("weather"));
		Assert.That(await _TextsAsync("use admin\ndb.", cache, '.'), Does.Not.Contain("people"));

		string script = ("use " + _Database + "\ndb.");
		Assert.That((await MongoDbLanguage.Instance.GetCompletionsAsync("db.", 3, cache, '.', "admin"))!.Items.Select(m => m.Text), Does.Not.Contain("people"),
					"db is the database of the editor's connection.");
		Assert.That((await MongoDbLanguage.Instance.GetCompletionsAsync(script, script.Length, cache, '.', "admin"))!.Items.Select(m => m.Text), Does.Contain("people"),
					"use in the script takes precedence.");
		Assert.That((await MongoDbLanguage.Instance.GetCompletionsAsync("db.", 3, cache, '.', " "))!.Items.Select(m => m.Text), Does.Contain("people"),
					"An empty database stands for the default database.");

		list = (await _CompleteAsync("db.people.find({ ", cache))!;
		Assert.That(list.Items.Select(m => m.Text), Does.Contain("name").And.Contain("address.city").And.Contain("$or"));
		Assert.That(list.Items.Single(m => m.Text == "address.city").InsertText, Is.EqualTo("\"address.city\""));
		Assert.That(list.Items.Single(m => m.Text == "age").Detail, Is.EqualTo("int | null"));
		Assert.That(await _TextsAsync("db.people.find({}, { \"address.", cache, '.'), Is.EqualTo(new[] { "city", "zip" }));
		Assert.That(await _TextsAsync("db.people.insertOne({ address: { ", cache), Is.EqualTo(new[] { "city", "zip" }));
		Assert.That(await _TextsAsync("db.people.find().sort({ ", cache), Does.Contain("age"));
		Assert.That(await _TextsAsync("db.people.aggregate([{ $group: { _id: \"$", cache), Does.Contain("$name").And.Contain("$address"));
		Assert.That(await _TextsAsync("db.people.aggregate([{ $project: { c: \"$address.", cache, '.'), Is.EqualTo(new[] { "city", "zip" }));
		Assert.That(await _TextsAsync("db.people.updateOne({}, { $set: { ", cache), Does.Contain("name"));
		Assert.That(await _TextsAsync("db.getCollection(\"", cache), Does.Contain("order items"));
		Assert.That(await _TextsAsync("db.getSiblingDB(\"", cache), Does.Contain(_Database));
		Assert.That(await _TextsAsync("use ", cache, ' '), Does.Contain(_Database).And.Contain("admin"));
	}


	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// transfer                                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Queries for the columns of a collection read a sample and return no rows; bulk inserts write documents with
	///          <c>insertMany</c> in a transaction, with nested fields, without NULL values and with object ids from texts.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task BulkInsert()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		await _CreateObjectsAsync(ip);
		await _ExecuteAsync(ip, "db.oid.insertOne({ _id: ObjectId('650000000000000000000001'), name: 'x' })");

		await using(ISqlRowReader r = await ip.OpenReaderAsync("SELECT * FROM db.people WHERE 1 = 0"))
		{
			Assert.That(r.Columns.Select(m => m.Name), Is.EqualTo(new[] { "_id", "name", "age", "address" }));
			Assert.That(r.Columns[0].Type, Is.EqualTo(typeof(int)));
			Assert.That(await r.ReadAsync(), Is.Null);
			Assert.That(r.RowCount, Is.EqualTo(0));
		}
		Assert.That(ip.IsBusy, Is.False);
		await using(ISqlRowReader r = await ip.OpenReaderAsync("SELECT \"_id\", [name], `x.y` FROM db.getSiblingDB(\"" + _Database + "\").people WHERE 1 = 0"))
		{
			Assert.That(r.Columns.Select(m => (m.Name, m.Type)), Is.EqualTo(new[] { ("_id", typeof(int)), ("name", typeof(string)), ("x.y", typeof(object)) }));
			Assert.That(r.Columns[0].IsKey, Is.True);
			Assert.That(r.Columns[1].BaseTableName, Is.EqualTo("people"));
		}

		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync("db.getCollection(\"new items\")", ["_id", "name", "address.city", "address.zip", "n"]))
		{
			Assert.That(bulk, Is.InstanceOf<MongoDbBulkInsert>());
			Assert.That(bulk.OwnsTransaction, Is.EqualTo(p.Transaction is not null));
			Assert.That(bulk.Columns.Select(m => m.Type), Is.All.EqualTo(typeof(object)));
			await bulk.WriteAsync([1, "Ann", "Wien", "1010", 2.5]);
			await bulk.WriteAsync([null, "Bob", null, null, 7L]);
			Assert.That(await bulk.CompleteAsync(), Is.EqualTo(2L));
		}
		Assert.That(ip.IsBusy, Is.False);
		Assert.That(p.Transaction, Is.Null);
		var coll = ((MongoDbConnection) p.Connection).Client.GetDatabase(_Database).GetCollection<BsonDocument>("new items");
		List<BsonDocument> docs = await coll.Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
		Assert.That(docs, Has.Count.EqualTo(2));
		Assert.That(docs.Single(m => m["name"] == "Ann").ToJson(), Is.EqualTo("{ \"_id\" : 1, \"name\" : \"Ann\", \"address\" : { \"city\" : \"Wien\", \"zip\" : \"1010\" }, \"n\" : 2.5 }"));
		BsonDocument bob = docs.Single(m => m["name"] == "Bob");
		Assert.That((bob["_id"].BsonType, bob.Contains("address"), bob["n"].BsonType), Is.EqualTo((BsonType.ObjectId, false, BsonType.Int64)));
		if(ip.TransactionLog.Entries.LastOrDefault(m => m.Kind == SqlTransactionLogEntryKind.CHANGE) is SqlTransactionLogEntry change)
		{
			Assert.That(change.Statement!.Text, Is.EqualTo("db.getCollection(\"new items\").insertMany([...])"));
			Assert.That(change.RowsAffected, Is.EqualTo(2L));
		}

		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync("db.oid", ["_id", "name"]))
		{
			Assert.That(bulk.Columns[0].DataTypeName, Is.EqualTo("objectId"));
			await bulk.WriteAsync(["650000000000000000000002", "y"]);
			await bulk.WriteAsync(["no id", "z"]);
			await bulk.CompleteAsync();
		}
		List<BsonDocument> oids = await ((MongoDbConnection) p.Connection).Client.GetDatabase(_Database).GetCollection<BsonDocument>("oid").Find(FilterDefinition<BsonDocument>.Empty).ToListAsync();
		Assert.That(oids.Select(m => m["_id"].BsonType), Is.EqualTo(new[] { BsonType.ObjectId, BsonType.ObjectId, BsonType.String }));

		bool owned;
		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync("db.oid", ["name"]))
		{
			await bulk.WriteAsync(["rolled back"]);
			await bulk.FlushAsync();
			owned = bulk.OwnsTransaction;
		}
		Assert.That(await ((MongoDbConnection) p.Connection).Client.GetDatabase(_Database).GetCollection<BsonDocument>("oid").CountDocumentsAsync(new BsonDocument()),
					Is.EqualTo(owned ? 3L : 4L));

		await using(ISqlBulkInsert bulk = await ip.BeginBulkInsertAsync("db.people", ["_id", "name"]))
		{
			SqlBulkInsertException? ex = null;
			try
			{
				await bulk.WriteAsync([10, "Dan"]);
				await bulk.WriteAsync([1, "duplicate"]);
				await bulk.FlushAsync();
			}
			catch(SqlBulkInsertException e) { ex = e; }
			Assert.That(ex, Is.Not.Null);
			Assert.That((ex!.FirstRow, ex.Count), Is.EqualTo((0L, 2)));
		}
		Assert.That(async () => await ip.BeginBulkInsertAsync("people", ["a"]), Throws.ArgumentException.With.Message.Contains("people"));
	}


	/// <summary>Collections are exported as JSON, CSV, TSV and BSON with fields, filter, sort and limit, and imported again with
	///          the modes; errors are counted.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task ExportImport()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		await _CreateObjectsAsync(ip);
		string dir = Directory.CreateTempSubdirectory("rqoon_mongo_").FullName;
		try
		{
			string json = Path.Combine(dir, "people.json");
			Assert.That(await new MongoDbExporter(_Database, "people") { Sort = "{ _id: -1 }" }.ExportAsync(p.Catalog, json), Is.EqualTo(3L));
			string[] lines = File.ReadAllLines(json);
			Assert.That(lines, Has.Length.EqualTo(3));
			Assert.That(lines[0], Does.StartWith("{ \"_id\" : 3,"));

			string csv = Path.Combine(dir, "people.csv");
			long n = await new MongoDbExporter(_Database, "people") { Format = MongoDbFileFormat.CSV, Fields = "_id, name, address.city", Filter = "{ age: { $gte: 30 } }" }
							.ExportAsync(p.Catalog, csv);
			Assert.That(n, Is.EqualTo(2L));
			Assert.That(File.ReadAllText(csv), Is.EqualTo("_id,name,address.city\n1,Ann,Wien\n3,Cid,Graz\n"));

			string array = Path.Combine(dir, "adults.json");
			Assert.That(await new MongoDbExporter(_Database, "adults") { Format = MongoDbFileFormat.JSON_ARRAY, Pretty = true, Limit = 1, Skip = 1, Sort = "{ _id: 1 }" }
							.ExportAsync(p.Catalog, array), Is.EqualTo(1L));
			Assert.That(File.ReadAllText(array), Does.StartWith("[").And.Contain("\"Cid\""));

			string bson = Path.Combine(dir, "people.bson");
			Assert.That(await new MongoDbExporter(_Database, "people") { Format = MongoDbFileFormat.BSON }.ExportAsync(p.Catalog, bson), Is.EqualTo(3L));

			Assert.That(new MongoDbExporter(_Database, "people") { Filter = "{ a: " }.GetError(), Does.Contain("filter"));
			Assert.That(new MongoDbExporter(_Database, "people") { Limit = -1 }.GetError(), Is.Not.Null);
			Assert.That(async () => await new MongoDbExporter(_Database, "people") { Sort = "x" }.ExportAsync(p.Catalog, Path.Combine(dir, "x.json")), Throws.InvalidOperationException);
			Assert.That(File.Exists(Path.Combine(dir, "x.json")), Is.False);
			Assert.That((MongoDbExporter.GetFormat("a.CSV"), MongoDbExporter.GetFormat("a.ndjson"), MongoDbExporter.GetFormat("a.txt")),
						Is.EqualTo(((MongoDbFileFormat?) MongoDbFileFormat.CSV, (MongoDbFileFormat?) MongoDbFileFormat.JSON, (MongoDbFileFormat?) null)));
			Assert.That(MongoDbExporter.GetExtension(MongoDbFileFormat.JSON_ARRAY), Is.EqualTo("json"));

			var db = ((MongoDbConnection) p.Connection).Client.GetDatabase(_Database);
			MongoDbImportResult r = await new MongoDbImporter(_Database, "copy") { Format = MongoDbFileFormat.BSON }.ImportAsync(p.Catalog, bson);
			Assert.That((r.Read, r.Inserted, r.Failed), Is.EqualTo((3L, 3L, 0L)));
			Assert.That(await db.GetCollection<BsonDocument>("copy").Find(new BsonDocument("_id", 1)).FirstAsync(), Is.EqualTo(
						await db.GetCollection<BsonDocument>("people").Find(new BsonDocument("_id", 1)).FirstAsync()));

			r = await new MongoDbImporter(_Database, "copy").ImportAsync(p.Catalog, array);
			Assert.That((r.Read, r.Inserted, r.Failed, r.Errors.Count), Is.EqualTo((1L, 0L, 1L, 1)));

			File.WriteAllText(csv, "_id,name,age\n1,Anna,32\n9,Ida,\n");
			r = await new MongoDbImporter(_Database, "copy") { Format = MongoDbFileFormat.CSV, Mode = MongoDbImportMode.MERGE, IgnoreBlanks = true }.ImportAsync(p.Catalog, csv);
			Assert.That((r.Read, r.Matched, r.Modified, r.Upserted), Is.EqualTo((2L, 1L, 1L, 1L)));
			BsonDocument anna = await db.GetCollection<BsonDocument>("copy").Find(new BsonDocument("_id", 1)).FirstAsync();
			Assert.That((anna["name"].AsString, anna["age"].AsInt32, anna["address"]["city"].AsString), Is.EqualTo(("Anna", 32, "Wien")));
			Assert.That((await db.GetCollection<BsonDocument>("copy").Find(new BsonDocument("_id", 9)).FirstAsync()).Contains("age"), Is.False);

			File.WriteAllText(csv, "x.int32(),y.string()\n1,a\n");
			r = await new MongoDbImporter(_Database, "typed") { Format = MongoDbFileFormat.CSV, ColumnsHaveTypes = true, Drop = true }.ImportAsync(p.Catalog, csv);
			BsonDocument typed = await db.GetCollection<BsonDocument>("typed").Find(FilterDefinition<BsonDocument>.Empty).FirstAsync();
			Assert.That((typed["x"].BsonType, typed["y"].BsonType), Is.EqualTo((BsonType.Int32, BsonType.String)));

			File.WriteAllText(csv, "1\tz\n");
			r = await new MongoDbImporter(_Database, "typed") { Format = MongoDbFileFormat.TSV, Fields = "x, y", Mode = MongoDbImportMode.DELETE, UpsertFields = "x" }
							.ImportAsync(p.Catalog, csv);
			Assert.That(r.Deleted, Is.EqualTo(1L));

			Assert.That(new MongoDbImporter(_Database).GetError(), Is.Not.Null);
			Assert.That(new MongoDbImporter(_Database, "system.x").GetError(), Is.Not.Null);
			Assert.That(new MongoDbImporter(_Database, "ok") { BatchSize = 0 }.GetError(), Is.Not.Null);
			Assert.That(new MongoDbImporter(_Database, "ok").GetError(), Is.Null);
		}
		finally { Directory.Delete(dir, true); }
	}


	/// <summary>Databases are dumped with collections, time series, views and indexes, plain and compressed, and restored into
	///          another database, also selected collections and with dropping first.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task DumpRestore()
	{
		MongoDbProvider p = await _OpenAsync();
		ISqlInterpreter ip = p.CreateInterpreter();
		await _CreateObjectsAsync(ip);
		await _ExecuteAsync(ip, "db.weather.insertOne({ ts: new Date(), station: 'A', t: 3 })");
		string dir = Directory.CreateTempSubdirectory("rqoon_mongo_").FullName;
		string target = _Database + "_r";
		var client = ((MongoDbConnection) p.Connection).Client;
		try
		{
			List<MongoDbDumpEntry> dumped = await new MongoDbDumper(_Database) { Gzip = true }.DumpAsync(p.Catalog, dir);
			Assert.That(dumped.Select(m => (m.Collection, m.Type)), Is.EquivalentTo(new[] { ("people", "collection"), ("adults", "view"), ("weather", "timeseries"),
																							 ("order items", "collection") }));
			Assert.That(dumped.Single(m => m.Collection == "people").Indexes, Is.EqualTo(2));
			Assert.That(File.Exists(Path.Combine(dir, _Database, "people.bson.gz")), Is.True);

			Assert.That(MongoDbDumper.FindDumpDirectory(dir, _Database), Is.EqualTo(Path.Combine(dir, _Database)));
			Assert.That(MongoDbDumper.FindDumpDirectory(dir, "other"), Is.EqualTo(Path.Combine(dir, _Database)));
			Assert.That(MongoDbDumper.FindDumpDirectory(Path.Combine(dir, "none"), _Database), Is.Null);
			Assert.That(MongoDbDumper.GetDumpCollections(dir, target), Is.EqualTo(new[] { "adults", "order items", "people", "weather" }));

			List<MongoDbDumpEntry> restored = await new MongoDbDumper(target).RestoreAsync(p.Catalog, dir);
			Assert.That(restored.Select(m => m.Collection), Is.EqualTo(new[] { "order items", "people", "weather", "adults" }));
			Assert.That(restored.Single(m => m.Collection == "people").Documents, Is.EqualTo(3L));
			Assert.That(await client.GetDatabase(target).GetCollection<BsonDocument>("adults").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty), Is.EqualTo(2L));
			Assert.That(await client.GetDatabase(target).GetCollection<BsonDocument>("weather").CountDocumentsAsync(FilterDefinition<BsonDocument>.Empty), Is.EqualTo(1L));
			List<BsonDocument> indexes = await (await client.GetDatabase(target).GetCollection<BsonDocument>("people").Indexes.ListAsync()).ToListAsync();
			Assert.That(indexes.Select(m => m["name"].AsString), Does.Contain("by_age"));

			restored = await new MongoDbDumper(target) { Collections = ["people"] }.RestoreAsync(p.Catalog, Path.Combine(dir, _Database));
			Assert.That(restored.Single().Failed, Is.EqualTo(3L));
			await client.GetDatabase(target).GetCollection<BsonDocument>("people").DeleteOneAsync(new BsonDocument("_id", 2));
			restored = await new MongoDbDumper(target) { Collections = ["people"], Drop = true }.RestoreAsync(p.Catalog, dir);
			Assert.That((restored.Single().Documents, restored.Single().Failed), Is.EqualTo((3L, 0L)));

			Directory.Delete(Path.Combine(dir, _Database), true);
			await new MongoDbDumper(_Database) { Collections = ["order items"] }.DumpAsync(p.Catalog, dir);
			Assert.That(MongoDbDumper.GetDumpCollections(dir, _Database), Is.EqualTo(new[] { "order items" }));
			Assert.That(File.Exists(Path.Combine(dir, _Database, "order items.bson")), Is.True);
			Assert.That(async () => await new MongoDbDumper(target).RestoreAsync(p.Catalog, Path.Combine(dir, "none")), Throws.InstanceOf<DirectoryNotFoundException>());
		}
		finally
		{
			Directory.Delete(dir, true);
			await client.DropDatabaseAsync(target);
		}
	}


	/// <summary>Files of GridFS buckets are uploaded with metadata, listed, filtered, downloaded, renamed and deleted.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task GridFS()
	{
		MongoDbProvider p = await _OpenAsync();
		await _CreateObjectsAsync(p.CreateInterpreter());
		string dir = Directory.CreateTempSubdirectory("rqoon_mongo_").FullName;
		try
		{
			string file = Path.Combine(dir, "Report.txt");
			byte[] data = new byte[300 * 1024];
			new Random(7).NextBytes(data);
			File.WriteAllBytes(file, data);

			Assert.That(await MongoDbGridFSBucket.GetBucketsAsync(p.Catalog, _Database), Is.Empty);
			MongoDbGridFSBucket fs = new(_Database);
			Assert.That(await fs.ListAsync(p.Catalog), Is.Empty);
			MongoDbGridFSFile up = await fs.UploadAsync(p.Catalog, file, null, "{ owner: 'ann', tags: ['a'] }");
			Assert.That((up.Filename, up.Length, up.Metadata!["owner"].AsString), Is.EqualTo(("Report.txt", (long) data.Length, "ann")));
			Assert.That(up.IdText, Does.StartWith("ObjectId("));
			Assert.That(up.MetadataText, Is.EqualTo("{ owner: \"ann\", tags: [\"a\"] }"));
			Assert.That(up.UploadDate, Is.Not.Null);
			await new MongoDbGridFSBucket(_Database, "images").UploadAsync(p.Catalog, file, "logo.png");
			await fs.UploadAsync(p.Catalog, file, "other.bin");

			Assert.That(await MongoDbGridFSBucket.GetBucketsAsync(p.Catalog, _Database), Is.EqualTo(new[] { "fs", "images" }));
			Assert.That((await fs.ListAsync(p.Catalog)).Select(m => m.Filename), Is.EqualTo(new[] { "Report.txt", "other.bin" }));
			Assert.That((await fs.ListAsync(p.Catalog, "REP")).Select(m => m.Filename), Is.EqualTo(new[] { "Report.txt" }));
			Assert.That((await fs.ListAsync(p.Catalog, null, 1)), Has.Count.EqualTo(1));

			string down = Path.Combine(dir, "down.bin");
			await fs.DownloadAsync(p.Catalog, up.Id, down);
			Assert.That(File.ReadAllBytes(down), Is.EqualTo(data));
			Assert.That(async () => await fs.DownloadAsync(p.Catalog, ObjectId.GenerateNewId(), Path.Combine(dir, "missing.bin")), Throws.Exception);
			Assert.That(File.Exists(Path.Combine(dir, "missing.bin")), Is.False);

			await fs.RenameAsync(p.Catalog, up.Id, " Final.txt ");
			Assert.That((await fs.ListAsync(p.Catalog)).Select(m => m.Filename), Is.EqualTo(new[] { "Final.txt", "other.bin" }));
			Assert.That(await fs.DeleteAsync(p.Catalog, (await fs.ListAsync(p.Catalog)).Select(m => m.Id)), Is.EqualTo(2));
			Assert.That(await fs.ListAsync(p.Catalog), Is.Empty);

			Assert.That((MongoDbGridFSBucket.GetBucket("fs.files"), MongoDbGridFSBucket.GetBucket("a.b.chunks"), MongoDbGridFSBucket.GetBucket("people")),
						Is.EqualTo(("fs", "a.b", (string?) null)));
			Assert.That(MongoDbGridFSBucket.GetBucketError(""), Is.Not.Null);
			Assert.That(MongoDbGridFSBucket.GetBucketError("a$"), Is.Not.Null);
			Assert.That(MongoDbGridFSBucket.GetBucketError("photos"), Is.Null);
			Assert.That(MongoDbGridFSBucket.GetMetadataError("[1]"), Is.Not.Null);
			Assert.That(async () => await fs.UploadAsync(p.Catalog, file, null, "x"), Throws.ArgumentException);
		}
		finally { Directory.Delete(dir, true); }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// sql                                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>SQL queries start with SELECT and end at a semicolon, an empty line or the end; JavaScript named select stays
	///          JavaScript.</summary>
	[Test]
	public void SqlSplit()
	{
		List<SqlStatement> s = _Split("db.a.find()\nSELECT name\n  FROM people\n WHERE age > 30\nORDER BY name; select * from people\n\n" +
									  "db.b.find()\nselect(1)\nselect = 2\nSELECT 'x;y' AS s FROM t\n/set x 1");
		Assert.That(s.Select(m => m.Text), Is.EqualTo(new[]
		{
			"db.a.find()", "SELECT name\n  FROM people\n WHERE age > 30\nORDER BY name", "select * from people", "db.b.find()", "select(1)", "select = 2",
			"SELECT 'x;y' AS s FROM t", "/set x 1"
		}));
		Assert.That((s[1].Kind, s[1].Verb), Is.EqualTo((SqlStatementKind.QUERY, "SELECT")));
		Assert.That(s[2].Kind, Is.EqualTo(SqlStatementKind.QUERY));
		Assert.That(s[4].Kind, Is.EqualTo(SqlStatementKind.OTHER));
	}


	/// <summary>SQL queries run only if the provider allows them.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task SqlDisabled()
	{
		MongoDbProvider p = await _OpenAsync();
		Assert.That(p.Sql, Is.False);
		SqlRun run = await _RunAsync(p.CreateInterpreter(), "SELECT * FROM people");
		Assert.That(run.Results.OfType<SqlError>().Single().Message, Does.Contain("SQL queries"));
	}


	/// <summary>SQL queries are translated, the translation is shown, results of find() can be edited and queries can be
	///          explained; errors of the translation are marked in the SQL text.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task SqlQueries()
	{
		MongoDbProvider p = await _OpenAsync();
		p.Sql = true;
		ISqlInterpreter ip = p.CreateInterpreter();
		await _CreateObjectsAsync(ip);

		SqlRun run = await _ExecuteAsync(ip, "SELECT name, age FROM people WHERE age > 30 ORDER BY name");
		Assert.That(_Messages(run), Does.Contain("MQL: db.people.find({ age: { $gt: 30 } }, { name: 1, age: 1, _id: 0 }).sort({ name: 1 })"));
		Assert.That(run.Tables.Single().Rows.Select(m => m[0]), Is.EqualTo(new[] { "Ann", "Cid" }));

		SqlEditTarget t = await _TargetAsync(p, ip, "SELECT * FROM people WHERE address.city = 'Wien'");
		Assert.That(t.IsEditable, Is.True, t.RestrictionText);
		Assert.That(t.Tables.Single().KeyColumns, Is.EqualTo(new[] { "_id" }));

		run = await _ExecuteAsync(ip, "SELECT address.city AS city, COUNT(*) AS n FROM people GROUP BY address.city ORDER BY n DESC, city");
		Assert.That(run.Tables.Single().Columns.Select(m => m.Name), Is.EqualTo(new[] { "city", "n" }));
		Assert.That(_Value(run, "n"), Is.EqualTo(1));
		Assert.That((await _TargetAsync(p, ip, "SELECT COUNT(*) FROM people")).IsEditable, Is.False);

		run = new("x");
		await run.CollectAsync(ip.ExecuteAsync("SELECT name FROM people WHERE name = 'Ann'", new SqlExecutionOptions() { Explain = true }));
		Assert.That(run.ErrorCount, Is.EqualTo(0), string.Join("\n", run.Results.OfType<SqlError>().Select(m => m.Message)));
		Assert.That(run.Results.OfType<SqlPlan>().Single().ToText(), Does.Contain("IXSCAN"));

		run = await _RunAsync(ip, "SELECT name FROM people\nFULL JOIN orders ON people._id = orders.person");
		SqlError e = run.Results.OfType<SqlError>().Single();
		Assert.That(e.Message, Does.Contain("FULL JOIN"));
		Assert.That(e.Statement!.Text[e.Position!.Value..], Does.StartWith("FULL JOIN"));

		await _ExecuteAsync(ip, "INSERT INTO orders (_id, person, total) VALUES (1, 1, 20), (2, 3, 50)");
		run = await _ExecuteAsync(ip, "SELECT p.name, o.total FROM people p\n  JOIN orders o ON o.person = p._id\n ORDER BY o.total DESC");
		Assert.That(run.Tables.Single().Columns.Select(m => m.Name), Is.EqualTo(new[] { "name", "total" }));
		Assert.That(run.Tables.Single().Rows.Select(m => m[0]), Is.EqualTo(new[] { "Cid", "Ann" }));
	}


	/// <summary>INSERT, UPDATE and DELETE in SQL are writes; JavaScript with delete and update stays JavaScript.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task SqlChanges()
	{
		List<SqlStatement> s = _Split("INSERT INTO people (_id, name)\nVALUES (9, 'Zoe')\nupdate people p set p.age = 1\n where _id = 9\nDELETE FROM people WHERE _id = 9\n\n" +
									  "delete x.y\nupdate(1)");
		Assert.That(s.Select(m => m.Text), Is.EqualTo(new[]
		{
			"INSERT INTO people (_id, name)\nVALUES (9, 'Zoe')", "update people p set p.age = 1\n where _id = 9", "DELETE FROM people WHERE _id = 9", "delete x.y", "update(1)"
		}));
		Assert.That(s.Take(3).Select(m => (m.Kind, m.Verb)), Is.EqualTo(new[] { (SqlStatementKind.DML, "INSERT"), (SqlStatementKind.DML, "UPDATE"), (SqlStatementKind.DML, "DELETE") }));
		Assert.That(s[3].Kind, Is.EqualTo(SqlStatementKind.OTHER));

		MongoDbProvider p = await _OpenAsync();
		p.Sql = true;
		ISqlInterpreter ip = p.CreateInterpreter();
		await _CreateObjectsAsync(ip);

		SqlRun run = await _ExecuteAsync(ip, "INSERT INTO people (_id, name, address.city) VALUES (9, 'Zoe', 'Linz');\n" +
											 "UPDATE people SET age = 20, tag = UPPER(name) WHERE _id = 9;\n" +
											 "UPDATE people SET age = age + 1 WHERE _id = 9;");
		Assert.That(_Messages(run), Does.Contain("MQL: db.people.insertOne({ _id: 9, name: \"Zoe\", address: { city: \"Linz\" } })"));
		Assert.That(_Messages(run), Does.Contain("MQL: db.people.updateMany({ _id: 9 }, { $inc: { age: 1 } })"));
		run = await _ExecuteAsync(ip, "SELECT name, age, tag, address.city FROM people WHERE _id = 9");
		Assert.That((_Value(run, "name"), _Value(run, "age"), _Value(run, "tag")), Is.EqualTo(("Zoe", 21, "ZOE")), "find() keeps the order of the document.");

		await _ExecuteAsync(ip, "DELETE FROM people WHERE _id = 9");
		Assert.That(_Value(await _ExecuteAsync(ip, "SELECT COUNT(*) AS n FROM people"), "n"), Is.EqualTo(3));
	}


	/// <summary>SQL statements are colored as SQL: keywords in any case, <c>--</c> comments and quoted names; JavaScript stays as
	///          it is, and after random changes the tokens of the document equal the tokens of the whole text.</summary>
	[Test]
	public void SqlHighlighting()
	{
		string text = "db.a.find({ from: 1 })\nselect name, \"order\", COUNT(*) -- it's\n  from people where x in (1)\n\nlet from = 2";
		List<(SqlTokenKind, string)> t = MongoDbLanguage.Instance.Tokenize(text).Where(m => m.Kind != SqlTokenKind.WHITESPACE)
																			   .Select(m => (m.Kind, m.GetText(text))).ToList();
		Assert.That(t, Does.Contain((SqlTokenKind.KEYWORD, "select")).And.Contain((SqlTokenKind.KEYWORD, "where")).And.Contain((SqlTokenKind.KEYWORD, "in")));
		Assert.That(t, Does.Contain((SqlTokenKind.IDENTIFIER, "name")).And.Contain((SqlTokenKind.QUOTED_IDENTIFIER, "\"order\""))
						   .And.Contain((SqlTokenKind.COMMENT, "-- it's")));
		Assert.That(t.Count(m => m == (SqlTokenKind.KEYWORD, "from")), Is.EqualTo(1), "from in the document and in JavaScript stays a name.");
		Assert.That(t, Does.Contain((SqlTokenKind.KEYWORD, "let")));
		Assert.That(MongoDbLanguage.Instance.Functions.Contains("COUNT") && MongoDbLanguage.Instance.Functions.Contains("UPPER"), Is.True);

		string[] fragments = ["SELECT ", "x", " FROM ", "people", "\n", "\n\n", ";", " WHERE ", "db.a.find()", "-- c", "'s'", "\"q\"", " JOIN ", "let ", "(", ")",
							  "UPDATE t SET ", "/*", "*/", "/r/", " / ", "`t`", "\n \n", "select"];
		string[] script = [.. fragments.Where(m => !(m.Contains("select", StringComparison.OrdinalIgnoreCase) || m.Contains("UPDATE"))), "{ a: ", "}", "x.y", "'"];
		foreach(string[] parts in new[] { fragments, script })
		{
			Random random = new(7);
			SqlDocument doc = new(MongoDbLanguage.Instance);
			string s = string.Empty;
			for(int i = 0; i < 3000; i++)
			{
				int pos = random.Next(s.Length + 1);
				if((random.Next(3) == 0) && (s.Length > 3)) { s = s.Remove(pos, Math.Min(random.Next(1, 6), s.Length - pos)); }
				else { s = s.Insert(pos, parts[random.Next(parts.Length)]); }
				if(s.Length > 300) { s = s[..150]; }

				doc.Update(s);
				Assert.That(doc.Tokens, Is.EqualTo(MongoDbLanguage.Instance.Tokenize(s).ToList()), $"Step {i}: {s}");
			}
		}
	}


	/// <summary>SQL statements are completed with collections after FROM and JOIN, fields of the collections and their aliases,
	///          SQL keywords and functions.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task SqlCompletion()
	{
		MongoDbProvider p = await _OpenAsync();
		await _CreateObjectsAsync(p.CreateInterpreter());
		SqlCatalogCache cache = new(p.Catalog);
		await cache.LoadAsync();

		SqlCompletionList list = (await _CompleteAsync("SELECT * FROM |", cache, ' '))!;
		Assert.That(list.Items.Select(m => m.Text), Does.Contain("people").And.Contain("order items").And.Not.Contain("SELECT"));
		Assert.That(list.Items.Single(m => m.Text == "order items").InsertText, Is.EqualTo("\"order items\""));
		Assert.That(await _TextsAsync("SELECT * FROM db.", cache, '.'), Does.Contain("people"));
		Assert.That(await _TextsAsync("SELECT * FROM " + _Database + ".", cache, '.'), Does.Contain("weather"));

		list = (await _CompleteAsync("SELECT | FROM people", cache))!;
		Assert.That(list.Items.Select(m => m.Text), Does.Contain("name").And.Contain("address.city").And.Contain("WHERE").And.Contain("COUNT"));
		Assert.That(list.Items.Single(m => m.Text == "address.city").InsertText, Is.EqualTo("address.city"));
		Assert.That(await _TextsAsync("SELECT p.| FROM people p", cache, '.'), Is.EquivalentTo(new[] { "_id", "name", "age", "address" }));
		Assert.That(await _TextsAsync("SELECT p.address.| FROM people AS p", cache, '.'), Is.EqualTo(new[] { "city", "zip" }));
		Assert.That(await _TextsAsync("select * from people where address.", cache, '.'), Is.EqualTo(new[] { "city", "zip" }));
		Assert.That(await _TextsAsync("SELECT * FROM adults a JOIN people p ON p.", cache, '.'), Does.Contain("age"));
		Assert.That(await _TextsAsync("SELECT * FROM adults a JOIN people p ON |", cache), Does.Contain("p").And.Contain("name"));
		Assert.That(await _TextsAsync("UPDATE people SET |", cache), Does.Contain("age"));
		Assert.That(await _TextsAsync("SELECT * FROM people -- x|", cache), Is.Empty);
		Assert.That(await _TextsAsync("SELECT * FROM people WHERE name = 'a|", cache), Is.Empty);
		Assert.That(await _TextsAsync("db.people.find({ ", cache), Does.Contain("$or"), "Shell statements are completed as before.");
	}
}
