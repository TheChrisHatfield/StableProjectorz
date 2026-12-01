using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading;
using UnityEngine;
using Assimp; // From AssimpNetter
using Assimp.Configs;

// Aliases to resolve ambiguity between System.Numerics and UnityEngine
using UnityMat = UnityEngine.Material;
using UnityMesh = UnityEngine.Mesh;
using UnityQuat = UnityEngine.Quaternion;
using UnityVec3 = UnityEngine.Vector3;
using UnityVec2 = UnityEngine.Vector2;

// System.Numerics types used by AssimpNetter
using SysMatrix4x4 = System.Numerics.Matrix4x4;
using SysVector3 = System.Numerics.Vector3;
using SysQuaternion = System.Numerics.Quaternion;

namespace spz {

	public class AssimpLoader
	{
	    private Dictionary<int, UnityMat> _loadedMaterials;
	    private Dictionary<string, Texture2D> _loadedTextures;
	    private string _baseDirectory;
	    private string _sourceFilePath;

	    // The user's axis basis describes their external tool's convention, so it applies in BOTH
	    // directions: the writers map outgoing geometry into it, and import maps incoming geometry back
	    // out of it. Without this the documented export/import inverse pair only holds for the default
	    // basis, and an SPZ GO round-trip would return the mesh permuted (and inside-out whenever the
	    // basis flips handedness). Snapshotted once per load, never read per vertex.
	    private ExportAxisSettings.Basis _axisBasis;

	    /// <param name="applyExportAxisBasis">
	    /// Whether incoming geometry should be mapped back out of the user's export basis. True for
	    /// interchange with their external tool. MUST be false for restoring geometry SPZ itself owns —
	    /// project load re-imports the original mesh bytes off disk, so honouring the basis there means
	    /// a saved project silently changes shape whenever the user changes an EXPORT preference, and
	    /// its paint and UV data no longer lines up with the mesh.
	    /// </param>
	    public GameObject Load(string filePath, bool applyExportAxisBasis = true)
	    {
	        GameObject result = null;
	        string error = null;
	        Pump(Load(filePath, applyExportAxisBasis, (go, err) => {
	            result = go;
	            error = err;
	        }));
	        if (result == null && !string.IsNullOrEmpty(error))
	            UnityEngine.Debug.LogError($"Assimp Import Error: {error}");
	        return result;
	    }

	    /// <summary>
	    /// Assimp's file parse runs off the main thread. Mesh upload stays on the main thread and
	    /// yields between meshes so a large FBX does not freeze the editor for the whole import.
	    /// </summary>
	    public IEnumerator Load(string filePath, bool applyExportAxisBasis, Action<GameObject, string> completed)
	    {
	        if (completed == null) yield break;
	        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) {
	            completed(null, "3d-model file doesn't exist: " + filePath);
	            yield break;
	        }

	        _axisBasis = applyExportAxisBasis
	            ? ExportAxisSettings.Snapshot()
	            : new ExportAxisSettings.Basis(ExportAxisSettings.AxisOrder.XYZ, false, false, false);
	        _sourceFilePath = filePath;
	        _baseDirectory = Path.GetDirectoryName(filePath);
	        _loadedMaterials = new Dictionary<int, UnityMat>();
	        _loadedTextures = new Dictionary<string, Texture2D>();

	        var importer = new AssimpContext();
	        Scene scene = null;
	        Exception importError = null;
	        var clock = Stopwatch.StartNew();
	        string fileName = Path.GetFileName(filePath);
	        Thread thread = null;
	        try {
	            ConfigureImporter(importer, filePath);
	            var steps = ImportSteps();
	            ShowImportStatus("Reading " + fileName + "…");
	            thread = new Thread(() => {
	                try {
	                    scene = importer.ImportFile(filePath, steps);
	                } catch (Exception e) {
	                    importError = e;
	                }
	            });
	            thread.IsBackground = true;
	            thread.Start();
	        } catch (Exception e) {
	            importer.Dispose();
	            completed(null, e.Message);
	            yield break;
	        }

