using System.IO;
using NUnit.Framework;

public sealed class IconGroupMissingContractTests {

	[Test]
	public void IconActions_SkipAMissingGroup() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs"));
		Assert.That(src, Does.Contain("_myIconGroup != null && this == _myIconGroup.chosenIcon"));
		Assert.That(src, Does.Contain("if (_myOwnerList == null) return;"));
		Assert.That(src, Does.Contain("if (_myIconGroup == null || _hideSolo_buttons == null) return;"));
	}
}
