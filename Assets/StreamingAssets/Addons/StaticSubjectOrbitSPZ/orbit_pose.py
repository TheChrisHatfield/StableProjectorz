"""Orbit poses for the static-subject rig. Pure math; no Unity calls."""

from __future__ import annotations

import math
from typing import Iterable, List, Sequence, Tuple

MAX_SLOTS = 6
PADDING = 1.02
FOV_MIN = 1.0
FOV_MAX = 179.0

Vec3 = Tuple[float, float, float]
Quat = Tuple[float, float, float, float]

CATALOG = {
    "front": (0.0, 0.0),
    "front_left": (315.0, 0.0),
    "left": (270.0, 0.0),
    "back_left": (225.0, 0.0),
    "back": (180.0, 0.0),
    "back_right": (135.0, 0.0),
    "right": (90.0, 0.0),
    "front_right": (45.0, 0.0),
    "top": (0.0, 90.0),
    "bottom": (0.0, -90.0),
}

CARDINAL = ["front", "right", "back", "left"]
ORBIT_YAWS = [0.0, 60.0, 120.0, 180.0, 240.0, 300.0]
TRIO = ["front", "front_right", "front_left"]


def clamp_fov(fov: float) -> float:
    return max(FOV_MIN, min(FOV_MAX, float(fov)))


def extents_magnitude(size: Sequence[float]) -> float:
    return math.sqrt((size[0] * 0.5) ** 2 + (size[1] * 0.5) ** 2 + (size[2] * 0.5) ** 2)


def framing_distance(size: Sequence[float], vertical_fov_deg: float, min_distance: float = 0.25) -> float:
    """CameraFocus.FramingDistance: extents.magnitude / tan(fov/2), minimum 0.25."""
    fov = clamp_fov(vertical_fov_deg)
    tan_half = math.tan(math.radians(fov * 0.5))
    if tan_half < 1e-4:
        tan_half = 1e-4
    return max(min_distance, extents_magnitude(size) / tan_half)


def column_distance(size: Sequence[float], vertical_fov_deg: float, count: int, aspect: float) -> float:
    """Sphere radius inside one column. Column half-angle is the full horizontal half-angle / N."""
    n = max(1, int(count))
    radius = extents_magnitude(size)
    fov = clamp_fov(vertical_fov_deg)
    tan_v = math.tan(math.radians(fov * 0.5))
    if tan_v < 1e-4:
        tan_v = 1e-4
    aspect = max(1e-4, float(aspect))
    half_h = math.atan(aspect * tan_v)
    column_half = half_h / n
    tan_c = math.tan(column_half)
    if tan_c < 1e-4:
        tan_c = 1e-4
    return radius / tan_c


def _half_extents(size: Sequence[float], margin: float) -> Tuple[float, float, float]:
    m = max(1.0, float(margin))
    return (abs(float(size[0])) * 0.5 * m, abs(float(size[1])) * 0.5 * m, abs(float(size[2])) * 0.5 * m)


def _corners(half: Tuple[float, float, float]) -> List[Vec3]:
    hx, hy, hz = half
    return [
        (sx * hx, sy * hy, sz * hz)
        for sx in (-1.0, 1.0)
        for sy in (-1.0, 1.0)
        for sz in (-1.0, 1.0)
    ]


def _tan_vertical(vertical_fov_deg: float) -> float:
    tan_v = math.tan(math.radians(clamp_fov(vertical_fov_deg) * 0.5))
    return tan_v if tan_v >= 1e-4 else 1e-4


def _tan_column(vertical_fov_deg: float, count: int, aspect: float) -> float:
    n = max(1, int(count))
    tan_v = _tan_vertical(vertical_fov_deg)
    aspect = max(1e-4, float(aspect))
    tan_c = math.tan(math.atan(aspect * tan_v) / n)
    return tan_c if tan_c >= 1e-4 else 1e-4


def _camera_axes(yaw_deg: float, pitch_deg: float) -> Tuple[Vec3, Vec3, Vec3]:
    offset = direction_on_sphere(yaw_deg, pitch_deg)
    up = pivot_up_for_flight(offset)
    rot = look_rotation((-offset[0], -offset[1], -offset[2]), up)
    right = rotate_vector(rot, (1.0, 0.0, 0.0))
    cam_up = rotate_vector(rot, (0.0, 1.0, 0.0))
    return offset, right, cam_up


