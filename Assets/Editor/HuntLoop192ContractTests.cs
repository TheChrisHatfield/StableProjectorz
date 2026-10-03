using System.IO;
using NUnit.Framework;

public sealed class HuntLoop192ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void RemBg_NoGenData_NullSafeStatus() {
		string src = Read("Assets", "_gm", "Features", "3D Generate", "Gen3D_WorkflowOptionsRibbon_UI.cs");
		Assert.That(src, Does.Contain("if(genData == null)"));
	}
}
