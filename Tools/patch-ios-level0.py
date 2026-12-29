#!/usr/bin/env python3
"""Repair the iOS level0 scene data of the v0.2.0 Xcode export.

The Xcode project exported on 2026-12-28 (release xcode-project-2026-12-28-0-2-0) has two
problems in Data/level0 that make the app crash right after the Unity splash screen:

1. The BuildingSpot component on the Market checkout counter (Spot_Counter under B_Market)
   was written with its header only: 32 bytes instead of 88. The player reads the object
   with the BuildingSpot layout and finds no field data, so the scene fails to load.
2. The two MonoScript objects stored inside level0 (TrafficSignalNetwork, BuildingSpot)
   have an empty m_Name.

This script patches the file in place without touching any other object: the repaired
objects are appended to the end of the data area and their object table entries are
pointed at the new bytes. It needs only the Python standard library.

Usage: python3 Tools/patch-ios-level0.py Builds/iOS/Data/level0
"""

import struct
import sys

MARKET_SPOT_PATH_ID = 5319  # Spot_Counter under B_Market (BuildingSpot)
MARKET_BUILDING_PATH_ID = 5334  # B_Market (EnterableBuilding) in the built level0
MARKET_SPOT_RAW = bytes.fromhex(
    "000000000e0000000000000001000000000000000200000000000000" "00000000"
)
MARKET_SPOT_FIELDS = (
    struct.pack("<iq", 0, MARKET_BUILDING_PATH_ID)  # building PPtr (local file, B_Market)
    + struct.pack("<i", 0)  # action = SpotAction.Shop
    + struct.pack("<i", 4) + b"SHOP"  # shortLabel
    + struct.pack("<i", 24) + b"use the checkout counter"  # prompt
    + struct.pack("<f", 2.2)  # radius
)


def unity_string(text):
    raw = text.encode("ascii")
    out = struct.pack("<i", len(raw)) + raw
    return out + b"\x00" * ((4 - len(out) % 4) % 4)


def die(message):
    print("::error::" + message)
    sys.exit(1)


def read_header(data):
    version = struct.unpack_from(">I", data, 8)[0]
    endian = data[16]
    if version < 22 or endian != 0:
        die("level0 is not a little-endian SerializedFile version 22 or newer.")
    metadata_size, file_size, data_offset = struct.unpack_from(">Iqq", data, 20)
    if file_size != len(data) or data_offset > len(data) or metadata_size > data_offset:
        die("level0 header does not match the file size.")
    return metadata_size, data_offset


def find_entry(data, data_offset, path_id, raw):
    """Find the object table entry (pathID, byteStart, byteSize, typeID) for `raw`."""
    hits = []
    pos = data_offset
    while True:
        pos = data.find(raw, pos)
        if pos < 0:
            break
        rel = pos - data_offset
        if rel % 8 == 0:
            pattern = struct.pack("<qqi", path_id, rel, len(raw))
            at = 48
            while True:
                at = data.find(pattern, at, data_offset)
                if at < 0:
                    break
                entry = struct.unpack_from("<qqii", data, at)
                if entry[0] == path_id and entry[1] == rel and entry[2] == len(raw):
                    hits.append((at, rel, len(raw), entry[3]))
                at += 1
        pos += 1
    if len(hits) != 1:
        return None
    return hits[0]


def patch(path):
    with open(path, "rb") as handle:
        data = bytearray(handle.read())
    _, data_offset = read_header(data)

    mono_traffic_old = bytes.fromhex(
        "00000000000000005bc1ae221b3f2f7428d42e68d8cd4076"
        "14000000547261666669635369676e616c4e6574776f726b00000000"
        "0f000000417373656d626c792d43536861727000"
    )
    mono_building_old = bytes.fromhex(
        "000000000000000051d3e825352e681c343f63893792ee4d"
        "0c0000004275696c64696e6753706f7400000000"
        "0f000000417373656d626c792d43536861727000"
    )
    mono_traffic_new = unity_string("TrafficSignalNetwork") + bytes(mono_traffic_old[4:])
    mono_building_new = unity_string("BuildingSpot") + bytes(mono_building_old[4:])
    spot_new = bytes(MARKET_SPOT_RAW) + MARKET_SPOT_FIELDS

    jobs = [
        (1, mono_traffic_old, mono_traffic_new, "MonoScript TrafficSignalNetwork m_Name"),
        (2, mono_building_old, mono_building_new, "MonoScript BuildingSpot m_Name"),
        (MARKET_SPOT_PATH_ID, MARKET_SPOT_RAW, spot_new, "BuildingSpot on the Market checkout counter"),
    ]

    pending = []
    skipped = False
    for path_id, old_raw, new_raw, label in jobs:
        found = find_entry(data, data_offset, path_id, old_raw)
        if found is not None:
            pending.append((found, new_raw, label))
            continue
        if find_entry(data, data_offset, path_id, new_raw) is not None:
            print("Already patched: " + label)
            continue
        # A newer export from the fixed Unity scene does not contain the broken bytes at all.
        print("Nothing to patch for %s (path id %d): this export does not have the v0.2.0 data." % (label, path_id))
        skipped = True

    if not pending:
        if skipped:
            print("level0 needs no patch.")
        else:
            print("level0 is already patched.")
        return

    out = bytearray(data)
    # Append the repaired objects at the end of the data area, each 8-byte aligned.
    for entry, new_raw, label in pending:
        pad = (8 - (len(out) - data_offset) % 8) % 8
        out += b"\x00" * pad
        rel = len(out) - data_offset
        out += new_raw
        struct.pack_into("<qi", out, entry[0] + 8, rel, len(new_raw))
        print(
            "Patched: %s (path id %d): %d bytes -> %d bytes"
            % (label, struct.unpack_from("<q", out, entry[0])[0], entry[2], len(new_raw))
        )

    # File size in the header (big-endian, offset 24).
    struct.pack_into(">q", out, 24, len(out))

    # Self-check: every patched entry points at its new bytes inside the file.
    for entry, new_raw, label in pending:
        path_id = struct.unpack_from("<q", out, entry[0])[0]
        if find_entry(out, data_offset, path_id, new_raw) is None:
            die("Self-check failed after patching: %s" % label)
    if struct.unpack_from(">q", out, 24)[0] != len(out):
        die("Self-check failed: file size field is wrong.")

    with open(path, "wb") as handle:
        handle.write(out)
    print("Patched %s: %d bytes -> %d bytes." % (path, len(data), len(out)))


if __name__ == "__main__":
    if len(sys.argv) != 2:
        die("Usage: python3 Tools/patch-ios-level0.py <path to Data/level0>")
    patch(sys.argv[1])
