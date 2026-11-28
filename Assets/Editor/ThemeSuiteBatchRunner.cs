using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;

namespace spz.Editor {

	/// <summary>
	/// Batchmode: Unity -batchmode -nographics -projectPath ... -executeMethod spz.Editor.ThemeSuiteBatchRunner.Run
	/// Runs EditMode tests whose fixture/name matches Theme / BoundChrome / ForgeNeo / SpzUiThemeOps.
	/// </summary>
	public static class ThemeSuiteBatchRunner {

		const string OutFile = "TestResults_ThemeSuite_Batch.txt";
		static TestRunnerApi _api;
		static readonly StringBuilder Log = new StringBuilder();

		public static void Run() {
			RunWithGroupNames(new[] {
				".*Theme.*",
				".*BoundChrome.*",
				".*ForgeNeoSwap.*",
				".*SpzUiThemeOps.*",
				".*SolidSquareChrome.*",
				".*ChromeTheme.*",
				".*ChromeLitmus.*",
				".*ChromeSelection.*",
				".*ChromeRefresh.*",
				".*ChromeGate.*",
				".*ChromeRestore.*",
			});
		}

		/// <summary>Batchmode: -executeMethod spz.Editor.ThemeSuiteBatchRunner.RunForgeNeoOnly</summary>
		public static void RunForgeNeoOnly() {
			RunWithGroupNames(new[] { ".*ForgeNeoSwap.*" });
		}

		static void RunWithGroupNames(string[] groupNames) {
			Log.Clear();
			Log.AppendLine("ThemeSuiteBatchRunner " + DateTime.UtcNow.ToString("o"));
			Log.AppendLine("groups=" + string.Join("|", groupNames));
			_api = ScriptableObject.CreateInstance<TestRunnerApi>();
			_api.RegisterCallbacks(new Callbacks());
			var filter = new Filter {
				testMode = TestMode.EditMode,
				assemblyNames = new[] { "Assembly-CSharp-Editor" },
				groupNames = groupNames,
			};
			var settings = new ExecutionSettings(filter);
			Debug.Log("[ThemeSuiteBatchRunner] Execute EditMode filter…");
			_api.Execute(settings);
		}

		sealed class Callbacks : ICallbacks {
			public void RunStarted(ITestAdaptor testsToRun) {
				int n = CountLeaf(testsToRun);
				Log.AppendLine("RunStarted leafTests≈" + n + " name=" + testsToRun.Name);
				Debug.Log("[ThemeSuiteBatchRunner] RunStarted ≈" + n);
			}

			public void RunFinished(ITestResultAdaptor result) {
				Log.AppendLine("RunFinished result=" + result.TestStatus
					+ " pass=" + result.PassCount
					+ " fail=" + result.FailCount
					+ " skip=" + result.SkipCount
					+ " inconcl=" + result.InconclusiveCount);
				AppendFails(result, 0);
				string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", OutFile));
				File.WriteAllText(path, Log.ToString());
				Debug.Log("[ThemeSuiteBatchRunner] Wrote " + path);
				bool ok = result.FailCount == 0 && result.TestStatus != TestStatus.Failed;
				EditorApplication.Exit(ok ? 0 : 1);
			}

			public void TestStarted(ITestAdaptor test) { }

			public void TestFinished(ITestResultAdaptor result) {
				if (result.HasChildren) return;
				if (result.TestStatus == TestStatus.Failed) {
					Log.AppendLine("FAIL " + result.Name + " :: " + Trunc(result.Message, 400));
				}
			}

			static void AppendFails(ITestResultAdaptor r, int depth) {
				if (!r.HasChildren) {
					if (r.TestStatus == TestStatus.Failed)
						Log.AppendLine(new string(' ', depth) + "FAIL " + r.FullName + " :: " + Trunc(r.Message, 500));
					return;
				}
				foreach (var c in r.Children)
					AppendFails(c, depth + 1);
			}

			static int CountLeaf(ITestAdaptor t) {
				if (!t.HasChildren) return 1;
				int n = 0;
				foreach (var c in t.Children) n += CountLeaf(c);
				return n;
			}

			static string Trunc(string s, int max) {
				if (string.IsNullOrEmpty(s)) return "";
				s = s.Replace("\r", " ").Replace("\n", " ");
				return s.Length <= max ? s : s.Substring(0, max) + "…";
			}
		}
	}
}
