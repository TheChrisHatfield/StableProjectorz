using System.IO;
using NUnit.Framework;

/// <summary>
/// ProjectorCamera.Awake copied the content camera before subscribing to mesh import.
/// A missing camera threw and the projector never heard later imports.
/// </summary>
public sealed class HuntLoop136ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void ProjectorAwake_SubscribesEvenWhenViewCameraIsMissing() {
		string src = Read("Assets", "_gm", "Features", "Camera", "Projections", "ProjectorCamera.cs");
		int awake = src.IndexOf("void Awake()", System.StringComparison.Ordinal);
		int body = src.IndexOf("Act_onWillLoadModel +=", awake, System.StringComparison.Ordinal);
		int copy = src.IndexOf("contentCam.fieldOfView", awake, System.StringComparison.Ordinal);
		Assert.That(awake, Is.GreaterThanOrEqualTo(0));
		Assert.That(body, Is.GreaterThan(awake));
		Assert.That(copy, Is.LessThan(body));
		Assert.That(src, Does.Contain("if (_projectionCamera != null && view != null && view.myCamera != null && contentCam != null)"));
	}
}
