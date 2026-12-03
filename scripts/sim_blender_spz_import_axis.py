"""Simulate two Blender objects through FBX export + Assimp + SPZ node apply.

Blender A: identity at origin. Local +X vertex -> world (1,0,0).
Blender B: translate (2,0,0), rot 90 deg about Z. Local +X -> world (2,1,0).

Expected Unity (Y-up from Z-up via (x,z,-y), then MakeLeftHanded z*=-1):
  A origin (0,0,0), A +X -> (1,0,0)
  B origin (2,0,0), B +X -> (2,0,1)
"""
from __future__ import annotations

import math
import numpy as np

np.set_printoptions(precision=4, suppress=True)


def mat4(m3=None, t=(0, 0, 0)):
    M = np.eye(4)
    if m3 is not None:
        M[:3, :3] = m3
    M[:3, 3] = t
    return M


def rot_z(deg):
    a = math.radians(deg)
    c, s = math.cos(a), math.sin(a)
    return np.array([[c, -s, 0], [s, c, 0], [0, 0, 1]], float)


# Blender axis_conversion(to_forward='-Z', to_up='Y') for default Blender (forward -Y, up Z):
# column-vector: (x,y,z) -> (x, z, -y)
G = mat4(np.array([[1, 0, 0], [0, 0, 1], [0, -1, 0]], float))
Ginv = np.linalg.inv(G)


def make_left_handed(M):
    """Assimp MakeLeftHandedProcess::ProcessNode on an aiMatrix4x4.

    Assimp layout is row-major named a1..d4; we store column-vector math as numpy
    M[row, col] with translation in M[:3,3] (4th column) == Assimp a4,b4,c4.
    Negate third row (c1..c4), then negate third column (a3,b3,c3,d3).
    """
    R = M.copy()
    R[2, :] *= -1  # third row
    R[:, 2] *= -1  # third column
    return R


def lh_point(p):
    q = np.array(p, float)
    q[2] *= -1
    return q


def apply_G_point(p):
    v = np.array([p[0], p[1], p[2], 1.0])
    w = G @ v
    return w[:3]


def decompose_unity_after_transpose(M_assimp_col):
    """SPZ: Transpose then take translation from Numerics fourth ROW.

    After numpy column-vector M is stored in Assimp (translation col 3),
    System.Numerics mapping of the same 16 floats: if we interpret numpy as
    row-major dump, Transpose swaps to Numerics translation in M41.
    Equivalently: Unity TRS from Transposed(M).
    """
    T = M_assimp_col.T
    pos = T[3, :3]  # if T is row-major dump... 
    # Wait. Numpy M is column-vector: M[i,j] is row i col j, translation M[0:3,3].
    # Assimp a1=M00, a2=M01, a3=M02, a4=M03 (first ROW of numpy = first row of column-vector matrix).
    # System.Numerics M11=a1, M12=a2, M13=a3, M14=a4, M41=d1=M[3,0].
    # Transpose in Numerics: new M41 = old M14 = a4 = numpy M[0,3] = tx. Good.
    # After transpose, Numerics translation is original 4th column = correct translation.
    # Rotation: Numerics after transpose is numpy M (column-vector) written as rows...
    # ApplyNodeTransform uses Decompose on transposed matrix.
    # Unity localToWorld * v = R * v + t with R from quaternion of transposed M.
    # The 3x3 of transposed numpy M is M.T[:3,:3] = (M[:3,:3]).T so rotation is TRANSPOSED
    # relative to Assimp column-vector rotation — i.e. inverted for orthonormal R.
    R = T[:3, :3]
    t = T[:3, 3]
    # After SysMatrix4x4.Transpose of a column-vector matrix stored in Numerics:
    # I'll compute both interpretations in the report.
    return t, R


def unity_from_assimp_transpose(M):
    """Faithful to AssimpLoader: sysMat = Transpose(node.Transform).

    If node.Transform is filled from Assimp column-vector as Numerics (M11=a1...),
    Transpose makes Unity rotation = Assimp 3x3 (not transposed) and translation
    from original a4,b4,c4.

    Mapping Assimp a1=M[0,0] ... a4=M[0,3], d1=M[3,0], d4=M[3,3].
    Numerics before transpose: translation M41=d1=M[3,0] which is 0 for affine.
    After Transpose: M41=a4=M[0,3]=tx. Rotation Numerics 3x3 = Assimp 3x3 = numpy 3x3.
    So Unity R = M[:3,:3], t = M[:3,3]. TRANSPOSE RESTORES column-vector TRS into Unity.
    """
    return M[:3, 3], M[:3, :3]


