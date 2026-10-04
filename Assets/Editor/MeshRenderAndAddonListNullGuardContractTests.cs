using System.IO;
using NUnit.Framework;

public sealed class MeshRenderAndAddonListNullGuardContractTests {

	[Test]
	public void MeshRender_SkipsMissingIconsAccumulationAndSeamSource() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Render", "Objects_Renderer_MGR.cs"));
		Assert.That(src, Does.Contain("if (icons == null){ return; }"));
		Assert.That(src, Does.Contain("if (guidsOrdered_ref == null){ return; }"));
		Assert.That(src, Does.Contain("if (icon._myIconGroup != null)"));
		Assert.That(src, Does.Contain("if (genMasks == null || texRef == null || blit_mat == null) return"));
		Assert.That(src, Does.Contain("_finalMat_Helper?.ShowFinalMat_on_ALL"));
		Assert.That(src, Does.Contain("if (chunksCpy == null || chunksCpy.texArray == null)"));
	}

	[Test]
	public void GetAddons_NeverReturnsNull() {
		string src = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "Addon_MGR.cs"));
		Assert.That(src, Does.Contain("return _registeredAddons ?? EmptyAddons;"));
	}
}
