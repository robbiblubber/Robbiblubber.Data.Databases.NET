namespace Robbiblubber.Data.Databases.Controls;

using System.ComponentModel;



/// <summary>This class provides the arguments for the <see cref="ConnectionTreeView.ItemRemoving"/> event.</summary>
/// <remarks>Handlers can close open connections or cancel the action, for example when a connection has uncommitted changes.</remarks>
public sealed class ConnectionTreeRemovingEventArgs: CancelEventArgs
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	/// <param name="item">Item: a <see cref="ConnectionFile"/>, a <see cref="ConnectionFolder"/> or an <see cref="IDbProvider"/>.</param>
	/// <param name="reason">Reason.</param>
	/// <param name="providers">Providers that are affected.</param>
	public ConnectionTreeRemovingEventArgs(object item, ConnectionTreeRemoveReason reason, IReadOnlyList<IDbProvider> providers)
	{
		ArgumentNullException.ThrowIfNull(item);
		ArgumentNullException.ThrowIfNull(providers);

		Item = item;
		Reason = reason;
		Providers = providers;
	}



	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// public properties                                                                                                //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Gets the item: a <see cref="ConnectionFile"/>, a <see cref="ConnectionFolder"/> or an <see cref="IDbProvider"/>.</summary>
	public object Item
	{
		get;
	}


	/// <summary>Gets the reason.</summary>
	public ConnectionTreeRemoveReason Reason
	{
		get;
	}


	/// <summary>Gets the providers that are affected: the provider, the providers of the folder or of the file; empty for a locked
	///          file.</summary>
	public IReadOnlyList<IDbProvider> Providers
	{
		get;
	}
}
