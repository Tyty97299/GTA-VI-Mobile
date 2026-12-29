#!/usr/bin/env python3
"""Point the BuildingSpot and TrafficSignalNetwork components in ViceCity.unity at their scripts.

The scene saved by the v0.2.0 builder holds two inline MonoScript objects (for BuildingSpot and
TrafficSignalNetwork, the second MonoBehaviour in EnterableBuilding.cs and TrafficSignal.cs).
Unity expects one MonoBehaviour per file with the class name equal to the file name. The
inline stubs break the scene and one of the BuildingSpot components was written without any
field data in the exported iOS project. Those classes now live in BuildingSpot.cs and
TrafficSignalNetwork.cs, so this script removes the inline MonoScript stubs and rewrites the
m_Script references to the normal script GUID references.

Usage: python3 Tools/fix-scene-scripts.py [Assets/Scenes/ViceCity.unity]
"""

import pathlib
import re
import sys


def script_guid(scripts_dir, class_name):
    meta = scripts_dir / (class_name + ".cs.meta")
    source = scripts_dir / (class_name + ".cs")
    if not meta.is_file() or not source.is_file():
        return None
    match = re.search(r"^guid:\s*([0-9a-f]{32})\s*$", meta.read_text(encoding="utf-8"), re.M)
    return match.group(1) if match else None


def fix(scene_path, scripts_dir):
    text = scene_path.read_text(encoding="utf-8")
    original = text
    stubs = list(re.finditer(r"--- !u!115 &(\d+)\nMonoScript:\n(?:  .*\n)+?(?=--- !u!)", text))
    for match in stubs:
        block = match.group(0)
        class_match = re.search(r"^  m_ClassName:\s*(\S+)\s*$", block, re.M)
        if not class_match:
            continue
        class_name = class_match.group(1)
        guid = script_guid(scripts_dir, class_name)
        if guid is None:
            print("Skip inline MonoScript %s: no %s.cs and %s.cs.meta" % (class_name, class_name, class_name))
            continue
        if block not in text:
            continue
        text = text.replace(block, "", 1)
        ref = "m_Script: {fileID: %s}" % match.group(1)
        new_ref = "m_Script: {fileID: 11500000, guid: %s, type: 3}" % guid
        count = text.count(ref)
        text = text.replace(ref, new_ref)
        print("Fixed %s: removed the inline MonoScript and rewrote %d script reference(s) to guid %s"
              % (class_name, count, guid))
    if text != original:
        scene_path.write_text(text, encoding="utf-8", newline="\n")
        print("Updated %s" % scene_path)
    else:
        print("%s needs no change" % scene_path)


if __name__ == "__main__":
    root = pathlib.Path(".")
    scene = pathlib.Path(sys.argv[1]) if len(sys.argv) > 1 else root / "Assets/Scenes/ViceCity.unity"
    fix(scene, root / "Assets/ViceCity/Scripts")
