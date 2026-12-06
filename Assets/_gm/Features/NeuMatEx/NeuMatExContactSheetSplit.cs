using System.Collections.Generic;

// NeuMatEx_REV T8 / R53 — contact-sheet split host (pure logic, no Unity calls).
//
// A contact sheet MUST be split into individual views before LMRM encode (R53).
// A failed or unsplit sheet fails the job; it MUST NOT run one tile as many views.
// Split views are tagged orbital vs canonical (R17). Live RT -> 512² resample is adaptation, not paper 17+6.

namespace spz.NeuMatEx {

public struct NeuMatExTileRect {
	public int X;
	public int Y;
	public int W;
	public int H;
}

public sealed class NeuMatExContactSheetSplitResult {
	public bool Ok;
	public string Error = string.Empty;
	public List<NeuMatExTileRect> Tiles = new List<NeuMatExTileRect>();
}

public static class NeuMatExContactSheetSplit {
	public const int PaperOrbitalCount = 17;
	public const int PaperCanonicalCount = 6;
	public const int PaperTotalViews = PaperOrbitalCount + PaperCanonicalCount;
	/// <summary>Adaptation guard: no split may produce more tiles than this (paper total 23; live cap 6).</summary>
	public const int MaxTiles = 64;
	public const string TagOrbital = "orbital";
	public const string TagCanonical = "canonical";
	public const string AdaptationResample512 = "adaptation:live_rt_resample_to_512";

	/// <summary>Split a sheet of sheetW×sheetH into cols×rows tiles, row-major. Fail-closed on any mismatch.</summary>
	public static NeuMatExContactSheetSplitResult Split(int sheetW, int sheetH, int cols, int rows, int expectedViews) {
		var r = new NeuMatExContactSheetSplitResult();
		if (sheetW <= 0 || sheetH <= 0) return Fail(r, "sheet size must be positive (R53)");
		if (cols <= 0 || rows <= 0) return Fail(r, "cols and rows must be positive (R53)");
		// Loop 6 fix: count in 64 bits. An int product can wrap (e.g. 3 * 1431655766 = 2^32 + 2) and pass the
		// expected-view check, then the tile loop runs billions of times. Cap the tile count explicitly.
		long count = (long)cols * rows;
		if (count <= 1) return Fail(r, "single tile is not a contact sheet; MUST NOT run one tile as many views (R53)");
		if (count > MaxTiles) return Fail(r, "tile count " + count + " exceeds cap " + MaxTiles + " (R53)");
		if (sheetW % cols != 0 || sheetH % rows != 0)
			return Fail(r, "sheet does not divide evenly into tiles; split failed (R53)");
		if (expectedViews > 0 && count != expectedViews)
			return Fail(r, "tile count " + count + " != expected " + expectedViews + " (R53)");

		int tw = sheetW / cols;
		int th = sheetH / rows;
		for (int y = 0; y < rows; y++) {
			for (int x = 0; x < cols; x++) {
				r.Tiles.Add(new NeuMatExTileRect { X = x * tw, Y = y * th, W = tw, H = th });
			}
		}
		r.Ok = true;
		return r;
	}

	/// <summary>Paper-profile tag for view index in a 17+6 set (R17). Any total other than 23 returns empty (refuse).</summary>
	public static string PaperTag(int index, int totalViews) {
		if (totalViews != PaperTotalViews) return string.Empty;
		if (index < 0 || index >= totalViews) return string.Empty;
		return index < PaperOrbitalCount ? TagOrbital : TagCanonical;
	}

	/// <summary>Manifest label for a 512² resample of live RT input. Six live views MUST NOT log as paper.</summary>
	public static string ManifestResampleLabel(bool resampledTo512) {
		return resampledTo512 ? AdaptationResample512 : "none";
	}

	static NeuMatExContactSheetSplitResult Fail(NeuMatExContactSheetSplitResult r, string error) {
		r.Ok = false;
		r.Error = error;
		r.Tiles.Clear();
		return r;
	}
}

}
