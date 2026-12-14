namespace Robbiblubber.Data.Databases;



/// <summary>This class implements an attribute that marks a provider setting that contains a secret, for example a password.</summary>
/// <remarks>Secrets are only saved if <see cref="IDbProvider.SaveSecrets"/> is set. Whether the connection file is encrypted is up to
///          the <see cref="ConnectionFile"/>; the provider does not encrypt single values.</remarks>
[AttributeUsage(AttributeTargets.Property, AllowMultiple = false, Inherited = true)]
public sealed class DbSecretAttribute: Attribute
{}
