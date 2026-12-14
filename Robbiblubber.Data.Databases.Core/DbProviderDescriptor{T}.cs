namespace Robbiblubber.Data.Databases;

using System.Reflection;
using System.Runtime.ExceptionServices;



/// <summary>This class implements a descriptor for a provider type with a public parameterless constructor.</summary>
/// <typeparam name="T">Provider type.</typeparam>
/// <example><code>
/// [DbProvider("postgresql", "PostgreSQL")]
/// public sealed class PostgreSqlProviderDescriptor: DbProviderDescriptor&lt;PostgreSqlProvider&gt;
/// { ... }
/// </code></example>
public abstract class DbProviderDescriptor<T>: DbProviderDescriptor where T: IDbProvider, new()
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	protected DbProviderDescriptor(): base()
	{}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [override] DbProviderDescriptor                                                                                  //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public override Type ProviderType
	{
		get { return typeof(T); }
	}


	/// <inheritdoc/>
	/// <remarks>An exception of the constructor of the provider is thrown as it is, not wrapped in a
	///          <see cref="TargetInvocationException"/>, so that its message tells what has failed, for example a missing
	///          assembly.</remarks>
	public override IDbProvider Create()
	{
		try
		{
			return new T();
		}
		catch(TargetInvocationException ex) when (ex.InnerException is not null)
		{
			ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
			throw;
		}
	}
}
