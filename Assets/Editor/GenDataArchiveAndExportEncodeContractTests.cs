using System.IO;
using NUnit.Framework;

public sealed class GenDataArchiveAndExportEncodeContractTests {

	[Test]
	public void Archive_KeepsLaterGenerationsWhenOneSaveOrLookupFails() {
		string archive = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "StableDiffusion", "GenData", "GenData2D_Archive.cs"));
		Assert.That(archive, Does.Contain("TryGetValue(guid, out GenData2D genDat)"));
		Assert.That(archive, Does.Contain("[GenData2D_Archive] Save generation failed:"));
		Assert.That(archive, Does.Contain("GetInvocationList()"));
		Assert.That(archive, Does.Not.Contain("_internalGUID_to_genData[guid]"));

		string save = File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(),
			"Assets", "_gm", "Features", "Save Load Import Export", "Save_MGR.cs"));
		Assert.That(save, Does.Contain("[Save_MGR] Encode texture failed:"));
		Assert.That(save, Does.Contain("[Save_MGR] Sync encode retry failed:"));
	}
}
