using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using spz;

/// <summary>
/// A <c>.spz</c> stores no model rotation in the mesh file, so on-load facing must come from the
/// project itself, not from whatever import convention is current. Orientation is persisted in
/// <see cref="ModelsHandler_3D_SL.currModelRoot_rotationEuler"/>; legacy projects (null) were authored
/// with the old 180° import yaw and must get it back, while fresh imports are never yawed.
/// </summary>
public sealed class SpzProjectModelOrientationTests {

	static string ReadRepoFile(params string[] parts) {
		string[] full = new string[parts.Length + 1];
		full[0] = Directory.GetCurrentDirectory();
		System.Array.Copy(parts, 0, full, 1, parts.Length);
		string path = Path.Combine(full);
		Assert.That(File.Exists(path), Is.True, path);
		return File.ReadAllText(path);
	}

	[Test]
	public void SerializedRotation_DefaultsNull_SoLegacyProjectsAreDetectable() {
		var sl = new ModelsHandler_3D_SL();
		Assert.That(sl.currModelRoot_rotationEuler, Is.Null,
			"Absent rotation must stay null after deserialize so legacy projects are distinguishable.");
	}

	[Test]
	public void ApplyLoadedRootRotation_NullRestoresLegacyYaw() {
		RunWithRoot((container, root) => {
			root.transform.localRotation = Quaternion.identity;
			container.ApplyLoadedRootRotation(null);
			float yaw = root.transform.localRotation.eulerAngles.y;
			Assert.That(Mathf.DeltaAngle(yaw, Objs3D_Container.SpzLegacyImportYawDegrees), Is.LessThan(0.01f),
				"Legacy project (null rotation) must be restored to the old 180 import yaw.");
		});
	}

	[Test]
	public void ApplyLoadedRootRotation_StoredEulerAppliedExactly() {
		RunWithRoot((container, root) => {
			container.ApplyLoadedRootRotation(new[] { 0f, 90f, 0f });
			Assert.That(
				Quaternion.Angle(root.transform.localRotation, Quaternion.Euler(0f, 90f, 0f)),
				Is.LessThan(0.01f),
				"A stored rotation must be applied exactly, independent of any import yaw.");

			container.ApplyLoadedRootRotation(new[] { 0f, 0f, 0f });
			Assert.That(
				Quaternion.Angle(root.transform.localRotation, Quaternion.identity), Is.LessThan(0.01f),
				"A stored identity (modern no-yaw import) must load with no yaw.");
		});
	}

	[Test]
	public void FitToVolume_DoesNotYawFreshImports() {
		var mesh = new Mesh {
			name = "Quad",
			vertices = new[] {
				new Vector3(-1f, -1f, 0f), new Vector3(1f, -1f, 0f),
				new Vector3(1f, 1f, 0f), new Vector3(-1f, 1f, 0f),
			},
			triangles = new[] { 0, 1, 2, 0, 2, 3 },
		};
		mesh.RecalculateBounds();
		RunWithRoot((container, root) => {
			var child = new GameObject("Mesh");
			child.transform.SetParent(root.transform, false);
			child.AddComponent<MeshFilter>().sharedMesh = mesh;
			child.AddComponent<MeshRenderer>();

			typeof(Objs3D_Container)
				.GetMethod("RescaleModel_fitIntoVolume", BindingFlags.Instance | BindingFlags.NonPublic)
				.Invoke(container, null);

			Assert.That(Quaternion.Angle(root.transform.rotation, Quaternion.identity), Is.LessThan(0.01f),
				"Fresh import fit must not yaw the root — that behavior is reserved for legacy load.");
		});
		Object.DestroyImmediate(mesh);
	}

	[Test]
	public void SaveAndLoad_AreWiredToPersistAndRestoreOrientation() {
		string handler = ReadRepoFile(
			"Assets", "_gm", "Features", "3D Models", "ModelsHandler_3D.cs");
		Assert.That(handler, Does.Contain("currModelRoot_rotationEuler"),
			"Project save must write the model root rotation.");

		string importHelper = ReadRepoFile(
			"Assets", "_gm", "Features", "3D Models", "ModelsHandler3D_ImportHelper.cs");
		Assert.That(importHelper, Does.Contain("ApplyLoadedRootRotation"),
			"Project load must restore the model root rotation after import/fit.");
		// FBX project-save branch must not also bake the rotation (would double-apply on reload).
		Assert.That(importHelper, Does.Contain("rootT.localRotation = Quaternion.identity"),
			"FBX project-save must write authoring pose so load's restore is the only rotation.");
	}

	static void RunWithRoot(System.Action<Objs3D_Container, GameObject> body) {
		var containerGO = new GameObject("Objs3D_Container");
		try {
			var container = containerGO.AddComponent<Objs3D_Container>();
			var root = new GameObject("ModelRoot");
			root.transform.SetParent(containerGO.transform, false);
			container.currModelRootGO = root;
			body(container, root);
		} finally {
			Object.DestroyImmediate(containerGO);
		}
	}
}
