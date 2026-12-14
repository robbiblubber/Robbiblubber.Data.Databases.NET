namespace Robbiblubber.Data.Databases.MySqlBase;



/// <summary>This class provides a base implementation for the recognizers of the MySQL family.</summary>
/// <remarks>A database is checked if the driver reports MySQL or MariaDB as DBMS; the MySQL drivers report MySQL for MariaDB too.
///          The product is told apart by <c>VERSION()</c> and <c>@@version_comment</c>, as with
///          <see cref="MySqlBaseServerFeatures.Parse"/>.</remarks>
public abstract class MySqlBaseRecognizer: IDbRecognizer
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// protected properties                                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the product the recognizer recognizes.</summary>
	protected abstract MySqlBaseFlavor _Flavor { get; }



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IDbRecognizer                                                                                        //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public abstract string ProviderKey { get; }


	/// <inheritdoc/>
	public async Task<DbRecognition?> RecognizeAsync(DbRecognitionContext context, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);

		string dbms = (context.DbmsName ?? string.Empty);
		if(!(dbms.Contains("MySQL", StringComparison.OrdinalIgnoreCase) || dbms.Contains("MariaDB", StringComparison.OrdinalIgnoreCase))) { return null; }

		string? version = await context.QueryAsync("SELECT VERSION()", cancellationToken).ConfigureAwait(false);
		if(version is null) { return null; }

		string? comment = await context.QueryAsync("SELECT @@version_comment", cancellationToken).ConfigureAwait(false);
		MySqlBaseServerFeatures f = MySqlBaseServerFeatures.Parse(version, comment);

		return ((f.Flavor == _Flavor) ? new DbRecognition(ProviderKey, 90, f.ToString()) : null);
	}
}
