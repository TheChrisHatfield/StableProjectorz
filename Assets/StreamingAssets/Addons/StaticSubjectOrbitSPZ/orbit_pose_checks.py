"""Python checks for the static-subject orbit pose library."""

from __future__ import annotations

import math
import os
import unittest

import orbit_pose as pose


class OrbitPoseChecks(unittest.TestCase):
    def test_yaw_zero_sits_on_positive_z(self):
        direction = pose.direction_on_sphere(0.0, 0.0)
        self.assertAlmostEqual(direction[0], 0.0, places=5)
        self.assertAlmostEqual(direction[1], 0.0, places=5)
        self.assertAlmostEqual(direction[2], 1.0, places=5)

    def test_camera_looks_at_origin(self):
        pos, rot = pose.pose_for_module((0.0, 0.0, 0.0), 0.0, 0.0, 4.0)
        forward = pose.rotate_vector(rot, (0.0, 0.0, 1.0))
        to_origin = pose._norm((-pos[0], -pos[1], -pos[2]))
        self.assertGreater(pose._dot(forward, to_origin), 0.99)

    def test_top_uses_world_forward_as_up(self):
        self.assertEqual(pose.pivot_up_for_flight((0.0, 1.0, 0.0)), (0.0, 0.0, 1.0))
        _pos, rot = pose.pose_for_module((1.0, 2.0, 3.0), 40.0, 90.0, 5.0)
        up = pose.rotate_vector(rot, (0.0, 1.0, 0.0))
        self.assertGreater(pose._dot(up, (0.0, 0.0, 1.0)), 0.99)

    def test_orbit_yaws(self):
        modules = pose.preset_orbit()
        self.assertEqual(len(modules), 6)
        yaws = [pose.orbit_yaw_pitch(m, 0.0)[0] for m in modules]
        self.assertEqual(yaws, [0.0, 60.0, 120.0, 180.0, 240.0, 300.0])

    def test_three_centers(self):
        self.assertEqual(pose.perspective_center(0, 3), (1.0 / 6.0, 0.5))
        self.assertEqual(pose.perspective_center(1, 3), (0.5, 0.5))
        self.assertEqual(pose.perspective_center(2, 3), (5.0 / 6.0, 0.5))

    def test_distance_fits_bounds_tighter_than_sphere(self):
        size = (2.0, 4.0, 1.0)
        fov = 40.0
        angles = [(0.0, 0.0), (90.0, 0.0), (180.0, 0.0), (270.0, 0.0)]
        dist = pose.orbit_distance(size, fov, 4, aspect=1.0, angles=angles)
        sphere = pose.column_distance(size, fov, 4, 1.0)
        self.assertLess(dist, sphere)
        self.assertGreater(dist, 0.25)

    def test_apply_frames_the_preset_column(self):
        size = (0.6, 1.8, 0.3)
        fov = 40.0
        angles = [(y, 0.0) for y in (0.0, 60.0, 120.0, 180.0, 240.0, 300.0)]
        full = pose.orbit_distance(size, fov, 1, aspect=1.0, angles=angles)
        column = pose.orbit_distance(size, fov, 6, aspect=1.0, angles=angles)
        self.assertLess(full, column)
        path = __file__.replace("orbit_pose_checks.py", "orbit_pose.py")
        with open(path, encoding="utf-8") as handle:
            src = handle.read()
        self.assertIn("orbit_distance(size, fov, count, aspect, padding, angles=angles)", src)

    def test_seventh_module_refused(self):
        modules = pose.preset_orbit()
        self.assertEqual(pose.append_module(modules, "front"), "already 6")
        self.assertEqual(len(modules), 6)

    def test_orbit_is_default_fill(self):
        self.assertEqual(pose.preset_cardinal(), ["front", "right", "back", "left"])
        modules = pose.default_modules()
        self.assertEqual(len(modules), 6)
        yaws = [pose.orbit_yaw_pitch(m, 0.0)[0] for m in modules]
        self.assertEqual(yaws, pose.ORBIT_YAWS)

    def test_trio_yaw_steps(self):
        yaws = [pose.module_yaw_pitch(m, 0.0)[0] for m in pose.preset_trio()]
        self.assertEqual(yaws, [0.0, 45.0, 315.0])

    def test_remove_compacts(self):
        modules = ["front", "right", "back", "left"]
        self.assertIsNone(pose.remove_at(modules, 1))
        self.assertEqual(modules, ["front", "back", "left"])
        self.assertEqual(pose.lock_after_remove(3, 1, 3), 2)
        self.assertEqual(pose.lock_after_remove(5, 2, 5), 4)
        self.assertEqual(pose.lock_after_remove(1, 4, 5), 1)
        self.assertEqual(pose.lock_after_remove(0, 0, 1), 0)

    def test_shape_retargets_presets(self):
        self.assertEqual(pose.shape_class((1.0, 4.0, 1.0)), "tall")
        self.assertEqual(pose.shape_class((4.0, 0.2, 4.0)), "flat")
        self.assertEqual(pose.shape_class((6.0, 2.5, 1.0)), "long")
        self.assertEqual(pose.shape_class((1.0, 1.0, 1.0)), "compact")
        self.assertIn("top", pose.modules_for_preset("orbit", (4.0, 0.2, 3.0)))
        self.assertEqual(pose.modules_for_preset("orbit", (1.0, 1.0, 1.0)), pose.preset_orbit())
        tall = pose.modules_for_preset("cardinal", (1.0, 5.0, 1.0))
        self.assertEqual(tall, pose.preset_cardinal())
        self.assertNotIn("top", tall)
        long_z = pose.modules_for_preset("trio", (1.0, 2.5, 6.0))
        self.assertEqual(long_z[0], "right")

    def test_heading_turns_equator_not_top(self):
        yaw, pitch = pose.module_yaw_pitch("front", 90.0)
        self.assertAlmostEqual(yaw, 90.0)
        self.assertEqual(pitch, 0.0)
        top_yaw, top_pitch = pose.module_yaw_pitch("top", 90.0)
        self.assertEqual(top_yaw, 0.0)
        self.assertEqual(top_pitch, 90.0)

    def test_disabled_slots_keep_center(self):
        povs = pose.build_povs(
            pose.preset_trio(),
            origin=(0.0, 1.0, 0.0),
            size=(1.0, 2.0, 1.0),
            fov=35.0,
            front_heading_deg=0.0,
            aspect=1.5,
            installed_slots=6,
        )
        enabled = [p for p in povs if p["was_enabled"]]
        self.assertEqual(len(enabled), 3)
        self.assertAlmostEqual(enabled[0]["perspective_center"]["x"], 1.0 / 6.0)
        self.assertFalse(povs[3]["was_enabled"])
        self.assertEqual(povs[5]["perspective_center"], {"x": 0.5, "y": 0.5})

    def test_disabled_slot_ignores_non_dict(self):
        povs = pose.build_povs(
            ["front"],
            origin=(0.0, 0.0, 0.0),
            size=(1.0, 1.0, 1.0),
            fov=40.0,
            front_heading_deg=0.0,
            aspect=1.0,
            installed_slots=2,
            disabled_poses=[None, None],
        )
        self.assertEqual(povs[1]["position"], {"x": 0.0, "y": 0.0, "z": 0.0})
        self.assertFalse(povs[1]["was_enabled"])

    def test_custom_front_matches_the_framed_camera(self):
        aim = (0.0, 1.2, 0.0)
        dist = 0.45
        yaw, pitch = 25.0, 18.0
        pos, rot = pose.pose_for_module(aim, yaw, pitch, dist)
        prior = pose.prior_from_camera(pos, rot, 28.0, aim)
        self.assertAlmostEqual(prior["distance"], dist, places=4)
        self.assertAlmostEqual(prior["yaw"], yaw, places=3)
        self.assertAlmostEqual(prior["pitch"], pitch, places=3)
        povs = pose.build_povs_from_prior(
            pose.preset_cardinal(),
            prior,
            aspect=1.0,
            installed_slots=6,
        )
        front = povs[0]
        self.assertAlmostEqual(front["position"]["x"], pos[0], places=4)
        self.assertAlmostEqual(front["position"]["y"], pos[1], places=4)
        self.assertAlmostEqual(front["position"]["z"], pos[2], places=4)
        self.assertAlmostEqual(front["fov"], 28.0, places=4)
        right = povs[1]
        rx = right["position"]["x"] - aim[0]
        ry = right["position"]["y"] - aim[1]
        rz = right["position"]["z"] - aim[2]
        self.assertAlmostEqual(math.sqrt(rx * rx + ry * ry + rz * rz), dist, places=4)
        body_fit = pose.orbit_distance((2.0, 4.0, 1.0), 28.0, 4, 1.0, angles=[(0.0, 0.0)])
        self.assertLess(dist, body_fit)

    def test_custom_spacing_follows_the_column(self):
        prior = {
            "aim": (0.0, 0.0, 0.0),
            "distance": 1.2,
            "fov": 30.0,
            "yaw": 10.0,
            "pitch": 5.0,
        }
        placed = pose.adapt_modules_to_view(pose.preset_trio(), prior, 1.0)
        self.assertEqual([item[0] for item in placed], pose.preset_trio())
        self.assertAlmostEqual(placed[0][1], 10.0, places=3)
        self.assertAlmostEqual(placed[0][2], 5.0, places=3)
        self.assertAlmostEqual(placed[1][2], 5.0, places=3)
        # Trio's representational angles: 45° either side of the framed camera,
        # not a squeeze down to one tiled column.
        self.assertAlmostEqual(pose._signed_delta(placed[1][1] - 10.0), 45.0, places=3)
        self.assertAlmostEqual(pose._signed_delta(placed[2][1] - 10.0), -45.0, places=3)
        span = pose.column_span_deg(30.0, 3, 1.0)
        self.assertGreater(45.0, span)
        cardinal = pose.adapt_modules_to_view(pose.preset_cardinal(), prior, 1.0)
        self.assertEqual([item[0] for item in cardinal], pose.preset_cardinal())
        for item, expect in zip(cardinal, (0.0, 90.0, 180.0, 270.0)):
            self.assertAlmostEqual(pose._signed_delta(item[1] - 10.0), pose._signed_delta(expect), places=3)
            self.assertAlmostEqual(item[2], 5.0, places=3)
        orbit = pose.adapt_modules_to_view(pose.preset_orbit(), prior, 1.0)
        self.assertEqual(len(orbit), 6)
        for item, expect in zip(orbit, (0.0, 60.0, 120.0, 180.0, 240.0, 300.0)):
            self.assertAlmostEqual(pose._signed_delta(item[1] - 10.0), pose._signed_delta(expect), places=3)

    def test_custom_drops_top_when_the_vertical_fov_already_covers_it(self):
        prior = {
            "aim": (0.0, 0.0, 0.0),
            "distance": 2.0,
            "fov": 120.0,
            "yaw": 0.0,
            "pitch": 0.0,
        }
        modules = ["top", "front", "right", "bottom"]
        placed = pose.adapt_modules_to_view(modules, prior, 1.0)
        names = [item[0] for item in placed]
        self.assertEqual(names[0], "top")
        self.assertAlmostEqual(placed[0][2], 0.0, places=3)
        self.assertNotIn("bottom", names)
        # "front" is the same heading the framed slot already took.
        self.assertNotIn("front", names)
        self.assertIn("right", names)
        right = next(item for item in placed if item[0] == "right")
        self.assertAlmostEqual(right[1], 90.0, places=3)

    def test_apply_does_not_call_restore_or_generate(self):
        init_path = os.path.join(os.path.dirname(__file__), "__init__.py")
        with open(init_path, encoding="utf-8") as f:
            src = f.read()
        start = src.index("def apply_orbit")
        end = src.index("def refit_orbit")
        body = src[start:end]
        self.assertNotIn("restore_povs", body)
        self.assertNotIn("restore_view_camera_povs", body)
        self.assertNotIn("apply_slot_pov", body)
        self.assertNotIn("apply_view_camera_slot_pov", body)
        self.assertNotIn("trigger_texture_generation", body)
        self.assertNotIn("trigger_3d_generation", body)
        self.assertIn("snap_povs", body)
        self.assertIn("get_selected_meshes_bounds", body)


if __name__ == "__main__":
    unittest.main()