def unity_without_transpose(M):
    """If we skipped Transpose: Numerics t = M[3,:3] (bottom row) = typically 0;
    rotation = numpy rows as... would be wrong translation.
    """
    return M[3, :3], M[:3, :3]


def world_from_locals(locals_Rt):
    """Compose parent*child*... Unity column-vector: W = L0 @ L1 @ ..."""
    W = np.eye(4)
    for t, R in locals_Rt:
        L = mat4(R, t)
        W = W @ L
    return W


def xform_point(W, p):
    v = np.array([p[0], p[1], p[2], 1.0])
    return (W @ v)[:3]


def rel_err(a, b):
    return float(np.linalg.norm(np.asarray(a) - np.asarray(b)))


# --- scene ---
A_local = mat4()  # identity
B_local = mat4(rot_z(90), (2, 0, 0))
# After parent to identity empty, matrix_local == world
A_world = A_local
B_world = B_local
vert = np.array([1.0, 0.0, 0.0])

A_vert_world_bl = xform_point(A_world, vert)
B_vert_world_bl = xform_point(B_world, vert)
A_orig_bl = A_world[:3, 3]
B_orig_bl = B_world[:3, 3]

expected_A_o = lh_point(apply_G_point(A_orig_bl))
expected_B_o = lh_point(apply_G_point(B_orig_bl))
expected_A_v = lh_point(apply_G_point(A_vert_world_bl))
expected_B_v = lh_point(apply_G_point(B_vert_world_bl))

print("=== Expected Unity (G then LH on world points) ===")
print("A origin", expected_A_o, "A +X", expected_A_v)
print("B origin", expected_B_o, "B +X", expected_B_v)
print("B-A origin", expected_B_o - expected_A_o)


def eval_pipeline(name, parent_M, childA_M, childB_M, vert_local=vert, apply_lh_nodes=True, apply_lh_verts=True,
                  unity_map=unity_from_assimp_transpose):
    """parent_M / child*_M are FBX local matrices (column-vector) before MakeLeftHanded."""
    p, a, b = parent_M.copy(), childA_M.copy(), childB_M.copy()
    if apply_lh_nodes:
        p, a, b = make_left_handed(p), make_left_handed(a), make_left_handed(b)
    pt, pR = unity_map(p)
    at, aR = unity_map(a)
    bt, bR = unity_map(b)
    WA = world_from_locals([(pt, pR), (at, aR)])
    WB = world_from_locals([(pt, pR), (bt, bR)])
    vl = lh_point(vert_local) if apply_lh_verts else vert_local
    Ao = xform_point(WA, np.zeros(3))
    Bo = xform_point(WB, np.zeros(3))
    Av = xform_point(WA, vl)
    Bv = xform_point(WB, vl)
    e = {
        "A_origin": rel_err(Ao, expected_A_o),
        "B_origin": rel_err(Bo, expected_B_o),
        "A_+X": rel_err(Av, expected_A_v),
        "B_+X": rel_err(Bv, expected_B_v),
        "rel_origin": rel_err(Bo - Ao, expected_B_o - expected_A_o),
        "rel_+X": rel_err(Bv - Av, expected_B_v - expected_A_v),
    }
    ok = all(v < 1e-6 for v in e.values())
    print(f"\n=== {name} {'PASS' if ok else 'FAIL'} ===")
    print("  A origin", Ao, "A +X", Av)
    print("  B origin", Bo, "B +X", Bv)
    print("  errors", e)
    return ok, e


# Blender fbx_object_matrix with identity parent in export set, bake=False:
# parent is_global True: M = G @ I = G
# child is_global False, bake False: M = matrix_local = blender world (no G)
parent_fbx = G
childA_fbx = A_world
childB_fbx = B_world

results = {}

results["P1 parent-empty bake=off + Transpose (CURRENT)"] = eval_pipeline(
    "P1 parent-empty bake=off + Transpose (CURRENT)",
    parent_fbx, childA_fbx, childB_fbx,
    unity_map=unity_from_assimp_transpose)

results["P2 parent-empty bake=off NO Transpose"] = eval_pipeline(
    "P2 parent-empty bake=off NO Transpose",
    parent_fbx, childA_fbx, childB_fbx,
    unity_map=unity_without_transpose)

