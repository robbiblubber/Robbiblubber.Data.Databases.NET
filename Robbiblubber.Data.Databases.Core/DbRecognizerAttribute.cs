namespace Robbiblubber.Data.Databases;



/// <summary>This class implements an attribute that marks a recognizer for <see cref="DbRecognizers.Discover(IEnumerable{Type})"/>.</summary>
/// <remarks>Only classes with this attribute are registered by discovery. They implement <see cref="IDbRecognizer"/> and have a
///          public parameterless constructor.</remarks>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
public sealed class DbRecognizerAttribute: Attribute
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////

	/// <summary>Creates a new instance of this class.</summary>
	public DbRecognizerAttribute(): base()
	{}
}
