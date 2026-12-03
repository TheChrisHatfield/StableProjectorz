using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;

namespace spz {

	/// <summary>
	/// Thread-safe feed of the files currently being unpacked for one Download Manager 2.0 job.
	/// Worker thread writes (<see cref="Begin"/>, <see cref="Entry"/>); dock reads <see cref="Snapshot"/> per frame.
	/// Spec: docs/specs/download-manager-2 (unpack confirmation). Pure C#, no UnityEngine.
	/// </summary>
	public sealed class DownloadManager2UnpackFeed {

		public const int MaxRecent = 6;

		readonly object _gate = new object();
		readonly List<string> _recent = new List<string>();
		int _total;
		int _done;

		public int Done { get { lock(_gate){ return _done; } } }
		public int Total { get { lock(_gate){ return _total; } } }

		public void Begin(int totalEntries){
			lock(_gate){
				_recent.Clear();
				_total = Math.Max(0, totalEntries);
				_done = 0;
			}
		}

		/// <summary>A non-file step (e.g. joining split parts). Shown in the list, not counted.</summary>
		public void Note(string text){
			if(string.IsNullOrWhiteSpace(text)){ return; }
			lock(_gate){ PushLocked(text.Trim()); }
		}

		/// <summary>One archive entry was written to disk.</summary>
		public void Entry(string entryName){
			lock(_gate){
				_done++;
				PushLocked(string.IsNullOrWhiteSpace(entryName) ? "(unnamed)" : entryName.Trim());
			}
		}

		void PushLocked(string line){
			_recent.Add(line);
			while(_recent.Count > MaxRecent){ _recent.RemoveAt(0); }
		}

		/// <summary>
		/// Multi-line text for the dock: a counter header, then the newest file names (oldest first, newest last).
		/// Empty when nothing has been unpacked yet.
		/// </summary>
		public string Snapshot(){
			lock(_gate){
				if(_recent.Count == 0 && _done == 0){ return ""; }
				var sb = new System.Text.StringBuilder();
				if(_total > 0){
					sb.Append("Unpacking ").Append(_done).Append(" of ").Append(_total).Append(" files");
				} else {
					sb.Append("Unpacking files");
				}
				foreach(var line in _recent){
					sb.Append('\n').Append("  ").Append(line);
				}
				return sb.ToString();
			}
		}
	}

	public static class DownloadManager2Unpack {

		/// <summary>
		/// Extracts every entry of <paramref name="sourceZip"/> under <paramref name="destDir"/>, reporting each
		/// written file to <paramref name="feed"/>. Same overwrite semantics as ZipFile.ExtractToDirectory(..., true).
		/// Returns false (and stops) as soon as <paramref name="abandoned"/> reports true.
		/// Path safety must be checked by the caller (DownloadManager2Paths.ZipEntriesStayUnder).
		/// </summary>
		public static bool ExtractWithFeed(
			string sourceZip,
			string destDir,
			DownloadManager2UnpackFeed feed,
			Func<bool> abandoned
		){
			Directory.CreateDirectory(destDir);
			string rootFull = Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
				+ Path.DirectorySeparatorChar;
			using(var zip = ZipFile.OpenRead(sourceZip)){
				if(feed != null){
					// Total counts files only; directory entries are created but never reported, so counting them would never reach 100%.
					int files = 0;
					foreach(var e in zip.Entries){ if(!string.IsNullOrEmpty(e.Name)){ files++; } }
					feed.Begin(files);
				}
				foreach(var entry in zip.Entries){
					if(abandoned != null && abandoned()){ return false; }
					string rel = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
					string dest = Path.GetFullPath(Path.Combine(rootFull, rel));
					// Defense in depth: never write outside destDir even if the caller's zip check was skipped.
					if(!dest.StartsWith(rootFull, StringComparison.OrdinalIgnoreCase)){
						throw new InvalidDataException("zip entry escapes destination: " + entry.FullName);
					}
					if(string.IsNullOrEmpty(entry.Name)){
						// Directory entry (FullName ends with '/'). Create it; it is not a file to count.
						Directory.CreateDirectory(dest);
						continue;
					}
					string parent = Path.GetDirectoryName(dest);
					if(!string.IsNullOrEmpty(parent)){ Directory.CreateDirectory(parent); }
					entry.ExtractToFile(dest, true);
					if(feed != null){ feed.Entry(entry.FullName); }
				}
			}
			return true;
		}
	}
}