# Unparented: each is_global, M = G @ world. Dummy parent identity.
# Unity: RootNode I * child
I = np.eye(4)
results["P3 unparented each G@world + Transpose"] = eval_pipeline(
    "P3 unparented each G@world + Transpose",
    I, G @ A_world, G @ B_world)

results["P4 unparented each G@world NO Transpose"] = eval_pipeline(
    "P4 unparented each G@world NO Transpose",
    I, G @ A_world, G @ B_world, unity_map=unity_without_transpose)

# Bake on parent empty: child M = G @ world @ Ginv, verts * G
# Combined world = parent_fbx * child = G * (G world Ginv) wait parent is_global G,
# child bake sandwich...
# Recalc bake with parent empty identity blender:
# parent bake True, is_global True:
#   matrix = I @ Ginv = Ginv, then is_global: G @ Ginv = I
# child bake, not is_global, parent.use_bake:
#   matrix = parent.matrix_local @ child_local = I @ world
#   par_mat = parent fbx local_space True:
#     is_global False, bake: I @ Ginv = Ginv
#   matrix = G @ world
#   then child bake: G @ world @ Ginv
#   is_global False
# parent fbx for Unity hierarchy is I (after bake+global)
# child fbx = G @ world @ Ginv
# verts * G, LH verts
# Unity world child = I * (G world Ginv) * (G * v_local) = G * world * v  then LH

def eval_bake():
    parent_M = I  # G @ Ginv
    childA_M = G @ A_world @ Ginv
    childB_M = G @ B_world @ Ginv
    # vertices already * G in object space, then LH
    vA = apply_G_point(vert)
    vB = apply_G_point(vert)
    p, a, b = make_left_handed(parent_M), make_left_handed(childA_M), make_left_handed(childB_M)
    pt, pR = unity_from_assimp_transpose(p)
    at, aR = unity_from_assimp_transpose(a)
    bt, bR = unity_from_assimp_transpose(b)
    WA = world_from_locals([(pt, pR), (at, aR)])
    WB = world_from_locals([(pt, pR), (bt, bR)])
    Av = xform_point(WA, lh_point(vA))
    Bv = xform_point(WB, lh_point(vB))
    Ao = xform_point(WA, np.zeros(3))
    Bo = xform_point(WB, np.zeros(3))
    e = {
        "A_origin": rel_err(Ao, expected_A_o),
        "B_origin": rel_err(Bo, expected_B_o),
        "A_+X": rel_err(Av, expected_A_v),
        "B_+X": rel_err(Bv, expected_B_v),
        "rel_origin": rel_err(Bo - Ao, expected_B_o - expected_A_o),
        "rel_+X": rel_err(Bv - Av, expected_B_v - expected_A_v),
    }
    ok = all(v < 1e-6 for v in e.values())
    print(f"\n=== P5 bake=on parent-empty + Transpose {'PASS' if ok else 'FAIL'} ===")
    print("  A origin", Ao, "A +X", Av)
    print("  B origin", Bo, "B +X", Bv)
    print("  errors", e)
    return ok, e

results["P5 bake=on parent-empty + Transpose"] = eval_bake()

# P6: bake world into verts, identity TRS, only LH on verts, objects at origin
# Then relative is in vertex data. Origins both 0 — FAIL vs expected origins
# unless we accept origins at 0. Check relative vertex.

def eval_apply_world():
    vA = lh_point(apply_G_point(A_vert_world_bl))
    vB = lh_point(apply_G_point(B_vert_world_bl))
    e = {
        "A_+X": rel_err(vA, expected_A_v),
        "B_+X": rel_err(vB, expected_B_v),
        "rel_+X": rel_err(vB - vA, expected_B_v - expected_A_v),
    }
    ok = all(v < 1e-6 for v in e.values())
    print(f"\n=== P6 apply-world-to-verts identity TRS {'PASS' if ok else 'FAIL'} ===")
    print("  A +X", vA, "B +X", vB, "errors", e)
    return ok, e

results["P6 apply-world-to-verts"] = eval_apply_world()

# P7: current but ApplyImportedAxisBasis default no-op — same as P1

# P8: children also get G (if someone wrongly is_global on children) + parent G
results["P8 DOUBLE G on children + parent G + Transpose"] = eval_pipeline(
    "P8 DOUBLE G (parent G and child G@world) + Transpose",
    G, G @ A_world, G @ B_world)

