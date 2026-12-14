namespace Robbiblubber.Data.Databases.H2;



/// <summary>This class recognizes H2 databases on connections of generic providers, such as JDBC or robbiblubber.org
///          Remote.</summary>
/// <remarks>A database is checked if the driver reports H2 as DBMS; it is confirmed with <c>H2VERSION()</c>. Only H2 2.x is
///          recognized, because the catalog of H2 1.x differs; such a connection works with the generic catalog.</remarks>
[DbRecognizer]
public sealed class H2Recognizer: IDbRecognizer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets if an H2 version is supported.</summary>
	/// <param name="version">Result of <c>H2VERSION()</c>, for example <c>2.3.232</c>.</param>
	/// <returns>Returns TRUE for version 2 or later, FALSE for older versions or if the version cannot be read.</returns>
	public static bool IsSupported(string? version)
	{
		return (H2Provider._GetMajorVersion(version) >= 2);
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbRecognizer                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public string ProviderKey
	{
		get { return H2ProviderDescriptor.KEY; }
	}


	/// <inheritdoc/>
	public async Task<DbRecognition?> RecognizeAsync(DbRecognitionContext context, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);

		if((!string.Equals((context.DbmsName ?? string.Empty).Trim(), "H2", StringComparison.OrdinalIgnoreCase)) &&
		   (!string.Equals(context.DriverName, H2ProviderDescriptor.KEY, StringComparison.OrdinalIgnoreCase)))
		{
			return null;
		}

		string? version = await context.QueryAsync("SELECT H2VERSION()", cancellationToken).ConfigureAwait(false);
		return (IsSupported(version) ? new DbRecognition(ProviderKey, 95, "H2 " + version!.Trim()) : null);
	}
}
