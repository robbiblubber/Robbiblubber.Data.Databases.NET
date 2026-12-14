namespace Robbiblubber.Data.Databases.UnitTests;

using NSubstitute;

using Robbiblubber.Data.Databases.PlugIns;
using Robbiblubber.Spellbook;



/// <summary>This class tests how errors are assigned to plug-ins: <see cref="PlugInHost.FindEntry(Exception)"/> and
///          <see cref="PlugInHost.ReportError"/>.</summary>
[TestFixture]
[NonParallelizable]
public class PlugInErrorTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private constants                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>File name of the plug-in GUID Support.</summary>
	private const string _SAMPLE = "Robbiblubber.Data.Databases.PlugIns.GuidSupport.dll";



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private members                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Temporary directory.</summary>
	private string _Dir = string.Empty;

	/// <summary>Error log before the test.</summary>
	private IErrorLog? _Previous = null;

	/// <summary>Entries written to the error log.</summary>
	private readonly List<(Exception Exception, string? Context)> _Logged = [];



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// setup methods                                                                                                    //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates the temporary directory and installs the error log of the test.</summary>
	[SetUp]
	public void SetUpTest()
	{
		_Dir = Path.Combine(Path.GetTempPath(), "rqoon.tests." + Guid.NewGuid().ToString("N"));
		Directory.CreateDirectory(Path.Combine(_Dir, "plugins"));
		File.Copy(Path.Combine(AppContext.BaseDirectory, _SAMPLE), Path.Combine(_Dir, "plugins", _SAMPLE), true);

		_Logged.Clear();
		_Previous = ErrorLog.Current;
		ErrorLog.Current = new _TestErrorLog(_Logged);
	}


	/// <summary>Restores the error log and deletes the temporary directory.</summary>
	[TearDown]
	public void TearDownTest()
	{
		ErrorLog.Current = _Previous;
		try
		{
			Directory.Delete(_Dir, true);
		}
		catch(Exception) {}
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// private methods                                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a host and loads the sample plug-in with it.</summary>
	/// <param name="manager">Returns the plug-in list.</param>
	/// <returns>Returns the host.</returns>
	private PlugInHost _Load(out PlugInManager manager)
	{
		PlugInHost rval = new("test", new Version(1, 0), _Dir);
		manager = new(Path.Combine(_Dir, "config", "rqoon.plugins"), Path.Combine(_Dir, "plugins"));
		Assert.That(manager.Load(rval), Is.Empty);
		return rval;
	}


	/// <summary>Creates an exception with a stack trace in the test assembly.</summary>
	/// <param name="message">Message.</param>
	/// <returns>Returns the exception.</returns>
	private static Exception _Thrown(string message)
	{
		try
		{
			throw new InvalidOperationException(message);
		}
		catch(Exception ex) { return ex; }
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// tests                                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>An assembly of a loaded plug-in belongs to its entry; assemblies of the application belong to none.</summary>
	[Test]
	public void FindEntry_Assembly()
	{
		using PlugInHost host = _Load(out PlugInManager manager);
		using(manager)
		{
			PlugInEntry entry = manager.Entries[0];

			Assert.That(host.FindEntry(entry.PlugIns[0].GetType().Assembly), Is.SameAs(entry));
			Assert.That(entry.Contains(entry.PlugIns[0].GetType().Assembly), Is.True);
			Assert.That(host.FindEntry(typeof(PlugInHost).Assembly), Is.Null);
			Assert.That(host.FindEntry(GetType().Assembly), Is.Null);
			Assert.That(host.FindEntry((System.Reflection.Assembly?) null), Is.Null);
		}
	}


	/// <summary>An exception thrown in a plug-in is assigned to its entry, also as inner exception; an exception of the application
	///          is not.</summary>
	[Test]
	public void FindEntry_Exception()
	{
		using PlugInHost host = _Load(out PlugInManager manager);
		using(manager)
		{
			PlugInEntry entry = manager.Entries[0];

			Exception? inPlugIn = null;
			try
			{
				entry.PlugIns[0].Initialize(null!);
			}
			catch(Exception ex) { inPlugIn = ex; }
			if(inPlugIn is null) { Assert.Ignore("The sample plug-in accepts a NULL host."); }

			Assert.That(host.FindEntry(inPlugIn!), Is.SameAs(entry));
			Assert.That(host.FindEntry(new InvalidOperationException("outer", inPlugIn)), Is.SameAs(entry));
			Assert.That(host.FindEntry(new AggregateException(_Thrown("other"), inPlugIn!)), Is.SameAs(entry));
			Assert.That(host.FindEntry(_Thrown("application")), Is.Null);
		}
	}


	/// <summary>ReportError writes the error to the log with the name of the plug-in, adds a warning to the entry and raises
	///          Error.</summary>
	[Test]
	public void ReportError_LogsWarnsAndRaises()
	{
		using PlugInHost host = _Load(out PlugInManager manager);
		using(manager)
		{
			PlugInEntry entry = manager.Entries[0];
			List<PlugInErrorEventArgs> raised = [];
			host.Error += (s, e) => raised.Add(e);

			host.ReportError(_Thrown("boom"), "TestEvent", entry);

			Assert.That(raised, Has.Count.EqualTo(1));
			Assert.That(raised[0].Entry, Is.SameAs(entry));
			Assert.That(raised[0].Context, Is.EqualTo("TestEvent"));
			Assert.That(entry.Warnings, Has.Some.Contains("boom"));
			Assert.That(_Logged, Has.Some.Matches<(Exception Exception, string? Context)>(m => (m.Context ?? string.Empty).Contains(entry.Name) && (m.Exception.Message == "boom")));
		}
	}


	/// <summary>A WindowOpened handler that throws does not stop the other handlers; the error is reported without a plug-in, because
	///          the handler belongs to the application.</summary>
	[Test]
	public void WindowOpened_HandlerThrows_Reported()
	{
		using PlugInHost host = new("test", new Version(1, 0), _Dir);
		List<PlugInErrorEventArgs> raised = [];
		int called = 0;
		host.Error += (s, e) => raised.Add(e);
		host.WindowOpened += (s, e) => throw new InvalidOperationException("handler failed");
		host.WindowOpened += (s, e) => called++;

		Assert.DoesNotThrow(() => host.OnWindowOpened(Substitute.For<IPlugInWindow>()));
		Assert.That(called, Is.EqualTo(1));
		Assert.That(raised, Has.Count.EqualTo(1));
		Assert.That(raised[0].Entry, Is.Null);
		Assert.That(raised[0].Context, Is.EqualTo(nameof(PlugInHost.WindowOpened)));
		Assert.That(_Logged, Has.Count.EqualTo(1));
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [class] _TestErrorLog                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>This class implements an error log that keeps the entries in a list.</summary>
	/// <param name="target">List.</param>
	private sealed class _TestErrorLog(List<(Exception Exception, string? Context)> target): IErrorLog
	{
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		// [interface] IErrorLog                                                                                        //
		//////////////////////////////////////////////////////////////////////////////////////////////////////////////////
		/// <inheritdoc/>
		public void Write(Exception exception, string? context = null)
		{
			lock(target) { target.Add((exception, context)); }
		}
	}
}
