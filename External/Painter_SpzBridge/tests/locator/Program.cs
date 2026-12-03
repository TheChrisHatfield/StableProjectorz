// Console driver for spz.PainterInstallLocator (no Unity). Build and run with:
//   csc /nologo /out:locator_tests.exe /r:System.Core.dll ..\..\..\..\Assets\_gm\Features\AddonSystem\PainterInstallLocator.cs Program.cs
//   locator_tests.exe
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using spz;

internal sealed class FakeFs : IPainterFileSystem {
	readonly HashSet<string> _dirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
	readonly Dictionary<string, List<string>> _subs = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

	public FakeFs Dir(string p) {
		string cur = p.TrimEnd('\\');
		while (!string.IsNullOrEmpty(cur)) {
			_dirs.Add(cur);
			string parent = Path.GetDirectoryName(cur);
			if (string.IsNullOrEmpty(parent) || parent == cur) break;
			if (!_subs.ContainsKey(parent)) _subs[parent] = new List<string>();
			if (!_subs[parent].Any(s => string.Equals(s, cur, StringComparison.OrdinalIgnoreCase))) _subs[parent].Add(cur);
			cur = parent;
		}
		return this;
	}
	public bool DirExists(string path) => !string.IsNullOrEmpty(path) && _dirs.Contains(path.TrimEnd('\\'));
	public IEnumerable<string> SubDirs(string path) {
		List<string> l;
		return _subs.TryGetValue(path.TrimEnd('\\'), out l) ? l : new List<string>();
	}
}