def distance_to_fit_size(
    size: Sequence[float],
    vertical_fov_deg: float,
    count: int,
    aspect: float,
    angles: Sequence[Tuple[float, float]],
    margin: float = PADDING,
    min_distance: float = 0.25,
) -> float:
    """Closest orbit that keeps every corner of the mesh bounds inside each capture column."""
    corners = _corners(_half_extents(size, margin))
    tan_v = _tan_vertical(vertical_fov_deg)
    tan_c = _tan_column(vertical_fov_deg, count, aspect)
    dist = float(min_distance)
    for yaw, pitch in angles:
        offset, right, cam_up = _camera_axes(yaw, pitch)
        for corner in corners:
            along = _dot(corner, offset)
            need_h = abs(_dot(corner, right)) / tan_c + along
            need_v = abs(_dot(corner, cam_up)) / tan_v + along
            dist = max(dist, need_h, need_v)
    return dist


def orbit_distance(
    size: Sequence[float],
    vertical_fov_deg: float,
    count: int,
    aspect: float,
    padding: float = PADDING,
    angles: Sequence[Tuple[float, float]] | None = None,
) -> float:
    if not angles:
        angles = [(yaw, 0.0) for yaw in (0.0, 45.0, 90.0, 135.0)]
        angles.extend([(0.0, 90.0), (0.0, -90.0)])
    return distance_to_fit_size(size, vertical_fov_deg, count, aspect, angles, margin=padding)


def _norm(v: Vec3) -> Vec3:
    length = math.sqrt(v[0] * v[0] + v[1] * v[1] + v[2] * v[2])
    if length < 1e-8:
        return (0.0, 0.0, 0.0)
    return (v[0] / length, v[1] / length, v[2] / length)


def _cross(a: Vec3, b: Vec3) -> Vec3:
    return (
        a[1] * b[2] - a[2] * b[1],
        a[2] * b[0] - a[0] * b[2],
        a[0] * b[1] - a[1] * b[0],
    )


def _dot(a: Vec3, b: Vec3) -> float:
    return a[0] * b[0] + a[1] * b[1] + a[2] * b[2]


def pivot_up_for_flight(world_direction: Vec3) -> Vec3:
    """CameraFocus.PivotUpForFlight."""
    if _dot(world_direction, world_direction) < 1e-8:
        return (0.0, 1.0, 0.0)
    d = _norm(world_direction)
    if abs(_dot(d, (0.0, 1.0, 0.0))) > 0.99:
        return (0.0, 0.0, 1.0)
    return (0.0, 1.0, 0.0)


def look_rotation(forward: Vec3, upwards: Vec3) -> Quat:
    """Unity Quaternion.LookRotation. Returns x, y, z, w."""
    z = _norm(forward)
    x = _norm(_cross(upwards, z))
    if _dot(x, x) < 1e-8:
        x = (1.0, 0.0, 0.0)
    y = _cross(z, x)
    m00, m10, m20 = x
    m01, m11, m21 = y
    m02, m12, m22 = z
    trace = m00 + m11 + m22
    if trace > 0.0:
        s = math.sqrt(trace + 1.0) * 2.0
        w = 0.25 * s
        qx = (m21 - m12) / s
        qy = (m02 - m20) / s
        qz = (m10 - m01) / s
    elif m00 > m11 and m00 > m22:
        s = math.sqrt(1.0 + m00 - m11 - m22) * 2.0
        w = (m21 - m12) / s
        qx = 0.25 * s
        qy = (m01 + m10) / s
        qz = (m02 + m20) / s
    elif m11 > m22:
        s = math.sqrt(1.0 + m11 - m00 - m22) * 2.0
        w = (m02 - m20) / s
        qx = (m01 + m10) / s
        qy = 0.25 * s
        qz = (m12 + m21) / s
    else:
        s = math.sqrt(1.0 + m22 - m00 - m11) * 2.0
        w = (m10 - m01) / s
        qx = (m02 + m20) / s
        qy = (m12 + m21) / s
        qz = 0.25 * s
    length = math.sqrt(qx * qx + qy * qy + qz * qz + w * w)
    if length < 1e-8:
        return (0.0, 0.0, 0.0, 1.0)
    return (qx / length, qy / length, qz / length, w / length)


