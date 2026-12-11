"""Environment check for the mech build: the official Blender 5.2 LTS with working colour management.

Run by tools/blender.sh before every build. Exits non-zero with a one-line reason otherwise.
"""
import sys

import bpy

REQUIRED = (5, 2)


def main() -> int:
    version = bpy.app.version
    if tuple(version[:2]) != REQUIRED:
        print(f"ENV FAIL: Blender {REQUIRED[0]}.{REQUIRED[1]} LTS required, this is {bpy.app.version_string}")
        return 1
    # The enum is dynamic: ask a real scene. A build whose OpenColorIO cannot load Blender's config falls back to
    # 'Standard' only and has no AgX (the Nobara distro package does this).
    view = bpy.context.scene.view_settings
    try:
        view.view_transform = "AgX"
    except TypeError as e:
        print(f"ENV FAIL: colour management unavailable ({str(e).splitlines()[0][-60:]}); "
              "use the official blender.org build, not the distro package")
        return 1
    print(f"ENV OK {bpy.app.version_string} (AgX available)")
    return 0


if __name__ == "__main__":
    sys.exit(main())