internal static class Program {
	static int _fail;
	static void Check(string name, bool ok, string detail = "") {
		Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (ok || detail == "" ? "" : "  -- " + detail));
		if (!ok) _fail++;
	}

	const string Inst = @"D:\Apps\Adobe\Adobe Substance 3D Painter";
	static PainterInstallInfo Painter(string version, string loc, string name = "Adobe Substance 3D Painter") =>
		new PainterInstallInfo { DisplayName = name, DisplayVersion = version, InstallLocation = loc };

	const string LogWithUserAndResources =
		"Modules search path : ['', 'C:\\\\x']\n" +
		"Plugins search path :['C:/Users/Ann/OneDrive/Documents/Adobe/Adobe Substance 3D Painter/python', 'C:/Program Files/Adobe/Adobe Substance 3D Painter/resources/python']\n" +
		"Loaded plugins      :{}\n";

	static int Main() {
		// Normalization
		Check("normalize: exe path -> folder", PainterInstallLocator.NormalizeInstallLocation(@"""D:\Apps\P\Adobe Substance 3D Painter.exe""") == @"D:\Apps\P");
		Check("normalize: DisplayIcon ',0' stripped", PainterInstallLocator.NormalizeInstallLocation(@"D:\Apps\P\Adobe Substance 3D Painter.exe,0") == @"D:\Apps\P");
		Check("normalize: folder with trailing slash", PainterInstallLocator.NormalizeInstallLocation(@"D:\Apps\P\") == @"D:\Apps\P");

		// Names
		Check("name: Painter matches", PainterInstallLocator.IsPainterName("Adobe Substance 3D Painter"));
		Check("name: Designer does not match", !PainterInstallLocator.IsPainterName("Adobe Substance 3D Designer"));
		Check("name: Painter 12.2.0 display name", PainterInstallLocator.IsPainterName("Substance Painter 12"));

		// Versions
		Check("version: 12.2.0", PainterInstallLocator.ParseVersionText("12.2.0").Equals(new Version(12, 2, 0, 0)));
		Check("folder version ignores 3D", PainterInstallLocator.ParseFolderVersion("Adobe Substance 3D Painter").Major == 0);
		Check("folder version 10.1", PainterInstallLocator.ParseFolderVersion("Adobe Substance 3D Painter 10.1").Minor == 1);

		// Log parsing
		var logPaths = PainterInstallLocator.ParsePluginSearchPaths(LogWithUserAndResources);
		Check("log: user path only, slashes normalized", logPaths.Count == 1 && logPaths[0] == @"C:\Users\Ann\OneDrive\Documents\Adobe\Adobe Substance 3D Painter\python", string.Join(";", logPaths));
		Check("log: missing log -> none", PainterInstallLocator.ParsePluginSearchPaths("").Count == 0);
		string twoSessions = "Plugins search path :['C:/Old/Documents/Adobe/Adobe Substance 3D Painter/python']\n" + LogWithUserAndResources;
		Check("log: last session wins", PainterInstallLocator.ParsePluginSearchPaths(twoSessions)[0].Contains(@"OneDrive"));

		// Install selection
		var fsInstalled = new FakeFs().Dir(Inst).Dir(@"C:\Users\Ann\Documents");
		var pick = PainterInstallLocator.PickInstall(new[] {
			Painter("11.1.0", @"C:\Program Files\Adobe\Old Painter"),
			Painter("12.2.0", Inst),
		}, fsInstalled);
		Check("install: existing 12.2.0 on D: beats missing older folder", pick != null && pick.DisplayVersion == "12.2.0" && pick.InstallLocation == Inst);
		Check("install: Designer ignored", PainterInstallLocator.PickInstall(new[] { Painter("15.0", @"D:\X", "Adobe Substance 3D Designer") }, fsInstalled) == null);

		// 1. Painter log wins, even when Documents is redirected to OneDrive
		var fsOneDrive = new FakeFs().Dir(Inst).Dir(@"C:\Users\Ann\OneDrive\Documents\Adobe\Adobe Substance 3D Painter");
		var r1 = PainterInstallLocator.Resolve(new[] { Painter("12.2.0", Inst) }, LogWithUserAndResources,
			new[] { @"C:\Users\Ann\OneDrive\Documents" }, fsOneDrive);
		Check("resolve: log path used under OneDrive Documents", r1.PythonRoot == @"C:\Users\Ann\OneDrive\Documents\Adobe\Adobe Substance 3D Painter\python" && r1.Source == "Painter log", r1.PythonRoot + " / " + r1.Source);
		Check("resolve: install dir and version reported", r1.InstallDir == Inst && r1.Version == "12.2.0");

		// 2. No log: existing Documents tree, versioned match preferred, highest version otherwise
		var docs = @"C:\Users\Ann\Documents";
		var fsTrees = new FakeFs().Dir(Inst)
			.Dir(docs + @"\Adobe\Adobe Substance 3D Painter")
			.Dir(docs + @"\Adobe\Adobe Substance 3D Painter 10.1");
		var r2 = PainterInstallLocator.Resolve(new[] { Painter("12.2.0", Inst) }, "", new[] { docs }, fsTrees);
		Check("resolve: highest version tree beats unversioned (old behaviour kept)", r2.PythonRoot == docs + @"\Adobe\Adobe Substance 3D Painter 10.1\python", r2.PythonRoot);
		Check("resolve: Documents source reported", r2.Source == "Documents user folder");
		var fsMatch = new FakeFs().Dir(Inst).Dir(docs + @"\Adobe\Adobe Substance 3D Painter 12.2").Dir(docs + @"\Adobe\Adobe Substance 3D Painter 13.0");
		var r2b = PainterInstallLocator.Resolve(new[] { Painter("12.2.0", Inst) }, "", new[] { docs }, fsMatch);
		Check("resolve: tree matching installed 12.2 beats newer 13.0 folder", r2b.PythonRoot == docs + @"\Adobe\Adobe Substance 3D Painter 12.2\python", r2b.PythonRoot);

		// 3. Installed on D:, never launched -> create default tree under Documents
		var fsNoTree = new FakeFs().Dir(Inst).Dir(docs);
		var r3 = PainterInstallLocator.Resolve(new[] { Painter("12.2.0", Inst) }, "", new[] { docs }, fsNoTree);
		Check("resolve: installed but no tree -> default tree created", r3.TreeCreated && r3.PythonRoot == docs + @"\Adobe\Adobe Substance 3D Painter\python", r3.PythonRoot);

		// 4. Not installed and no tree -> nothing invented
		var r4 = PainterInstallLocator.Resolve(new PainterInstallInfo[0], "", new[] { docs }, new FakeFs().Dir(docs));
		Check("resolve: not installed -> no folder invented", r4.PythonRoot == "" && r4.InstallDir == "" && !r4.TreeCreated);

		// 5. Log points at a folder that no longer exists -> falls through to Documents
		var r5 = PainterInstallLocator.Resolve(new[] { Painter("12.2.0", Inst) }, LogWithUserAndResources,
			new[] { docs }, new FakeFs().Dir(Inst).Dir(docs + @"\Adobe\Adobe Substance 3D Painter"));
		Check("resolve: stale log path skipped", r5.Source != "Painter log", r5.Source);

		// 6. Installed outside Program Files via App Paths exe only
		var appPathInst = new PainterInstallInfo {
			DisplayName = "Adobe Substance 3D Painter", DisplayVersion = "", InstallLocation = @"E:\Tools\Painter\Adobe Substance 3D Painter.exe" };
		var fsE = new FakeFs().Dir(@"E:\Tools\Painter").Dir(docs);
		var r6 = PainterInstallLocator.Resolve(new[] { appPathInst }, "", new[] { docs }, fsE);
		Check("resolve: App Paths exe on E: found", r6.InstallDir == @"E:\Tools\Painter" && r6.TreeCreated, r6.InstallDir);

		Console.WriteLine();
		Console.WriteLine(_fail == 0 ? "ALL PASS" : "FAILED: " + _fail);
		return _fail == 0 ? 0 : 1;
	}
}
