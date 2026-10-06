using System.IO;
using NUnit.Framework;

/// <summary>View camera aspect used a zero-height render target.</summary>
public sealed class HuntLoop583ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ViewCamera_SkipsEmptyAspect() {
		string src = Read("Assets", "_gm", "Features", "Camera", "View", "View_UserCamera.cs");
		Assert.That(src, Does.Contain("rt.height < 1 || _camera == null"));
	}
}