	        float nextStatus = Time.realtimeSinceStartup + 2f;
	        while (thread.IsAlive) {
	            if (Time.realtimeSinceStartup >= nextStatus) {
	                ShowImportStatus("Reading " + fileName + "… " + clock.Elapsed.TotalSeconds.ToString("0") + "s");
	                nextStatus = Time.realtimeSinceStartup + 2f;
	            }
	            yield return null;
	        }
	        thread.Join();

	        if (importError != null || scene == null || !scene.HasMeshes) {
	            importer.Dispose();
	            completed(null, importError != null ? importError.Message : "Assimp returned no mesh root");
	            yield break;
	        }

	        GameObject rootObject = null;
	        string buildError = null;
	        int meshRefs = CountMeshRefs(scene.RootNode);
	        int builtMeshes = 0;
	        int builtVerts = 0;
	        IEnumerator build = BuildHierarchy(scene, fileName, meshRefs, go => rootObject = go,
	            (meshes, verts) => { builtMeshes = meshes; builtVerts = verts; },
	            err => buildError = err);
	        while (true) {
	            if (!StepNested(build, out object current, out Exception stepError)) {
	                if (stepError != null) buildError = stepError.Message;
	                break;
	            }
	            yield return current;
	        }

	        importer.Dispose();
	        if (!string.IsNullOrEmpty(buildError) || rootObject == null) {
	            if (rootObject != null) UnityEngine.Object.Destroy(rootObject);
	            completed(null, string.IsNullOrEmpty(buildError) ? "Assimp returned no mesh root" : buildError);
	            yield break;
	        }

	        UnityEngine.Debug.Log($"[AssimpLoader] Imported {fileName} in {clock.Elapsed.TotalSeconds:0.0}s — {builtMeshes} meshes, {builtVerts:N0} vertices.");
	        completed(rootObject, null);
	    }

	    static void Pump(IEnumerator routine) {
	        var stack = new Stack<IEnumerator>();
	        stack.Push(routine);
	        while (stack.Count > 0) {
	            IEnumerator top = stack.Peek();
	            if (!StepNested(top, out object current, out Exception error)) {
	                stack.Pop();
	                if (error != null) throw error;
	                continue;
	            }
	            if (current is IEnumerator nested)
	                stack.Push(nested);
	        }
	    }

	    /// <summary>True while the enumerator has more work. False when it finished or threw.</summary>
	    static bool StepNested(IEnumerator routine, out object current, out Exception error) {
	        try {
	            if (!routine.MoveNext()) {
	                current = null;
	                error = null;
	                return false;
	            }
	            current = routine.Current;
	            error = null;
	            return true;
	        } catch (Exception e) {
	            current = null;
	            error = e;
	            return false;
	        }
	    }

	    static void ShowImportStatus(string text) {
	        Viewport_StatusText.instance?.ShowStatusText(text, false, 30f, true);
	    }

	    static PostProcessSteps ImportSteps() {
	        // CalculateTangentSpace is omitted: ConvertMesh always calls RecalculateTangents, so the
	        // native tangent pass was a full extra walk of every vertex on large files.
	        return PostProcessSteps.Triangulate |
	               PostProcessSteps.GenerateSmoothNormals |
	               PostProcessSteps.MakeLeftHanded |  // Converts to Unity coords
	               // PostProcessSteps.FlipUVs |         // REMOVED: Unity UV is already bottom-left. Flipping makes them top-left (upside down).
	               PostProcessSteps.FlipWindingOrder |// prevents inverted normals
	               PostProcessSteps.JoinIdenticalVertices;
	    }

