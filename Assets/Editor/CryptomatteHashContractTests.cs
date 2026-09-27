using System.IO;
using NUnit.Framework;
using spz;

/// <summary>
/// Psyop cryptomatte ids against face_cu_0001.exr and the object-layer header key.
/// Spec: docs/specs/spz-cryptomatte/spec.md
/// </summary>
public sealed class CryptomatteHashContractTests {

	[Test]
	public void EyeR_MatchesGoldenExrId() {
		Assert.That(CryptomatteHash.IdToHex(CryptomatteHash.Mm3HashFloatBits("EYE_R")), Is.EqualTo("f8dd0af3"));
	}

	[Test]
	public void EyeL_MatchesGoldenExrId() {
		Assert.That(CryptomatteHash.IdToHex(CryptomatteHash.Mm3HashFloatBits("EYE_L")), Is.EqualTo("94a1064b"));
	}

	[Test]
	public void ObjectLayerHash_MatchesGoldenHeader() {
		Assert.That(CryptomatteHash.LayerHash("ViewLayer.CryptoObject"), Is.EqualTo("542cafa"));
	}

	[Test]
	public void SameName_HashesTheSameWayTwice() {
		uint a = CryptomatteHash.Mm3HashFloatBits("GIRL_BODY.010");
		uint b = CryptomatteHash.Mm3HashFloatBits("GIRL_BODY.010");
		Assert.That(a, Is.EqualTo(b));
		Assert.That(CryptomatteHash.Mm3HashFloatBits("EYE_R"), Is.Not.EqualTo(CryptomatteHash.Mm3HashFloatBits("EYE_L")));
	}

	[Test]
	public void MultiViewKey_UsesCameraSlot_NotASpace() {
		Assert.That(CryptomatteHash.ManifestKey("EYE_R", null), Is.EqualTo("EYE_R"));
		Assert.That(CryptomatteHash.ManifestKey("arm", 0), Is.EqualTo("arm_cam0"));
		Assert.That(CryptomatteHash.ManifestKey("arm", 1), Is.EqualTo("arm_cam1"));
		uint cam0 = CryptomatteHash.Mm3HashFloatBits(CryptomatteHash.ManifestKey("arm", 0));
		uint cam1 = CryptomatteHash.Mm3HashFloatBits(CryptomatteHash.ManifestKey("arm", 1));
		Assert.That(cam0, Is.Not.EqualTo(cam1));
		Assert.That(CryptomatteHash.IdToHex(cam0), Is.EqualTo("3a87ec2b"));
	}

	[Test]
	public void ExrHeader_ContainsObjectLayerKey() {
		string path = Path.Combine(Path.GetTempPath(), "spz_crypto_header.exr");
		CryptomatteExrWriter.WriteObjectMatte(
			path, 1, 1, new[] { 1f }, new[] { 1f }, new[] { "EYE_R" },
			new[] { 1f }, new[] { 1f }, new[] { "Paint" }, new[] { "SET_1" });
		byte[] bytes = File.ReadAllBytes(path);
		string text = System.Text.Encoding.ASCII.GetString(bytes);
		Assert.That(bytes[0], Is.EqualTo(0x76));
		Assert.That(text, Does.Contain("cryptomatte/542cafa/name"));
		Assert.That(text, Does.Contain("ViewLayer.CryptoObject00.r"));
		Assert.That(text, Does.Contain("ViewLayer.CryptoMaterial00.r"));
		Assert.That(text, Does.Contain("ViewLayer.CryptoAsset00.r"));
		Assert.That(text, Does.Contain("f8dd0af3"));
		string paint = CryptomatteHash.IdToHex(CryptomatteHash.Mm3HashFloatBits("Paint"));
		Assert.That(text, Does.Contain(paint));
		string side = File.ReadAllText(Path.ChangeExtension(path, ".json"));
		Assert.That(side, Does.Contain("\"coverage\":\"hard\""));
		CryptomatteExrWriter.ZipSelfCheck();
		Assert.That(text, Does.Contain("compression"));
	}

	[Test]
	public void AddonCommand_IsRegisteredOnTheSocket() {
		string socket = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs"));
		Assert.That(socket, Does.Contain("spz.cmd.cryptomatte_id"));
		Assert.That(socket, Does.Contain("spz.cmd.cryptomatte_arm"));
		Assert.That(socket, Does.Contain("spz.cmd.cryptomatte_write"));
		Assert.That(socket, Does.Contain("CryptomatteHash.ManifestKey"));
		string addon = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "StreamingAssets", "Addons", "CryptomatteSPZ", "__init__.py"));
		Assert.That(addon, Does.Contain("spz.cmd.cryptomatte_id"));
		Assert.That(addon, Does.Contain("spz.cmd.cryptomatte_arm"));
		Assert.That(addon, Does.Contain("spz.cmd.cryptomatte_write"));
		Assert.That(addon, Does.Contain("def register"));
		Assert.That(addon, Does.Contain("def preview_id"));
		Assert.That(addon, Does.Contain("add_art_icon"));
		string shader = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Camera", "Cryptomatte", "Resources", "CryptomatteId.shader"));
		Assert.That(shader, Does.Contain("Hidden/SPZ/CryptomatteId"));
		Assert.That(shader, Does.Contain("_CryptoId"));
	}
}
