using System.IO;
using NUnit.Framework;

public sealed class HuntLoop515ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Loop515_NullSafeCall() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_GenRequests_Helper.cs");
		Assert.That(src, Does.Contain("Art2D_IconsUI_List.instance?.disable_IsSolo_inAllGroups( anotherGroupRemains_asSolo: false, sendEventsToIcons: true );"));
	}
}
