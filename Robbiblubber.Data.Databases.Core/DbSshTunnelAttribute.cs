namespace Robbiblubber.Data.Databases;



/// <summary>This class implements an attribute that marks a provider type that can open its connections through an SSH tunnel.</summary>
/// <remarks>The provider implements <see cref="DbProviderBase._GetEndpoint"/> and <see cref="DbProviderBase._SetEndpoint"/>. Only
///          provider types with the attribute have the SSH settings (<see cref="DbProviderDescriptor.Settings"/>); the attribute is
///          inherited.</remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = true)]
public sealed class DbSshTunnelAttribute: Attribute
{}
