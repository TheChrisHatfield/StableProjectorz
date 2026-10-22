# SPDX-License-Identifier: MIT
"""ZBrush startup hook for SPZ GO.

ZBRUSH_PLUGIN_PATH executes every ``*.py`` in a directory. This file is the only script in
``SpzGoAutoload``. It adds the sibling ``SpzGo`` folder to ``sys.path`` and imports the bridge,
which registers Tool:SPZ GO and ZPlugin:SPZ GO when ZBrush is running.

This is not a GoZ app. Mesh handoff stays on the SPZ exchange folder.
"""

from __future__ import annotations

import os
import sys

_HERE = os.path.dirname(os.path.abspath(__file__))
_MODULE_DIR = os.path.normpath(os.path.join(_HERE, "..", "SpzGo"))
if _MODULE_DIR not in sys.path:
    sys.path.insert(0, _MODULE_DIR)

try:
    import spz_zbrush_bridge  # palette registers on import inside ZBrush
except Exception as _exc:  # keep ZBrush startup alive if the bridge cannot load
    print("SPZ GO autoload failed:", _exc)