	    static void ConfigureImporter(AssimpContext importer, string filePath) {
	        importer.SetConfig(new NormalSmoothingAngleConfig(66.0f));
	        // Cameras, lights, and animation stacks are unused here. A distant light or camera in the
	        // FBX also inflates fit-to-volume bounds (scaleWasTooLarge_duringImport).
	        if (string.Equals(Path.GetExtension(filePath), ".fbx", StringComparison.OrdinalIgnoreCase)) {
	            importer.SetConfig(new FBXImportCamerasConfig(false));
	            importer.SetConfig(new FBXImportLightsConfig(false));
	            importer.SetConfig(new FBXImportAnimationsConfig(false));
	            // Blender writes rotation/scaling offsets as extra pivot nodes. Leaving them on
	            // (Assimp default) stacked those offsets on top of the object TRS, so multi-select
	            // imports landed sibling meshes away from each other.
	            importer.SetConfig(new FBXPreservePivotsConfig(false));
	        }
	    }

	    static int CountMeshRefs(Node node) {
	        if (node == null) return 0;
	        int count = node.HasMeshes ? node.MeshIndices.Count : 0;
	        if (!node.HasChildren) return count;
	        for (int i = 0; i < node.Children.Count; i++)
	            count += CountMeshRefs(node.Children[i]);
	        return count;
	    }

	    IEnumerator BuildHierarchy(Scene scene, string fileName, int meshRefs,
	        Action<GameObject> setRoot, Action<int, int> setCounts, Action<string> setError) {
	        var rootObject = new GameObject(Path.GetFileNameWithoutExtension(fileName));
	        setRoot(rootObject);
	        int builtMeshes = 0;
	        int builtVerts = 0;
	        var walk = ProcessNode(scene.RootNode, scene, rootObject.transform, fileName, meshRefs,
	            () => builtMeshes, v => { builtMeshes++; builtVerts += v; });
	        while (true) {
	            if (!StepNested(walk, out object current, out Exception error)) {
	                if (error != null) {
	                    setError(error.Message);
	                    yield break;
	                }
	                break;
	            }
	            yield return current;
	        }
	        setCounts(builtMeshes, builtVerts);
	    }

	    private IEnumerator ProcessNode(Node node, Scene scene, Transform parentTransform,
	        string fileName, int meshRefs, Func<int> meshesSoFar, Action<int> countMesh)
	    {
	        GameObject nodeObject = new GameObject(node.Name);
	        nodeObject.transform.SetParent(parentTransform, false);

        // Handle System.Numerics Matrix Decomposition
        SysMatrix4x4 sysMat = node.Transform;
        sysMat = SysMatrix4x4.Transpose(sysMat); // Fix for memory layout mismatch (Row-Major vs Column-Vector)

        ApplyNodeTransform(nodeObject.transform, sysMat);
        // Vertices go through MapImportedUnityVertex. Node TRS used to stay in Assimp/Unity space,
        // so two Blender objects that were rotated relative to each other came in on the wrong axes
        // whenever the GO basis was not identity.
        ApplyImportedAxisBasisToLocalTransform(nodeObject.transform, _axisBasis);

	        if (node.HasMeshes)
	        {
	            foreach (int meshIndex in node.MeshIndices)
	            {
	                var assimpMesh = scene.Meshes[meshIndex];
	                GameObject meshObj = new GameObject(assimpMesh.Name ?? $"Mesh_{meshIndex}");
	                meshObj.transform.SetParent(nodeObject.transform, false);

	                int soFar = meshesSoFar();
	                ShowImportStatus("Converting " + fileName + "  mesh " + (soFar + 1) + "/" + Mathf.Max(1, meshRefs)
	                    + "  (" + assimpMesh.VertexCount.ToString("N0") + " verts)");
	                yield return null;

	                var mf = meshObj.AddComponent<MeshFilter>();
	                var mr = meshObj.AddComponent<MeshRenderer>();

	                UnityMesh uMesh = ConvertMesh(assimpMesh, tangents: false);
	                mf.sharedMesh = uMesh;
	                countMesh(assimpMesh.VertexCount);

	                if (assimpMesh.MaterialIndex >= 0 && assimpMesh.MaterialIndex < scene.MaterialCount)
	                {
	                    mr.sharedMaterial = ConvertMaterial(
		                    scene.Materials[assimpMesh.MaterialIndex], scene, assimpMesh.MaterialIndex);
	                }

	                if (assimpMesh.HasNormals && assimpMesh.HasTextureCoords(0)) {
	                    ShowImportStatus("Building tangents  " + fileName + "  mesh " + (soFar + 1) + "/" + Mathf.Max(1, meshRefs));
	                    yield return null;
	                    uMesh.RecalculateTangents();
	                }
	            }
	        }

	        if (node.HasChildren)
	        {
	            for (int c = 0; c < node.Children.Count; c++) {
	                var childWalk = ProcessNode(node.Children[c], scene, nodeObject.transform, fileName, meshRefs, meshesSoFar, countMesh);
	                while (true) {
	                    if (!StepNested(childWalk, out object current, out Exception error)) {
	                        if (error != null) throw error;
	                        break;
	                    }
	                    yield return current;
	                }
	            }
	        }
	    }

