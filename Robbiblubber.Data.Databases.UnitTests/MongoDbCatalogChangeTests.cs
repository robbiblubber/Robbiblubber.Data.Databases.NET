namespace Robbiblubber.Data.Databases.UnitTests;

using MongoDB.Driver;

using Robbiblubber.Data.Databases.MongoDb;
using Robbiblubber.Data.MongoDb;



/// <summary>This class tests that writes which create a MongoDB database or collection implicitly change the catalog
///          (<see cref="SqlExecutedEventArgs.ChangesCatalog"/>), so that rqoon refreshes the explorer.</summary>
/// <remarks>The tests of the interpreter run only if the environment variable <c>RQOON_TEST_MONGODB</c> holds a connection string
///          (see <see cref="MongoDbTests"/>); each of them works in two databases of its own, which are dropped afterwards. The tests
///          of the analysis of the text need no server.</remarks>
[TestFixture]
[NonParallelizable]
public class MongoDbCatalogChangeTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Name of the environment variable with the connection string of the test server.</summary>
	private const string _ENVIRONMENT_VARIABLE = "RQOON_TEST_MONGODB";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Provider, NULL before it is opened.</summary>
	private MongoDbProvider? _Provider = null;

	/// <summary>Interpreter of the provider.</summary>
	private ISqlInterpreter _Interpreter = null!;

	/// <summary>Database the provider is opened with.</summary>
	private string _First = string.Empty;

	/// <summary>Second database of the test.</summary>
	private string _Second = string.Empty;

	/// <summary>Events of the executed statements.</summary>
	private readonly List<SqlExecutedEventArgs> _Executed = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Registers the provider.</summary>
	[OneTimeSetUp]
	public void Setup()
	{
		if(DbProviders.Find(typeof(MongoDbProvider)) is null) { DbProviders.Register(new MongoDbProviderDescriptor()); }
	}


	/// <summary>Drops the databases of the test and closes the provider.</summary>
	/// <returns>Returns a task.</returns>
	[TearDown]
	public async Task TearDownTest()
	{
		_Executed.Clear();
		if(_Provider is null) { return; }

		try
		{
			if(_Provider.State == DbProviderState.OPEN)
			{
				if(_Provider.Transaction is not null) { await _Provider.RollbackAsync(); }
				MongoDbConnection cn = (MongoDbConnection) _Provider.Connection;
				await cn.Client.DropDatabaseAsync(_First);
				await cn.Client.DropDatabaseAsync(_Second);
			}
		}
		finally
		{
			await _Provider.DisposeAsync();
			_Provider = null;
		}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private static methods                                                                                           //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the collections into which a statement writes in a way that creates them, as text.</summary>
	/// <param name="text">Statement.</param>
	/// <returns>Returns the collections as <c>database.collection</c>, followed by <c>?</c> if the statement also writes into
	///          collections that cannot be determined.</returns>
	private static string[] _Targets(string text)
	{
		(IReadOnlyList<(string Database, string Collection)> targets, bool unknown) = _MongoDbWriteTargets.Get(text, "cur");
		return targets.Select(m => m.Database + "." + m.Collection).Concat(unknown ? ["?"] : []).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Opens a provider for the test server in the first database, or ignores the test if no server is configured; the
	///          first database gets the collection <c>existing</c>.</summary>
	/// <returns>Returns a task.</returns>
	private async Task _OpenAsync()
	{
		string? cs = Environment.GetEnvironmentVariable(_ENVIRONMENT_VARIABLE);
		if(string.IsNullOrWhiteSpace(cs)) { Assert.Ignore("Set " + _ENVIRONMENT_VARIABLE + " to the connection string of a test server."); }

		string id = Guid.NewGuid().ToString("N")[..8];
		_First = ("rqoon_test_" + id + "_a");
		_Second = ("rqoon_test_" + id + "_b");

		_Provider = new() { EnhancedConnectionString = "Uri=" + cs + ";Database=" + _First };
		await _Provider.OpenAsync();
		await ((MongoDbConnection) _Provider.Connection).Client.GetDatabase(_First).CreateCollectionAsync("existing");

		_Interpreter = _Provider.CreateInterpreter();
		_Interpreter.Executed += (_, e) => _Executed.Add(e);
	}


	/// <summary>Executes a script, fails on errors and returns if its statements have changed the catalog.</summary>
	/// <param name="script">Script.</param>
	/// <returns>Returns <see cref="SqlExecutedEventArgs.ChangesCatalog"/> of each statement.</returns>
	private async Task<bool[]> _RunAsync(string script)
	{
		_Executed.Clear();
		SqlRun run = new(script);
		await run.CollectAsync(_Interpreter.ExecuteAsync(script));

		Assert.That(run.Results.OfType<SqlError>().Select(m => m.Message), Is.Empty);
		Assert.That(run.Results.OfType<SqlStatementFinished>().Select(m => m.ChangesCatalog), Is.EqualTo(_Executed.Select(m => m.ChangesCatalog)));
		return _Executed.Select(m => m.ChangesCatalog).ToArray();
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// test methods                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the collections read from the text of inserts.</summary>
	[Test]
	public void Targets_Inserts()
	{
		Assert.That(_Targets("db.people.insertOne({ x: 1 })"), Is.EqualTo(new[] { "cur.people" }));
		Assert.That(_Targets("db.getSiblingDB(\"b\").t.insertOne({ x: 1 })"), Is.EqualTo(new[] { "b.t" }));
		Assert.That(_Targets("db.getSiblingDB('b').getCollection('a.b').insertMany([{}, {}])"), Is.EqualTo(new[] { "b.a.b" }));
		Assert.That(_Targets("db[\"a.b\"].insert({})"), Is.EqualTo(new[] { "cur.a.b" }));
		Assert.That(_Targets("db.log.events.insertOne({})"), Is.EqualTo(new[] { "cur.log.events" }));
		Assert.That(_Targets("for(let i = 0; i < 3; i++) { db.t.insertOne({ i }); db.u.insertOne({ i }); db.t.insertOne({ i }) }"),
					Is.EqualTo(new[] { "cur.t", "cur.u" }));
	}


	/// <summary>Tests that updates create collections only with <c>upsert</c>, and bulk writes only with inserts or upserts.</summary>
	[Test]
	public void Targets_Upserts()
	{
		Assert.That(_Targets("db.t.updateOne({ _id: 1 }, { $set: { x: 1 } })"), Is.Empty);
		Assert.That(_Targets("db.t.updateOne({ _id: 1 }, { $set: { x: 1 } }, { upsert: true })"), Is.EqualTo(new[] { "cur.t" }));
		Assert.That(_Targets("db.t.replaceOne({ _id: 1 }, { x: 1 }, { 'upsert': true })"), Is.EqualTo(new[] { "cur.t" }));
		Assert.That(_Targets("db.t.findOneAndUpdate({ _id: 1 }, { $set: { x: 1 } }, { upsert: true })"), Is.EqualTo(new[] { "cur.t" }));
		Assert.That(_Targets("db.t.bulkWrite([{ deleteOne: { filter: { _id: 1 } } }])"), Is.Empty);
		Assert.That(_Targets("db.t.bulkWrite([{ insertOne: { document: { _id: 1 } } }])"), Is.EqualTo(new[] { "cur.t" }));
	}


	/// <summary>Tests statements that create nothing, and writes on expressions that are no collection of <c>db</c>.</summary>
	[Test]
	public void Targets_NoneOrUnknown()
	{
		Assert.That(_Targets("db.t.find({ x: 1 })"), Is.Empty);
		Assert.That(_Targets("db.t.deleteMany({})"), Is.Empty);
		Assert.That(_Targets("show dbs"), Is.Empty);
		Assert.That(_Targets("c.insertOne({ x: 1 })"), Is.EqualTo(new[] { "?" }));
		Assert.That(_Targets("session.getDatabase('b').t.insertOne({})"), Is.EqualTo(new[] { "?" }));
		Assert.That(_Targets("db.t.insertOne({}); c.insertOne({})"), Is.EqualTo(new[] { "cur.t", "?" }));
	}


	/// <summary>Tests that an insert into a new collection and a new database changes the catalog, and a further insert does not.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Insert_NewCollectionAndDatabase()
	{
		await _OpenAsync();

		Assert.That(await _RunAsync("db.existing.insertOne({ x: 1 })"), Is.EqualTo(new[] { false }));
		Assert.That(await _RunAsync("db.t.insertOne({ x: 1 })\ndb.t.insertOne({ x: 2 })"), Is.EqualTo(new[] { true, false }));
		Assert.That(await _RunAsync("db.t.insertOne({ x: 3 })"), Is.EqualTo(new[] { false }));
		Assert.That(await _RunAsync("db.getSiblingDB(\"" + _Second + "\").t.insertOne({ x: 1 })"), Is.EqualTo(new[] { true }));
		Assert.That(await _RunAsync("db.t.find()\ndb.t.deleteMany({})"), Is.EqualTo(new[] { false, false }));
	}


	/// <summary>Tests updates with and without <c>upsert</c> on a collection that does not exist.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Update_Upsert()
	{
		await _OpenAsync();

		Assert.That(await _RunAsync("db.u.updateOne({ _id: 1 }, { $set: { x: 1 } })"), Is.EqualTo(new[] { false }));
		Assert.That(await _RunAsync("db.u.updateOne({ _id: 1 }, { $set: { x: 1 } }, { upsert: true })"), Is.EqualTo(new[] { true }));
		Assert.That(await _RunAsync("db.u.updateOne({ _id: 2 }, { $set: { x: 1 } }, { upsert: true })"), Is.EqualTo(new[] { false }));
	}


	/// <summary>Tests that DDL still changes the catalog, and that a collection dropped by another connection is checked again in
	///          the next script.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Ddl_AndDroppedCollection()
	{
		await _OpenAsync();

		Assert.That(await _RunAsync("db.createCollection(\"c\")"), Is.EqualTo(new[] { true }));
		Assert.That(await _RunAsync("db.t.insertOne({ x: 1 })"), Is.EqualTo(new[] { true }));

		await ((MongoDbConnection) _Provider!.Connection).Client.GetDatabase(_First).DropCollectionAsync("t");
		Assert.That(await _RunAsync("db.t.insertOne({ x: 1 })"), Is.EqualTo(new[] { true }));
	}


	/// <summary>Tests that a failed insert does not change the catalog.</summary>
	/// <returns>Returns a task.</returns>
	[Test]
	public async Task Insert_Failed()
	{
		await _OpenAsync();

		SqlRun run = new(string.Empty);
		await run.CollectAsync(_Interpreter.ExecuteAsync("db.getSiblingDB(\"bad name\").t.insertOne({ x: 1 })"));

		Assert.That(run.ErrorCount, Is.EqualTo(1));
		Assert.That(_Executed.Select(m => m.ChangesCatalog), Is.EqualTo(new[] { false }));
		Assert.That(run.Results.OfType<SqlStatementFinished>().Single().ChangesCatalog, Is.False);
	}
}
