using System.IO;
using NUnit.Framework;

/// <summary>A checkpoint with a null or empty model_name still reached StripExtensions and the dropdown.</summary>
public sealed class HuntLoop656ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void CheckpointList_SkipsEmptyName() {
		string src = Read("Assets", "_gm", "Features", "StableDiffusion", "Input Panel", "SD_Neural_Models.cs");
		Assert.That(src, Does.Contain("if (string.IsNullOrEmpty(listOfModels.models[i].model_name)) continue;"));
	}
}