	    /// <summary>
    /// Apply an Assimp node matrix (already transposed into the System.Numerics row convention)
    /// to a Unity transform. Matrix4x4.Decompose returns false on some legal node matrices —
    /// mirrored parts (negative determinant, how DCCs express "mirrored duplicate" geometry) and
    /// degenerate axes — and previously NOTHING was applied then, stranding that part at the
    /// origin while its siblings placed correctly (multi-object imports looking misaligned).
    /// On failure we extract TRS manually: translation is always honoured, and a mirrored basis
    /// keeps a negative scale so the part still mirrors instead of collapsing to identity.
    /// </summary>
    public static void ApplyNodeTransform(Transform nodeTransform, SysMatrix4x4 m)
    {
        if (SysMatrix4x4.Decompose(m, out SysVector3 s, out SysQuaternion r, out SysVector3 p))
        {
            nodeTransform.localPosition = new UnityVec3(p.X, p.Y, p.Z);
            nodeTransform.localRotation = new UnityQuat(r.X, r.Y, r.Z, r.W);
            nodeTransform.localScale    = new UnityVec3(s.X, s.Y, s.Z);
            return;
        }
        DecomposeNodeMatrixManual(m, out UnityVec3 pos, out UnityQuat rot, out UnityVec3 scale);
        nodeTransform.localPosition = pos;
        nodeTransform.localRotation = rot;
        nodeTransform.localScale    = scale;
    }

    /// <summary>
    /// Apply the same import-axis map used on vertices to a node's local TRS. Assimp already
    /// converted FBX (right-handed Y-up) to Unity (left-handed Y-up) via MakeLeftHanded; this
    /// undoes the user's GO export basis so object locations/rotations stay consistent with
    /// the remapped mesh.
    /// </summary>
    /// <remarks>
    /// The map P must be applied as a conjugate on each local matrix (P L P^-1). Mapping
    /// translation with P and rebuilding rotation via LookRotation(P*fwd, P*up) is not
    /// equivalent when P reflects (odd axis order). LookRotation forces a right-handed frame
    /// and breaks parent∘child, so a second selected object lands offset while the first
    /// stays put.
    /// </remarks>
    public static void ApplyImportedAxisBasisToLocalTransform(Transform nodeTransform, ExportAxisSettings.Basis basis)
    {
        if (nodeTransform == null || basis.IsDefault) return;

        Matrix4x4 P = LinearMapOfImportedBasis(basis);
        Matrix4x4 Pinv = P.inverse;
        nodeTransform.localPosition = P.MultiplyPoint3x4(nodeTransform.localPosition);
        nodeTransform.localScale = basis.MapImportedUnityVertex(nodeTransform.localScale);

        Matrix4x4 R = Matrix4x4.Rotate(nodeTransform.localRotation);
        Matrix4x4 Rp = P * R * Pinv;
        nodeTransform.localRotation = Rp.rotation;
    }

