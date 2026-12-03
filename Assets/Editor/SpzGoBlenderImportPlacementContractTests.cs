using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace spz.EditorTests {
	/// <summary>
	/// GO Blender → SPZ import placement (reported bug: "geometry is offset from the actual
	/// position"). Runs the exact import chain the GO bridge uses — Assimp load with
	/// applyExportAxisBasis:false, then Objs3D_Container.Init (fit-to-volume) — on the repo's
	/// Blender-export fixture (A at origin, B 2m away under SPZ_MultiSelectRoot, exported with
	/// the same kwargs as _export_fbx_for_spz) and measures the final world placement.
	///
	/// Contract being pinned:
	///  1. The ONLY whole-model displacement allowed is the designed fit-to-volume: AABB center
	///     lands on the world origin, max AABB edge lands on SpzFitTargetMaxDimension.
	///  2. Relative placement between parts is preserved EXACTLY through that fit (scaled by the
	///     fit factor, nothing else). Any extra per-part translation is the offset bug.
	///  3. Each part's rendered mesh center must track its node origin (no double-applied node
	///     TRS surfacing after the fit).
	/// </summary>
	public sealed class SpzGoBlenderImportPlacementContractTests {

		static void AssertVec(Vector3 actual, Vector3 expected, float tol, string what) {
			Assert.That(actual.x, Is.EqualTo(expected.x).Within(tol), what + " .x  actual=" + actual + " expected=" + expected);
			Assert.That(actual.y, Is.EqualTo(expected.y).Within(tol), what + " .y  actual=" + actual + " expected=" + expected);
			Assert.That(actual.z, Is.EqualTo(expected.z).Within(tol), what + " .z  actual=" + actual + " expected=" + expected);
		}

		static Bounds WorldBounds(GameObject root) {
			var rends = root.GetComponentsInChildren<Renderer>();
			Assert.That(rends.Length, Is.GreaterThan(0), "no renderers under imported root");
			Bounds b = rends[0].bounds;
			for (int i = 1; i < rends.Length; i++)
				if (rends[i] != null) b.Encapsulate(rends[i].bounds);
			return b;
		}

		static Transform FindNamed(Transform t, string name) {
			if (t.name == name) return t;
			for (int i = 0; i < t.childCount; i++) {
				Transform f = FindNamed(t.GetChild(i), name);
				if (f != null) return f;
			}
			return null;
		}

		static Vector3 WorldMeshCenter(Transform obj) {
			var filters = obj.GetComponentsInChildren<MeshFilter>();
			Assert.That(filters.Length, Is.GreaterThan(0), "no MeshFilter under " + obj.name);
			Vector3 acc = Vector3.zero;
			int n = 0;
			for (int i = 0; i < filters.Length; i++) {
				if (filters[i].sharedMesh == null) continue;
				acc += filters[i].transform.TransformPoint(filters[i].sharedMesh.bounds.center);
				n++;
			}
			Assert.That(n, Is.GreaterThan(0), "no mesh data under " + obj.name);
			return acc / n;
		}

		[Test]
		public void BlenderGoImport_FitCentersBoundsAndPreservesRelativePose() {
			string path = Path.Combine(Directory.GetCurrentDirectory(), "scripts", "fixtures", "blender_two_object_axis.fbx");
			if (!File.Exists(path))
				Assert.Inconclusive("run scripts/write_two_cube_fbx_fixture.py in Blender first");

			// Same as FastPath_API.Import3DModelFromFile for host "blender":
			// ShouldApplyExportAxisBasisOnImport("blender") == false.
			var loaded = new AssimpLoader().Load(path, applyExportAxisBasis: false);
			Assert.That(loaded, Is.Not.Null, "Assimp must load the GO Blender fixture");

			var containerGo = new GameObject("o3d_test_container");
			var o3d = containerGo.AddComponent<Objs3D_Container>();
			try {
				// Pre-fit authored geometry: A at origin, B 2m along +X, cubes 0.2m.
				// AABB x in [-0.1, 2.1] -> maxDim 2.2, center (1,0,0). Both cubes are
				// axis-aligned even after B's 90-degree authoring rotation.
				const float preFitMaxDim = 2.2f;
				const float expectedFit = Objs3D_Container.SpzFitTargetMaxDimension / preFitMaxDim;

				bool ok = o3d.Init(loaded);
				Assert.That(ok, Is.True, "Objs3D_Container.Init must accept the imported root");

				Bounds fitted = WorldBounds(loaded);
				AssertVec(fitted.center, Vector3.zero, 1e-3f,
					"after import the model AABB center must sit on the world origin (fit-to-volume)");
				float maxEdge = Mathf.Max(fitted.size.x, Mathf.Max(fitted.size.y, fitted.size.z));
				Assert.That(maxEdge, Is.EqualTo(Objs3D_Container.SpzFitTargetMaxDimension).Within(1e-3f),
					"fit must land the max AABB edge on SpzFitTargetMaxDimension");

				Transform a = FindNamed(loaded.transform, "A");
				Transform b = FindNamed(loaded.transform, "B");
				Assert.That(a, Is.Not.Null, "missing A");
				Assert.That(b, Is.Not.Null, "missing B");

				// Relative pose must survive the fit scaled by the fit factor and nothing else:
				// any extra translation here is the reported offset.
				Vector3 rel = b.position - a.position;
				AssertVec(rel, new Vector3(2f * expectedFit, 0f, 0f), 1e-3f,
					"B-A after the full GO import (Assimp + fit)");

				// Rendered mesh centers must track node origins (no double-applied node TRS).
				Vector3 aDrift = WorldMeshCenter(a) - a.position;
				Vector3 bDrift = WorldMeshCenter(b) - b.position;
				Assert.That(aDrift.magnitude, Is.LessThan(0.05f * expectedFit),
					"A mesh center drifted from its node origin: " + aDrift);
				Assert.That(bDrift.magnitude, Is.LessThan(0.05f * expectedFit),
					"B mesh center drifted from its node origin: " + bDrift);

				// The fit factor must be recorded exactly: GO export (stream and FBX) divides the
				// root scale by this to restore authoring size; a wrong factor scales the model
				// on every round trip.
				Assert.That(o3d.EffectiveFitScale(), Is.EqualTo(expectedFit).Within(1e-3f),
					"recorded fit factor");
			} finally {
				Object.DestroyImmediate(loaded);
				Object.DestroyImmediate(containerGo);
			}
		}
	}
}
