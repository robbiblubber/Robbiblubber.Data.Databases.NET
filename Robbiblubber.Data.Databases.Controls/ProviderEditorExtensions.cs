namespace Robbiblubber.Data.Databases.Controls;

using System.Runtime.Versioning;



/// <summary>This class provides extension methods for provider editors.</summary>
[SupportedOSPlatform("windows")]
public static class ProviderEditorExtensions
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public static methods                                                                                            //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Tests the input of an editor by opening a connection with a copy of a provider.</summary>
	/// <param name="editor">Editor.</param>
	/// <param name="provider">Provider that is edited; it is not changed.</param>
	/// <param name="cancellationToken">Cancellation token.</param>
	/// <returns>Returns a task that completes when the connection has been opened and closed.</returns>
	/// <remarks>The copy resolves relative paths against the connection file of the provider. Exceptions of the connection are
	///          passed on.</remarks>
	public static async Task TestAsync(this IProviderEditor editor, IDbProvider provider, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(editor);
		ArgumentNullException.ThrowIfNull(provider);

		IDbProvider test = provider.Clone();
		try
		{
			editor.SaveTo(test);
			await test.TestAsync(cancellationToken).ConfigureAwait(false);
		}
		finally
		{
			await test.DisposeAsync().ConfigureAwait(false);
		}
	}
}