# P9: Assimp FBXConverter::correctRootTransform RootNode *= diag(UnitScaleFactor)
# with Y-up/-Z header (identity permutation) and UnitScaleFactor=100.
S100 = mat4(np.eye(3) * 100.0)
results["P9 RootNode *100 + P1 locals + Transpose"] = eval_pipeline(
    "P9 RootNode scale100 * parent G * children blender",
    S100 @ G, A_world, B_world)

def map_imported_xzy(p):
    """ExportAxisSettings.MapImportedUnityVertex for Order=XZY, no flips.
    standard=(x,z,y); MapInput XZY swaps yz again: (x,y,z); then (x,z,y).
    Net: (x,z,y) — Unity Y/Z swap on every local vector.
    """
    return np.array([p[0], p[2], p[1]], float)


def look_rotation(fwd, up):
    f = fwd / np.linalg.norm(fwd)
    u0 = up / np.linalg.norm(up)
    r = np.cross(u0, f)
    r = r / np.linalg.norm(r)
    u = np.cross(f, r)
    # Unity column-vector: columns are right, up, forward
    return np.column_stack([r, u, f])


def apply_basis_to_local(t, R, mapv):
    t2 = mapv(t)
    fwd = R @ np.array([0.0, 0.0, 1.0])
    up = R @ np.array([0.0, 1.0, 0.0])
    R2 = look_rotation(mapv(fwd), mapv(up))
    return t2, R2


def eval_per_node_basis():
    p, a, b = make_left_handed(G), make_left_handed(A_world), make_left_handed(B_world)
    pt, pR = unity_from_assimp_transpose(p)
    at, aR = unity_from_assimp_transpose(a)
    bt, bR = unity_from_assimp_transpose(b)
    pt, pR = apply_basis_to_local(pt, pR, map_imported_xzy)
    at, aR = apply_basis_to_local(at, aR, map_imported_xzy)
    bt, bR = apply_basis_to_local(bt, bR, map_imported_xzy)
    WA = world_from_locals([(pt, pR), (at, aR)])
    WB = world_from_locals([(pt, pR), (bt, bR)])
    vl = lh_point(map_imported_xzy(vert))  # ConvertMesh also remaps verts when non-default
    Ao = xform_point(WA, np.zeros(3))
    Bo = xform_point(WB, np.zeros(3))
    Av = xform_point(WA, vl)
    Bv = xform_point(WB, vl)
    e = {
        "A_origin": rel_err(Ao, expected_A_o),
        "B_origin": rel_err(Bo, expected_B_o),
        "A_+X": rel_err(Av, expected_A_v),
        "B_+X": rel_err(Bv, expected_B_v),
        "rel_origin": rel_err(Bo - Ao, expected_B_o - expected_A_o),
        "rel_+X": rel_err(Bv - Av, expected_B_v - expected_A_v),
    }
    ok = all(v < 1e-6 for v in e.values())
    print(f"\n=== P10 per-node XZY basis on P1 locals {'PASS' if ok else 'FAIL'} ===")
    print("  A origin", Ao, "A +X", Av)
    print("  B origin", Bo, "B +X", Bv)
    print("  errors", e)
    return ok, e

results["P10 per-node XZY ApplyImportedAxisBasis"] = eval_per_node_basis()

# P11: default MapImportedUnityVertex is identity (yz swap twice). Same as P1.
def map_imported_xyz(p):
    standard = np.array([p[0], p[2], p[1]], float)
    undone = standard  # XYZ MapInput
    return np.array([undone[0], undone[2], undone[1]], float)

def eval_default_basis_applied_anyway():
    p, a, b = make_left_handed(G), make_left_handed(A_world), make_left_handed(B_world)
    locals_ = [unity_from_assimp_transpose(m) for m in (p, a, b)]
    mapped = [apply_basis_to_local(t, R, map_imported_xyz) for t, R in locals_]
    WA = world_from_locals(mapped[:1] + mapped[1:2])
    WB = world_from_locals(mapped[:1] + mapped[2:3])
    vl = lh_point(vert)
    Ao = xform_point(WA, np.zeros(3))
    Bo = xform_point(WB, np.zeros(3))
    Av = xform_point(WA, vl)
    Bv = xform_point(WB, vl)
    e = {
        "A_origin": rel_err(Ao, expected_A_o),
        "B_origin": rel_err(Bo, expected_B_o),
        "A_+X": rel_err(Av, expected_A_v),
        "B_+X": rel_err(Bv, expected_B_v),
        "rel_origin": rel_err(Bo - Ao, expected_B_o - expected_A_o),
        "rel_+X": rel_err(Bv - Av, expected_B_v - expected_A_v),
    }
    ok = all(v < 1e-6 for v in e.values())
    print(f"\n=== P11 default basis applied to every local (should be identity) {'PASS' if ok else 'FAIL'} ===")
    print("  A origin", Ao, "A +X", Av)
    print("  B origin", Bo, "B +X", Bv)
    print("  errors", e)
    return ok, e