def rotate_vector(q: Quat, v: Vec3) -> Vec3:
    qx, qy, qz, qw = q
    ix = qw * v[0] + qy * v[2] - qz * v[1]
    iy = qw * v[1] + qz * v[0] - qx * v[2]
    iz = qw * v[2] + qx * v[1] - qy * v[0]
    iw = -qx * v[0] - qy * v[1] - qz * v[2]
    return (
        ix * qw + iw * -qx + iy * -qz - iz * -qy,
        iy * qw + iw * -qy + iz * -qx - ix * -qz,
        iz * qw + iw * -qz + ix * -qy - iy * -qx,
    )


def direction_on_sphere(yaw_deg: float, pitch_deg: float) -> Vec3:
    """Yaw 0 is world +Z. Pitch is degrees up from the horizontal plane."""
    yaw = math.radians(yaw_deg)
    pitch = math.radians(pitch_deg)
    return (
        math.sin(yaw) * math.cos(pitch),
        math.sin(pitch),
        math.cos(yaw) * math.cos(pitch),
    )


def module_yaw_pitch(module_id: str, front_heading_deg: float) -> Tuple[float, float]:
    yaw, pitch = CATALOG[module_id]
    if abs(pitch) < 89.0:
        yaw = (yaw + float(front_heading_deg)) % 360.0
    return yaw, pitch


def perspective_center(index: int, count: int) -> Tuple[float, float]:
    n = max(1, int(count))
    return ((index + 0.5) / n, 0.5)


def pose_for_module(origin: Sequence[float], yaw_deg: float, pitch_deg: float, distance: float) -> Tuple[Vec3, Quat]:
    offset = direction_on_sphere(yaw_deg, pitch_deg)
    pos = (
        origin[0] + offset[0] * distance,
        origin[1] + offset[1] * distance,
        origin[2] + offset[2] * distance,
    )
    up = pivot_up_for_flight(offset)
    rot = look_rotation((-offset[0], -offset[1], -offset[2]), up)
    return pos, rot


def append_module(modules: List[str], module_id: str) -> str | None:
    if module_id not in CATALOG:
        return "unknown module"
    if len(modules) >= MAX_SLOTS:
        return "already 6"
    modules.append(module_id)
    return None


def remove_last(modules: List[str]) -> None:
    if modules:
        modules.pop()


def remove_at(modules: List[str], index: int) -> str | None:
    """Drop one module and close the gap so slots stay 0 .. N-1."""
    if not modules:
        return "add a module"
    if index < 0 or index >= len(modules):
        return "no module there"
    del modules[index]
    return None


def lock_after_remove(locked: int, removed: int, new_count: int) -> int:
    """Keep the pad on the same camera after a slot is deleted and the rest shift down."""
    if removed < locked:
        locked -= 1
    if new_count <= 0:
        return 0
    if locked >= new_count:
        return new_count - 1
    if locked < 0:
        return 0
    return locked


def preset_cardinal() -> List[str]:
    return list(CARDINAL)


def default_modules() -> List[str]:
    """Orbit once unranked angles are silenced. Cardinal stays a preset."""
    return preset_orbit()


def preset_orbit() -> List[str]:
    """Six equatorial cameras. Valid once unranked angles are silenced."""
    return [f"orbit_{int(y)}" for y in ORBIT_YAWS]


def preset_trio() -> List[str]:
    return list(TRIO)


def shape_class(size: Sequence[float]) -> str:
    """Bucket a world AABB. Flat, tall, and long need different faces than a cube."""
    x = max(1e-4, abs(float(size[0])))
    y = max(1e-4, abs(float(size[1])))
    z = max(1e-4, abs(float(size[2])))
    horiz = max(x, z)
    if y < 0.35 * horiz:
        return "flat"
    if y > 1.55 * horiz:
        return "tall"
    if min(x, z) < 0.45 * horiz:
        return "long"
    return "compact"


