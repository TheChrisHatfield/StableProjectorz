using System.IO;
using NUnit.Framework;

public sealed class ArtIconGuidIndexContractTests {

	[Test]
	public void IconGroups_DoNotIndexPastTheGuidList() {
		string group = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Icons", "IconUI", "ArtIconsGroup.cs"));
		Assert.That(group, Does.Contain("squareIX < ordered.Count"));
		Assert.That(group, Does.Contain("i < skip_these_icons.Count"));
		Assert.That(group, Does.Not.Contain("textureGuidsOrdered[squareIX]"));

		string icon = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Icons", "IconUI", "IconUI.cs"));
		Assert.That(icon, Does.Contain("if (newGuids == null) newGuids = System.Array.Empty<Guid>()"));

		string art3d = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "3D Generate", "Art3D_IconsUI_List.cs"));
		Assert.That(art3d, Does.Not.Contain("textureGuidsOrdered[0]"));
		Assert.That(art3d, Does.Contain("Mathf.Abs(pcnt) > 0.0001f"));
	}
}
