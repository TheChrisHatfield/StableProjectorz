# SPDX-License-Identifier: MIT
"""Substance Painter startup hook for SPZ GO.

Installed to python/startup/. Painter loads startup modules at launch and calls start_plugin()
here, with no manual enable step. The bridge itself lives in the sibling python/modules/SpzGo/
folder, the same split the ZBrush bridge uses (ZStartup/Python/SpzGoAutoload + SpzGo).
"""

from __future__ import annotations

import os
import sys

_HERE = os.path.dirname(os.path.abspath(__file__))
_MODULE_DIR = os.path.normpath(os.path.join(_HERE, "..", "modules", "SpzGo"))
if _MODULE_DIR not in sys.path:
    sys.path.insert(0, _MODULE_DIR)

_bridge = None


def start_plugin() -> None:
    global _bridge
    try:
        import spz_painter_bridge  # type: ignore
    except Exception as exc:  # keep Painter's startup alive if the bridge cannot load
        print("SPZ GO autoload failed:", exc)
        return
    _bridge = spz_painter_bridge
    try:
        _bridge.start_plugin()
    except Exception as exc:  # a bridge fault must not abort Painter's other startup plugins
        print("SPZ GO start failed:", exc)


def close_plugin() -> None:
    global _bridge
    if _bridge is not None:
        _bridge.close_plugin()
        _bridge = None