def modules_for_preset(preset: str, size: Sequence[float]) -> List[str]:
    """Camera set for this preset after the mesh shape. Compact keeps the fixed catalogs."""
    kind = shape_class(size)
    name = (preset or "").strip().lower()
    x = abs(float(size[0]))
    z = abs(float(size[2]))
    long_along_z = z > x
    if kind == "flat":
        if name == "cardinal":
            return ["top", "front", "right", "back"]
        if name == "trio":
            return ["top", "front", "right"]
        return ["top", "front", "right", "back", "left", "bottom"]
    if kind == "tall":
        # A top camera lands in the last column as a head crop. Keep side views.
        if name == "cardinal":
            return preset_cardinal()
        if name == "trio":
            return preset_trio()
        return preset_orbit()
    if kind == "long":
        if long_along_z:
            if name == "cardinal":
                return ["right", "left", "front", "back"]
            if name == "trio":
                return ["right", "left", "front"]
            return ["right", "front_right", "back_right", "left", "front_left", "front"]
        if name == "cardinal":
            return ["front", "back", "left", "right"]
        if name == "trio":
            return ["front", "back", "right"]
        return ["front", "front_left", "front_right", "back", "back_left", "right"]
    if name == "cardinal":
        return preset_cardinal()
    if name == "trio":
        return preset_trio()
    return preset_orbit()


def orbit_yaw_pitch(token: str, front_heading_deg: float) -> Tuple[float, float]:
    if token.startswith("orbit_"):
        yaw = (float(token.split("_", 1)[1]) + float(front_heading_deg)) % 360.0
        return yaw, 0.0
    return module_yaw_pitch(token, front_heading_deg)


def yaw_pitch_of_offset(offset: Vec3) -> Tuple[float, float]:
    """Inverse of direction_on_sphere. Yaw 0 is world +Z."""
    d = _norm(offset)
    if _dot(d, d) < 1e-8:
        return 0.0, 0.0
    pitch = math.degrees(math.asin(max(-1.0, min(1.0, d[1]))))
    yaw = math.degrees(math.atan2(d[0], d[2])) % 360.0
    return yaw, pitch


def prior_from_camera(
    position: Sequence[float],
    rotation: Sequence[float],
    fov: float,
    bounds_center: Sequence[float],
) -> dict:
    """The framed station camera becomes the orbit prior.

    Aim is the bounds center projected onto the view ray when that center sits
    in front of the lens, so a head close-up stays a close-up. Distance and
    pitch are copied onto every other preset angle.
    """
    pos = (float(position[0]), float(position[1]), float(position[2]))
    rot = (float(rotation[0]), float(rotation[1]), float(rotation[2]), float(rotation[3]))
    forward = _norm(rotate_vector(rot, (0.0, 0.0, 1.0)))
    center = (float(bounds_center[0]), float(bounds_center[1]), float(bounds_center[2]))
    to_center = (center[0] - pos[0], center[1] - pos[1], center[2] - pos[2])
    along = _dot(to_center, forward)
    if along > 0.05:
        aim = (pos[0] + forward[0] * along, pos[1] + forward[1] * along, pos[2] + forward[2] * along)
        dist = along
    else:
        aim = center
        dist = math.sqrt(_dot(to_center, to_center))
    dist = max(0.25, float(dist))
    offset = (pos[0] - aim[0], pos[1] - aim[1], pos[2] - aim[2])
    yaw, pitch = yaw_pitch_of_offset(offset)
    return {
        "aim": aim,
        "distance": dist,
        "fov": clamp_fov(fov),
        "yaw": yaw,
        "pitch": pitch,
    }


def angle_from_prior(module: str, prior_yaw: float, prior_pitch: float) -> Tuple[float, float]:
    """Preset yaw around the framed camera. Equatorial shots keep its pitch."""
    yaw, pitch = orbit_yaw_pitch(module, prior_yaw)
    if abs(pitch) < 89.0:
        pitch = max(-85.0, min(85.0, pitch + float(prior_pitch)))
    return yaw, pitch


# One catalog step (front → front_right). Custom view turns this into a column width.
PATTERN_STEP_DEG = 45.0


