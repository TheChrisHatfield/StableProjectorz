using System.IO;
using NUnit.Framework;

/// <summary>3D image mirror allocated a render texture from a zero-size slot.</summary>
public sealed class HuntLoop568ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Mirror_RejectsEmptySlotTexture() {
		string multi = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_Multi_ImageInput_UI.cs");
		string single = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_InputPanelBuilder_UI", "Gen3D_Single_ImageInput_UI.cs");
		Assert.That(multi, Does.Contain("slot.visibleTexture_ref.width < 1 || slot.visibleTexture_ref.height < 1"));
		Assert.That(single, Does.Contain("slot.visibleTexture_ref.width < 1 || slot.visibleTexture_ref.height < 1"));
	}
}
