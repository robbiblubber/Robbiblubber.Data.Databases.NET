namespace Robbiblubber.Data.Databases.UnitTests;

using Robbiblubber.Data.SharepointTables;



/// <summary>This class provides fixed tokens for tests.</summary>
internal sealed class TestTokenProvider: ISharepointTokenProvider
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// internal properties                                                                                              //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the number of token requests.</summary>
	internal int Calls
	{
		get; private set;
	}


	/// <summary>Gets the interactive flag of the last request.</summary>
	internal bool? LastInteractive
	{
		get; private set;
	}


	/// <summary>Gets the scopes of the last request.</summary>
	internal IReadOnlyList<string>? LastScopes
	{
		get; private set;
	}


	/// <summary>Gets the number of sign-outs.</summary>
	internal int SignOuts
	{
		get; private set;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// [interface] ISharepointTokenProvider                                                                             //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <inheritdoc/>
	public ValueTask<string> GetTokenAsync(IReadOnlyList<string> scopes, bool interactive, CancellationToken cancellationToken = default)
	{
		Calls++;
		LastInteractive = interactive;
		LastScopes = scopes;
		return ValueTask.FromResult("token-" + Calls);
	}


	/// <inheritdoc/>
	public ValueTask SignOutAsync(CancellationToken cancellationToken = default)
	{
		SignOuts++;
		return ValueTask.CompletedTask;
	}
}