def column_span_deg(vertical_fov_deg: float, count: int, aspect: float) -> float:
    """Horizontal degrees one tiled column occupies at this FOV and aspect."""
    n = max(1, int(count))
    tan_v = _tan_vertical(vertical_fov_deg)
    aspect = max(1e-4, float(aspect))
    half_h = math.atan(aspect * tan_v)
    return math.degrees(2.0 * half_h / n)


def _signed_delta(deg: float) -> float:
    return (float(deg) + 180.0) % 360.0 - 180.0


def _axes_angle_deg(a: Tuple[float, float], b: Tuple[float, float]) -> float:
    da = direction_on_sphere(a[0], a[1])
    db = direction_on_sphere(b[0], b[1])
    return math.degrees(math.acos(max(-1.0, min(1.0, _dot(da, db)))))


def adapt_modules_to_view(
    modules: Sequence[str],
    prior: dict,
    aspect: float,
) -> List[Tuple[str, float, float]]:
    """Keep the preset's own angles, turned so the first camera is the framed view.

    Front / right / back, the 45° trio, and the 60° orbit stay those angles. They
    are added to the framed yaw, and equatorial shots keep the framed pitch. A
    camera that lands on the same view as another (the framed slot already took
    that heading) is dropped. Top and bottom other than the framed camera are
    dropped when the vertical FOV already covers that pitch.
    """
    if not modules:
        return []
    prior_yaw = float(prior["yaw"])
    prior_pitch = float(prior["pitch"])
    fov = clamp_fov(float(prior["fov"]))
    base_yaw, _base_pitch = angle_from_prior(modules[0], 0.0, 0.0)
    pattern: List[Tuple[str, float, bool, float]] = []
    for module in modules:
        yaw, pitch = angle_from_prior(module, 0.0, 0.0)
        polar = abs(pitch) >= 89.0
        if polar:
            units = 0.0
            rel_pitch = pitch
        else:
            units = _signed_delta(yaw - base_yaw) / PATTERN_STEP_DEG
            rel_pitch = 0.0
        pattern.append((module, units, polar, rel_pitch))

    vert = fov
    kept: List[Tuple[str, float, bool, float]] = []
    for i, item in enumerate(pattern):
        if i == 0:
            # The framed camera owns slot 0, whatever the preset called that module.
            kept.append((item[0], 0.0, False, 0.0))
            continue
        if item[2] and abs(item[3] - prior_pitch) < vert - 0.5:
            continue
        kept.append(item)
    if not kept:
        kept = [(pattern[0][0], 0.0, False, 0.0)]

    for _ in range(MAX_SLOTS):
        placed, drop = _place_relative_pattern(kept, prior_yaw, prior_pitch)
        if placed is not None:
            return placed
        if drop is None or drop == 0 or drop >= len(kept):
            return [(kept[0][0], prior_yaw, prior_pitch)]
        kept = [item for i, item in enumerate(kept) if i != drop]
    return [(modules[0], prior_yaw, prior_pitch)]


def _place_relative_pattern(
    kept: Sequence[Tuple[str, float, bool, float]],
    prior_yaw: float,
    prior_pitch: float,
) -> Tuple[List[Tuple[str, float, float]] | None, int | None]:
    # Catalog steps (45° named faces, 60° orbit). Column width is not the step:
    # shrinking to one tile made every preset camera a front view of the face.
    step = PATTERN_STEP_DEG
    placed: List[Tuple[str, float, float]] = []
    for module, units, polar, polar_pitch in kept:
        if polar:
            yaw, pitch = prior_yaw % 360.0, float(polar_pitch)
        else:
            yaw = (prior_yaw + units * step) % 360.0
            pitch = max(-85.0, min(85.0, float(prior_pitch)))
        placed.append((module, yaw, pitch))
    # Only a heading that collapsed onto another camera is removed. A real
    # preset step (45° or 60°) stays, so the side and three-quarter views show.
    duplicate = 12.0
    drop = None
    worst = duplicate
    for i in range(len(placed)):
        for j in range(i + 1, len(placed)):
            gap = _axes_angle_deg((placed[i][1], placed[i][2]), (placed[j][1], placed[j][2]))
            if gap + 1e-3 < duplicate and gap < worst:
                worst = gap
                drop = j if i == 0 else i
    if drop is None:
        return placed, None
    return None, drop


