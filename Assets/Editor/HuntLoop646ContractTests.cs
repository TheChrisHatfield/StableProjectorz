using System.IO;
using NUnit.Framework;

/// <summary>One null checkpoint entry aborted the whole model dropdown.</summary>
public sealed class HuntLoop646ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CheckpointList_SkipsNullEntry() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Neural_Models.cs");
		Assert.That(src, Does.Contain("if (listOfModels.models[i] == null) continue;"));
	}
}
