namespace Robbiblubber.Data.Databases.Client;

using System.Runtime.Versioning;

using Robbiblubber.Localization;
using Robbiblubber.Spellbook;



/// <summary>This class implements the About window.</summary>
/// <remarks>The window has no visible button: the Close button lies outside the window and only serves Enter and Escape.</remarks>
[SupportedOSPlatform("windows")]
internal sealed partial class _AboutWindow: Form
{
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	// constructors                                                                                                     //
	//////////////////////////////////////////////////////////////////////////////////////////////////////////////////////
	/// <summary>Creates a new instance of this class.</summary>
	public _AboutWindow()
	{
		InitializeComponent();
		Icon = _Program._Icon;
		_Layout.ConfigFile = _Settings._LayoutFileName;

		Text = "rqoon:about.title".LookUp("About rqoon");
		_LabelVersion.Text = "rqoon:about.version".LookUp("Version $VERSION", ("VERSION", VersionOp.ApplicationVersion.ToVersionString()));
		_ButtonClose.Text = "rqoon:dialog.close".LookUp("Close");
	}
}
