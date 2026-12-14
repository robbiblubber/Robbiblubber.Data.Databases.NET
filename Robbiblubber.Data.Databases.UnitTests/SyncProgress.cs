namespace Robbiblubber.Data.Databases.UnitTests;



/// <summary>This class reports progress synchronously, so tests see each report at once.</summary>
/// <typeparam name="T">Type of the progress value.</typeparam>
/// <param name="report">Report action.</param>
public sealed class SyncProgress<T>(Action<T> report): IProgress<T>
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] IProgress<T>                                                                                         //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public void Report(T value)
	{
		report(value);
	}
}
