using System.IO;
using NUnit.Framework;

public sealed class HuntLoop243ContractTests {
	static string Read(params string[] parts) =>
		File.ReadAllText(Path.Combine(Directory.GetCurrentDirectory(), Path.Combine(parts)));

	[Test]
	public void Hunt243_NullSafe() {
		string src = Read("Assets", "_gm", "Features", "Save Load Import Export", "Save_MGR.cs");
		Assert.That(src, Does.Contain(@"		        if( Viewport_StatusText.instance != null ){
			        Viewport_StatusText.instance?.ShowStatusText(
				        ""Can't save project while another save dialog/write is already in progress."", false, 5f, false );"));
	}
}