    /// <summary>3×3 of <see cref="ExportAxisSettings.Basis.MapImportedUnityVertex"/> as a Unity matrix.</summary>
    public static Matrix4x4 LinearMapOfImportedBasis(ExportAxisSettings.Basis basis) {
        UnityVec3 x = basis.MapImportedUnityVertex(UnityVec3.right);
        UnityVec3 y = basis.MapImportedUnityVertex(UnityVec3.up);
        UnityVec3 z = basis.MapImportedUnityVertex(UnityVec3.forward);
        var m = Matrix4x4.identity;
        m.SetColumn(0, new Vector4(x.x, x.y, x.z, 0f));
        m.SetColumn(1, new Vector4(y.x, y.y, y.z, 0f));
        m.SetColumn(2, new Vector4(z.x, z.y, z.z, 0f));
        return m;
    }

    /// <summary>
    /// Deterministic TRS extraction for node matrices Decompose refuses. In the System.Numerics
    /// row convention the basis images are the ROWS and translation is M41..M43; Unity uses the
    /// column convention where basis images are COLUMNS — so Unity's local X/Y/Z axes equal these
    /// rows. Deterministic across Mono/CoreCLR/IL2CPP (Decompose differs between them).
    /// </summary>
    public static void DecomposeNodeMatrixManual(SysMatrix4x4 m,
        out UnityVec3 pos, out UnityQuat rot, out UnityVec3 scale)
    {
        pos = new UnityVec3(m.M41, m.M42, m.M43);

        var xAxis = new UnityVec3(m.M11, m.M12, m.M13);
        var yAxis = new UnityVec3(m.M21, m.M22, m.M23);
        var zAxis = new UnityVec3(m.M31, m.M32, m.M33);

        float sx = xAxis.magnitude;
        float sy = yAxis.magnitude;
        float sz = zAxis.magnitude;

        // det < 0 means a mirrored node. Keep the mirror on one axis (Unity renders negative-scale
        // objects with reversed winding, so the part mirrors instead of jumping to the origin).
        float det = UnityVec3.Dot(xAxis, UnityVec3.Cross(yAxis, zAxis));
        if (det < 0f) { sx = -sx; xAxis = -xAxis; }

        scale = new UnityVec3(sx, sy, sz);

        const float eps = 1e-12f;
        if (sx*sx > eps && sy*sy > eps && sz*sz > eps)
        {
            // Unity rotation columns are the basis images; those are our rows.
            rot = UnityQuat.LookRotation(zAxis / sz, yAxis / sy);
        }
        else
        {
            rot = UnityQuat.identity;
        }
    }