results["P11 default basis on every local"] = eval_default_basis_applied_anyway()

# P12: bake ON + verts *G AND nodes is_global G@world (sandwich skipped) — double G on verts
def eval_bake_without_sandwich():
    parent_M = make_left_handed(I)
    childA_M = make_left_handed(G @ A_world)
    childB_M = make_left_handed(G @ B_world)
    pt, pR = unity_from_assimp_transpose(parent_M)
    at, aR = unity_from_assimp_transpose(childA_M)
    bt, bR = unity_from_assimp_transpose(childB_M)
    WA = world_from_locals([(pt, pR), (at, aR)])
    WB = world_from_locals([(pt, pR), (bt, bR)])
    vG = lh_point(apply_G_point(vert))
    Ao = xform_point(WA, np.zeros(3))
    Bo = xform_point(WB, np.zeros(3))
    Av = xform_point(WA, vG)
    Bv = xform_point(WB, vG)
    e = {
        "A_origin": rel_err(Ao, expected_A_o),
        "B_origin": rel_err(Bo, expected_B_o),
        "A_+X": rel_err(Av, expected_A_v),
        "B_+X": rel_err(Bv, expected_B_v),
        "rel_origin": rel_err(Bo - Ao, expected_B_o - expected_A_o),
        "rel_+X": rel_err(Bv - Av, expected_B_v - expected_A_v),
    }
    ok = all(v < 1e-6 for v in e.values())
    print(f"\n=== P12 bake verts*G AND node G@world (no sandwich) {'PASS' if ok else 'FAIL'} ===")
    print("  A origin", Ao, "A +X", Av)
    print("  B origin", Bo, "B +X", Bv)
    print("  errors", e)
    return ok, e

results["P12 bake verts + G@world nodes"] = eval_bake_without_sandwich()

# P10fix: conjugate each local 3x3 by P (YZ-swap) instead of LookRotation.
Pyz = np.array([[1.0, 0.0, 0.0], [0.0, 0.0, 1.0], [0.0, 1.0, 0.0]])


def eval_conjugate_basis():
    p, a, b = make_left_handed(G), make_left_handed(A_world), make_left_handed(B_world)
    pts = [unity_from_assimp_transpose(m) for m in (p, a, b)]
    mapped = []
    for t, R in pts:
        t2 = Pyz @ t
        R2 = Pyz @ R @ Pyz.T
        mapped.append((t2, R2))
    WA = world_from_locals(mapped[:1] + mapped[1:2])
    WB = world_from_locals(mapped[:1] + mapped[2:3])
    vl = Pyz @ lh_point(vert)
    Ao = xform_point(WA, np.zeros(3))
    Bo = xform_point(WB, np.zeros(3))
    Av = xform_point(WA, vl)
    Bv = xform_point(WB, vl)
    # Expected: P applied to P1 Unity world points (homomorphism)
    exp_Ao, exp_Av = Pyz @ expected_A_o, Pyz @ expected_A_v
    exp_Bo, exp_Bv = Pyz @ expected_B_o, Pyz @ expected_B_v
    e = {
        "A_origin": rel_err(Ao, exp_Ao),
        "B_origin": rel_err(Bo, exp_Bo),
        "A_+X": rel_err(Av, exp_Av),
        "B_+X": rel_err(Bv, exp_Bv),
        "rel_origin": rel_err(Bo - Ao, exp_Bo - exp_Ao),
        "rel_+X": rel_err(Bv - Av, exp_Bv - exp_Av),
    }
    ok = all(v < 1e-6 for v in e.values())
    print(f"\n=== P10fix conjugate P L P^-1 (not LookRotation) {'PASS' if ok else 'FAIL'} ===")
    print("  A origin", Ao, "A +X", Av)
    print("  B origin", Bo, "B +X", Bv)
    print("  expected A", exp_Ao, exp_Av, "B", exp_Bo, exp_Bv)
    print("  errors", e)
    return ok, e

results["P10fix conjugate locals"] = eval_conjugate_basis()

print("\n======== SUMMARY ========")
for k, v in results.items():
    ok = v[0]
    print(("PASS" if ok else "FAIL"), k)
