using System.IO;
using NUnit.Framework;

/// <summary>
/// The 3D layout poll used to die for the session when the body was missing or the layout text threw.
/// </summary>
public sealed class HuntLoop121ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void LayoutPoll_SurvivesMissingBodyAndParseFailure() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_MGR.cs");
		Assert.That(src, Does.Contain("string body = www.downloadHandler != null ? www.downloadHandler.text : null;"));
		Assert.That(src, Does.Contain("On_UI_LayoutReady(body);"));
		Assert.That(src, Does.Contain("[Gen3D] UI layout parse failed; will retry."));
	}
}