    private UnityMesh ConvertMesh(Assimp.Mesh aMesh, bool tangents = true)
	    {
	        UnityMesh uMesh = new UnityMesh();
	        uMesh.name = aMesh.Name;

	        int count = aMesh.VertexCount;
	        // Support large meshes. Index format must be set before any vertex data.
	        if (count > 65000)
	            uMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;

	        bool remapAxes = !_axisBasis.IsDefault;

	        var verts = new UnityVec3[count];
	        var srcVerts = aMesh.Vertices;
	        for (int i = 0; i < count; i++) {
	            var v = srcVerts[i];
	            verts[i] = remapAxes
	                ? _axisBasis.MapImportedUnityVertex(new UnityVec3(v.X, v.Y, v.Z))
	                : new UnityVec3(v.X, v.Y, v.Z);
	        }
	        uMesh.SetVertices(verts);

	        if (aMesh.HasNormals)
	        {
	            var norms = new UnityVec3[count];
	            var srcNorms = aMesh.Normals;
	            int nCount = srcNorms.Count;
	            // Signed axis permutations are orthogonal, so directions remap exactly like positions.
	            for (int i = 0; i < count && i < nCount; i++) {
	                var n = srcNorms[i];
	                norms[i] = remapAxes
	                    ? _axisBasis.MapImportedUnityVertex(new UnityVec3(n.X, n.Y, n.Z))
	                    : new UnityVec3(n.X, n.Y, n.Z);
	            }
	            uMesh.SetNormals(norms);
	        }

	        if (aMesh.HasTextureCoords(0))
	        {
	            var uvs = new UnityVec2[count];
	            var srcUv = aMesh.TextureCoordinateChannels[0];
	            int uvCount = srcUv.Count;
	            for (int i = 0; i < count && i < uvCount; i++) {
	                var uv = srcUv[i];
	                uvs[i] = new UnityVec2(uv.X, uv.Y);
	            }
	            uMesh.SetUVs(0, uvs);
	        }

	        // A handedness-flipping basis mirrors the geometry, so winding must flip back or every
	        // imported face ends up inside-out. Mirrors the same parity rule the writers apply.
	        bool reverseWinding = remapAxes && _axisBasis.FlipsHandedness;
	        var faces = aMesh.Faces;
	        int triCount = 0;
	        for (int f = 0; f < faces.Count; f++) {
	            if (faces[f].IndexCount == 3) triCount++;
	        }
	        var indices = new int[triCount * 3];
	        int w = 0;
	        for (int f = 0; f < faces.Count; f++)
	        {
	            var face = faces[f];
	            if (face.IndexCount != 3) continue;
	            indices[w++] = face.Indices[reverseWinding ? 2 : 0];
	            indices[w++] = face.Indices[1];
	            indices[w++] = face.Indices[reverseWinding ? 0 : 2];
	        }
	        uMesh.SetTriangles(indices, 0);

	        uMesh.RecalculateBounds();
	        if (tangents && aMesh.HasNormals && aMesh.HasTextureCoords(0))
	            uMesh.RecalculateTangents();
	        return uMesh;
	    }

	    /// <summary>Get a shader suitable for imported materials. "Standard" is built-in only; use fallbacks for URP or when stripped.</summary>
	    private static Shader GetDefaultLitShader()
	    {
	        Shader s = Shader.Find("Standard");
	        if (s != null) return s;
	        s = Shader.Find("Universal Render Pipeline/Lit");
	        if (s != null) return s;
	        s = Shader.Find("Shader Graphs/Lit");
	        if (s != null) return s;
	        s = Shader.Find("Unlit/Texture");
	        if (s != null) return s;
	        return Shader.Find("Hidden/InternalErrorShader"); // Unity built-in, always present
	    }

	    private UnityMat ConvertMaterial(Assimp.Material aMat, Scene scene, int materialIndex)
	    {
	        // Key by index, not name: Blender multi-select often exports several materials all
	        // called "Material" (or empty). Caching by name made every part share the first texture.
	        if (_loadedMaterials.TryGetValue(materialIndex, out UnityMat existing) && existing != null)
		        return existing;

	        Shader shader = GetDefaultLitShader();
	        UnityMat mat = new UnityMat(shader);
	        mat.name = string.IsNullOrEmpty(aMat.Name) ? ("mat_" + materialIndex) : aMat.Name;

	        // Albedo
	        if (aMat.HasTextureDiffuse)
	            AssignTexture(mat, "_MainTex", aMat.TextureDiffuse, scene, allowAlbedoSiblingFallback: true, materialName: mat.name);

	        // Bump/Normal
	        if (aMat.HasTextureNormal)
	        {
	            AssignTexture(mat, "_BumpMap", aMat.TextureNormal, scene, allowAlbedoSiblingFallback: false, materialName: mat.name);
	            mat.EnableKeyword("_NORMALMAP");
	        }

	        _loadedMaterials[materialIndex] = mat;
	        return mat;
	    }

