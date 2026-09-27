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
	public void AddonCommand_IsRegisteredOnTheSocket() {
		string socket = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "AddonSystem", "Addon_SocketServer.cs"));
		Assert.That(socket, Does.Contain("spz.cmd.cryptomatte_id"));
		Assert.That(socket, Does.Contain("CryptomatteHash.ManifestKey"));
		string addon = File.ReadAllText(Path.Combine(
			Directory.GetCurrentDirectory(),
			"Assets", "StreamingAssets", "Addons", "CryptomatteSPZ", "__init__.py"));
		Assert.That(addon, Does.Contain("spz.cmd.cryptomatte_id"));
		Assert.That(addon, Does.Contain("def register"));
		Assert.That(addon, Does.Contain("def preview_id"));
	}
}
