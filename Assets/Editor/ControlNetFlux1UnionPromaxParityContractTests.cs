using NUnit.Framework;
using spz;

/// <summary>SDXL union_promax must not classify as FLUX.1 Union-Pro (substring union_pro).</summary>
public sealed class ControlNetFlux1UnionPromaxParityContractTests {
	[Test]
	public void SdxlUnionPromax_IsNotFlux1Union(){
		const string sdxl = "controlnet_sdxl_union_promax";
		Assert.That(ControlNetUnit_Dropdowns.ControlNetModelLooksFlux1Union(sdxl), Is.False);
		Assert.That(ControlNetForgeWire.ControlNetModelLooksSdxlUnion(sdxl), Is.True);
	}

	[Test]
	public void Flux1UnionPro_StillDetected(){
		Assert.That(ControlNetUnit_Dropdowns.ControlNetModelLooksFlux1Union(
			"FLUX.1-dev-ControlNet-Union-Pro.safetensors"), Is.True);
		Assert.That(ControlNetForgeWire.ControlNetModelLooksFluxDedicated(
			"FLUX.1-Redux-dev.safetensors"), Is.False);
	}
}