	    private void AssignTexture(UnityMat mat, string property, TextureSlot texSlot, Scene scene,
		    bool allowAlbedoSiblingFallback = false, string materialName = null)
	    {
	        string path = texSlot.FilePath;
	        Texture2D tex = null;

	        if (string.IsNullOrEmpty(path))
	            return;

	        // Handle Embedded textures (Files named "*0", "*1", etc)
	        if (path.StartsWith("*"))
	        {
	            if (int.TryParse(path.Substring(1), out int index) && index < scene.TextureCount)
	            {
	                var embeddedTex = scene.Textures[index];
	                if (embeddedTex.IsCompressed)
	                {
	                    tex = new Texture2D(2, 2);
	                    if (embeddedTex.CompressedData == null || !tex.LoadImage(embeddedTex.CompressedData)) {
	                        UnityEngine.Object.DestroyImmediate(tex);
	                        tex = null;
	                    }
	                }
	                else
	                {
	                    UnityEngine.Debug.LogWarning("Uncompressed embedded texture handling not fully implemented in this snippet.");
	                }
	            }
	        }
	        else
	        {
	            // Handle External textures
	            tex = LoadExternalTexture(path, allowAlbedoSiblingFallback, materialName);
	        }

	        if (tex != null)
	        {
	            if (string.IsNullOrEmpty(tex.name))
		            tex.name = Path.GetFileNameWithoutExtension(path);
	            mat.SetTexture(property, tex);
	        }
	    }

	    private Texture2D LoadExternalTexture(string relativePath, bool allowAlbedoSiblingFallback = false,
		    string materialName = null)
	    {
	        if (string.IsNullOrEmpty(relativePath)) return null;
	        string fname = Path.GetFileName(relativePath);
	        string fullPath = Path.Combine(_baseDirectory, relativePath);
	        // Cache by the resolved file, not the FBX-relative string: two materials both named
	        // "Image.png" in different .fbm paths used to share the first object's pixels.
        
	        // Try to fix path separators
	        if (!File.Exists(fullPath)) 
	            fullPath = Path.Combine(_baseDirectory, fname);
	        if (!File.Exists(fullPath) && !string.IsNullOrEmpty(_sourceFilePath)) {
		        string stem = Path.GetFileNameWithoutExtension(_sourceFilePath);
		        string fbm = Path.Combine(_baseDirectory, stem + ".fbm");
		        if (Directory.Exists(fbm))
			        fullPath = Path.Combine(fbm, fname);
		        // Only albedo may fall back to a sibling PNG — bump/normal must not steal it.
		        // Prefer a per-object sidecar (<stem>__<name>.png) so multi-select parts do not all
		        // inherit the first mesh's handshake map.
		        if (!File.Exists(fullPath) && allowAlbedoSiblingFallback) {
			        string named = ModelsHandler3D_ImportHelper.FindNamedExchangeAlbedo(
				        _baseDirectory, stem, materialName);
			        if (!string.IsNullOrEmpty(named) && File.Exists(named))
				        fullPath = named;
			        else if (!ModelsHandler3D_ImportHelper.HasPerObjectExchangeSidecars(_baseDirectory, stem)) {
				        string[] exts = { ".png", ".jpg", ".jpeg", ".tga" };
				        foreach (string ext in exts) {
					        string sib = Path.Combine(_baseDirectory, stem + ext);
					        if (File.Exists(sib)) {
						        fullPath = sib;
						        break;
					        }
				        }
			        }
		        }
	        }

	        if (File.Exists(fullPath))
	        {
		        string cacheKey = Path.GetFullPath(fullPath);
		        if (_loadedTextures.TryGetValue(cacheKey, out Texture2D cached) && cached != null)
			        return cached;
	            byte[] bytes;
	            try { bytes = File.ReadAllBytes(fullPath); }
	            catch { return null; }
	            Texture2D t = new Texture2D(2, 2);
	            if (!t.LoadImage(bytes)) {
	                UnityEngine.Object.DestroyImmediate(t);
	                return null;
	            }
		        t.name = Path.GetFileNameWithoutExtension(fullPath);
		        _loadedTextures[cacheKey] = t;
	            return t;
	        }
	        return null;
	    }
	}
}//end namespace