def build_povs(
    modules: Sequence[str],
    origin: Sequence[float],
    size: Sequence[float],
    fov: float,
    front_heading_deg: float,
    aspect: float,
    installed_slots: int = MAX_SLOTS,
    disabled_poses: Iterable[dict] | None = None,
    padding: float = PADDING,
) -> List[dict]:
    """Contiguous enabled prefix, then disabled slots at center (0.5, 0.5)."""
    count = len(modules)
    if count < 1 or count > MAX_SLOTS:
        raise ValueError("module count must be 1..6")
    slots = max(count, min(MAX_SLOTS, int(installed_slots)))
    angles = [orbit_yaw_pitch(modules[i], front_heading_deg) for i in range(count)]
    # Fit the body inside this preset's column. A full-frame distance crops the thumbnail
    # and looks scaled up as soon as the column count changes.
    dist = orbit_distance(size, fov, count, aspect, padding, angles=angles)
    fov_v = clamp_fov(fov)
    disabled = list(disabled_poses or [])
    povs = []
    for i in range(slots):
        if i < count:
            yaw, pitch = orbit_yaw_pitch(modules[i], front_heading_deg)
            pos, rot = pose_for_module(origin, yaw, pitch, dist)
            cx, cy = perspective_center(i, count)
            povs.append({
                "index": i,
                "was_enabled": True,
                "position": {"x": pos[0], "y": pos[1], "z": pos[2]},
                "rotation": {"x": rot[0], "y": rot[1], "z": rot[2], "w": rot[3]},
                "fov": fov_v,
                "perspective_center": {"x": cx, "y": cy},
            })
        else:
            entry = disabled[i] if i < len(disabled) else None
            prev = entry if isinstance(entry, dict) else {}
            pos = prev.get("position") or {"x": 0.0, "y": 0.0, "z": 0.0}
            rot = prev.get("rotation") or {"x": 0.0, "y": 0.0, "z": 0.0, "w": 1.0}
            povs.append({
                "index": i,
                "was_enabled": False,
                "position": pos,
                "rotation": rot,
                "fov": fov_v,
                "perspective_center": {"x": 0.5, "y": 0.5},
            })
    return povs


def build_povs_from_prior(
    modules: Sequence[str],
    prior: dict,
    aspect: float,
    installed_slots: int = MAX_SLOTS,
    disabled_poses: Iterable[dict] | None = None,
) -> List[dict]:
    """Preset pattern on the framed camera's distance and aim, spaced by this view's columns."""
    count = len(modules)
    if count < 1 or count > MAX_SLOTS:
        raise ValueError("module count must be 1..6")
    aim = prior["aim"]
    dist = max(0.25, float(prior["distance"]))
    fov_v = clamp_fov(float(prior["fov"]))
    placed = adapt_modules_to_view(modules, prior, aspect)
    count = len(placed)
    if count < 1 or count > MAX_SLOTS:
        raise ValueError("module count must be 1..6")
    slots = max(count, min(MAX_SLOTS, int(installed_slots)))
    disabled = list(disabled_poses or [])
    povs = []
    for i in range(slots):
        if i < count:
            _module, yaw, pitch = placed[i]
            pos, rot = pose_for_module(aim, yaw, pitch, dist)
            cx, cy = perspective_center(i, count)
            povs.append({
                "index": i,
                "was_enabled": True,
                "position": {"x": pos[0], "y": pos[1], "z": pos[2]},
                "rotation": {"x": rot[0], "y": rot[1], "z": rot[2], "w": rot[3]},
                "fov": fov_v,
                "perspective_center": {"x": cx, "y": cy},
            })
        else:
            entry = disabled[i] if i < len(disabled) else None
            prev = entry if isinstance(entry, dict) else {}
            pos = prev.get("position") or {"x": 0.0, "y": 0.0, "z": 0.0}
            rot = prev.get("rotation") or {"x": 0.0, "y": 0.0, "z": 0.0, "w": 1.0}
            povs.append({
                "index": i,
                "was_enabled": False,
                "position": pos,
                "rotation": rot,
                "fov": fov_v,
                "perspective_center": {"x": 0.5, "y": 0.5},
            })
    return povs
