# v0.3.4 pass vs the v0.3.3 asset audit

Builds on `docs/ASSET-AUDIT-v0.3.3.md`. Free Unity Asset Store assets only; imported with the Unity Asset Library into the project `Assets/` folders and wired by `Assets/ViceCity/Editor/V034Builder.cs` (each step is a public static method; run in order: `ImportSettings`, `Materials`, `MeshSwapAll`, `WorldAll`, `Bake`).

| Audit item | v0.3.3 | v0.3.4 |
|---|---|---|
| Hero car `SM_SportsCar` | low-poly builder mesh | `SportCar_3` (29,091 tris FBX, 25,343 tris LOD0, 4 real wheels, 2K maps, clear-coat paint), LOD1 12,604 / LOD2 3,773 |
| Traffic / parked sedans | primitive-like sedan meshes | `R1` sports cars with 3 authored LODs (~16k / ~2.5k / ~1k) and 4 colours; 19 parked instances |
| Palms `LP_Palm_Tree_02` | 184 x 574 tri palms, flat material | 184 x `Palm_1_1` 8,688 tris, wind shader with cutout, LOD1 3,651 / LOD2 1,378, trunk collider |
| Player character | 5 box limb meshes | `PlayerArmature` 47,884 tris skinned + `ThirdPerson.controller` via `PlayerRig`, 2K maps |
| Road / paving | tarmac + paving PBR sets (v0.3.3) | + wear sets (aggregate, cracks, tar seams, oil, wheel tracks; paving joints/stains) + 488 decals (gutter, puddle, oil, wall AO, grime) |
| Street props | builder boxes | free models: bench, trash bin, newspaper box, parking meter, hydrant, lifeguard tower, street lamp, 76 placed, GPU instanced |
| Lighting | realtime probes only | static flags on 1700 renderers, 999 light probes, 5 baked reflection probes, probe bake done |
| Vehicle feel | FOV kick only | speed FOV +11, spring lag, turn offset, brake dip, road micro-shake; headlight cones/spots at dusk/night; pooled skid marks + smoke/dust |

Remaining from the audit that this pass did **not** touch: the Art Deco strip / hotel facades meshes themselves (still the builder geometry with the v0.3.3 PBR facades), `SM_Ocean` and skyline backdrops, and the low-poly peds (they stay for traffic/crowd density).

Texture budgets: 1024 ASTC 6x6 (road, paving, decals, palm, props), 2048 ASTC 6x6 (hero car, player).
