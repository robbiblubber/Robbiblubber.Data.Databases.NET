namespace Robbiblubber.Data.Databases.UnitTests;

using System.Reflection;



/// <summary>This class tests <see cref="DbErrors"/>.</summary>
[TestFixture]
public class DbErrorsTests
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public methods                                                                                                   //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests that a plain message is returned as it is.</summary>
	[Test]
	public void GetMessage_Plain()
	{
		Assert.That(DbErrors.GetMessage(new InvalidOperationException("Access denied.", new IOException("Inner."))), Is.EqualTo("Access denied."));
	}


	/// <summary>Tests that the cause of a type initializer error is added.</summary>
	[Test]
	public void GetMessage_TypeInitializer()
	{
		FileNotFoundException cause = new("Could not load file or assembly 'Microsoft.Extensions.Logging.Abstractions'.");
		TypeInitializationException ex = new("MySqlConnector.Core.ServerSession", cause);

		Assert.That(DbErrors.GetMessage(ex), Is.EqualTo(ex.Message + "\n" + cause.Message));
		Assert.That(DbErrors.GetMessage(ex, " "), Is.EqualTo(ex.Message + " " + cause.Message));
	}


	/// <summary>Tests that wrappers are left out.</summary>
	[Test]
	public void GetMessage_Wrappers()
	{
		TypeInitializationException init = new("X", new MissingMethodException("Method not found."));
		AggregateException ex = new(new TargetInvocationException(init));

		Assert.That(DbErrors.GetMessage(ex), Is.EqualTo(init.Message + "\nMethod not found."));
	}


	/// <summary>Tests that an aggregate exception with several inner exceptions keeps its message.</summary>
	[Test]
	public void GetMessage_SeveralErrors()
	{
		AggregateException ex = new("Several errors.", new IOException("A."), new IOException("B."));

		Assert.That(DbErrors.GetMessage(ex), Does.StartWith("Several errors."));
	}


	/// <summary>Tests that the first loader exception of a type load error is used.</summary>
	[Test]
	public void GetMessage_ReflectionTypeLoad()
	{
		ReflectionTypeLoadException ex = new([null], [null, new FileLoadException("Version mismatch.")]);

		Assert.That(DbErrors.GetMessage(ex), Is.EqualTo("Version mismatch."));
	}
}
