# v0.3.3 asset upgrade audit (report only)

This is a read-only audit. No mesh or script was changed to fake detail. Numbers come from the
open `ViceCity.unity` scene, the imported packs in `Assets/ViceCity/Imported/` and the
`Assets/ViceCity/Data/*.vcmesh.bytes` meshes (measured in Unity 6000.7.1f1 on 2026-12-29).

Poly budgets are for the iOS Metal target: one LOD0 hero model at a time, LODs for everything
that repeats. Texture spec: 1K or 2K, sRGB albedo, tangent normal, packed metallic (R) / AO (G) /
smoothness (A) mask, emission where lit. Formats: FBX or glTF, CC0 or free asset-store licence.

## 1. Imported packs (`Assets/ViceCity/Imported/`)

| Asset | Measured | Where it is used | Why it bottlenecks realism | Replacement spec |
|---|---|---|---|---|
| `PolyG_LowPolyNaturePackLite/.../LP_Palm_Tree_02` | 1,038 tris, 3 mesh parts, 1 material `M_Nature_01_Two_Sided`, one 1024 flat atlas | 248 instances (120 in Map v003 + 64 in Imported City Assets, plus LOD1/LOD2), about 122k tris in total | Faceted low-poly fronds and trunk are in the foreground of every street shot. Flat single-colour atlas, no bark or frond normal, no translucency | 3k-6k tris LOD0 (curved trunk 700-1k tris, 10-14 frond cards 2-sided), LOD1 1.5k, LOD2 600 at 45 m. 2K trunk bark (albedo/normal/AO) + 2K frond card atlas with alpha and SSS tint. 1 material per LOD. Optional wind vertex animation |
| `MarpaStudio_BuildingPack/.../Building01` | 752 tris, 1 material `Building01`, 5 maps already 2K (albedo, AO, height, metallic, normal) | 39 instances (23 Map v003 + 16 Imported City Assets), 29k tris | Box building with painted windows on one flat facade; reads as a toy block next to the street | 2k-6k tris facade with recessed window frames and balconies (or modular kit: 1.5k tris per 3-storey module), LOD1 1k, LOD2 at 60 m. 2K albedo/normal/ORM. Max 2 materials (facade + glass) |
| `AbduoBricks_CarPackFree/.../car_sedan_yellow` | 408 tris, 5 sub-meshes, 5 flat materials (`M_Car_Paint_Yellow`, glass, trim, tire, hub), no textures | Traffic / parked-car reference pack | 408 tris and solid colours; wheels and body read as boxes close to the camera | 15k-30k tris LOD0, LOD1 6k at 25 m, LOD2 2k at 60 m; separate wheel mesh 3k-5k tris; 2K paint (albedo, flake normal, metallic/smoothness, clear-coat mask), 1K tire, 1K glass, 1K interior. Keep paint/glass/trim slots separate |
| `LoafbrrAssets_Bricktown/.../StreetProps_TrafficLight` | 366 tris prefab, 1 material `01_StreetPropsMat`, 1K base colour / normal / metal-RGH EXR | 47 instances, 50k tris with LODs | Thin poles, flat lenses, no emissive lens material | 1.5k-3k tris LOD0, 800 LOD1, 350 LOD2; 1K or 2K base/normal/ORM + separate emissive lens material. Same for the 1,492-tri `StreetSigns.fbx` |
| `InnerverseInteractive_UltimateNature_Starter/.../UNS_Water_Flat` | 2 tris, material `UNS_Water` | Not used (the sea is `SM_Ocean` with `ViceCity/Water`) | Unused placeholder plane | Remove from the project |

## 2. Built meshes (`Assets/ViceCity/Data/*.vcmesh.bytes`)

| Mesh | Measured in scene | Why it bottlenecks realism | Replacement spec |
|---|---|---|---|
| `SM_SportsCar` | 452 tris, 824 verts (player car) | The car the player looks at all the time is 452 tris with flat panels, no wheel arches, no interior | 20k-35k tris LOD0, LOD1 10k at 20 m, LOD2 4k at 50 m; separate wheel `SM_CarWheel` 3k-5k. 2K body paint (albedo, flake normal, metallic/smoothness, clear-coat), 1K glass, 1K tire, 1K rim, 1K interior/trim, 1K lights + emissive. Keep the `CarController` collider and wheel points as they are |
| `SM_ParkedCars` | 11,432 tris for the whole parked row (about 450 tris per car) | Parked cars fill every road view and are low-poly boxes | Replace the row with 3-4 instanced sedan/SUV models, 12k-20k tris LOD0 / 5k LOD1 / 2k LOD2, 2K PBR paint/tire/glass, one shared material set so they batch |
| `SM_CarWheel` | 704 tris for all 4 wheels (176 tris each) | Wheels are silhouettes in every driving shot | 3k-5k tris per wheel (tire + rim separate materials), 1K tire normal/smoothness, 1K rim metallic |
| `SM_Player_Torso` / `_ArmL` / `_ArmR` / `_LegL` / `_LegR` | 630 / 236 / 236 / 72 / 72 tris (about 1.25k total) | The player character is blocky in third person and in every HUD shot | Rigged humanoid 15k-25k tris LOD0, LOD1 7k at 12 m, LOD2 3k; 2K skin, 2K clothing (albedo/normal/ORM), 1K hair/shoes. Keep the existing bone names and attachment points |
| `SM_ArtDeco_Strip` | 5,396 tris for 8+ hotels | Facade shells are flat boxes; all detail is in the texture. No balconies, cornices or awnings with depth | Modular Art Deco kit: 2k-6k tris per hotel (recessed windows, fins, cornice, awning), LOD1 40%, LOD2 15%. 2K facade set (the new `Textures/Photo/F_*` maps fit); add a 1K trim set |
| `SM_BeachProps` | 6,658 tris for the whole beach (loungers, umbrellas, lifeguard tower) | Umbrellas are flat cones; loungers are boxes | Per prop: lounger 1k-2k tris, umbrella 1.5k tris (curved canopy), lifeguard tower 4k-6k tris; 1K cloth (albedo/normal/ORM), 1K wood/metal |
| `SM_StreetProps` | 21,930 tris for all street furniture | 16 materials in one mesh, simple poles and boxes | Lamps 1.5k-2k tris, hydrant 1k, bench 2k, bin 1.5k. 1K metal/rubber/paint PBR; emissive parts on their own material |
| `SM_Ocean` | 5,002 tris for the sea | Coarse grid cannot carry shoreline waves | 128x128 grid (about 32k tris, still one draw call) so the vertex shader can run 2-3 small Gerstner waves near the shore; keep UV1 depth data |
| `SM_Skyline` | 1,122 tris backdrop | Flat silhouette, 8 materials | Silhouette variation (roof lines, towers, cranes) at 3k-5k tris, 2K window grid texture with emissive, 1-2 materials |
| `SM_Beach` / `SM_Road` | 4,116 / 1,120 tris | Fine topologically, but one UV sheet over the whole island limits texel density | Split into 30-50 m tiles (4-8 m per 2K tile on sand, 4 m per 2K tile on tarmac) so the new `T_Sand_*` / `T_Tarmac_*` sets keep sharp texel density |

## 3. Other texture gaps in the current materials

- 158 of 234 scene materials still have no texture at all: interiors (`MI_Int_*`), containers,
  cloth, awnings, siding, grass, hedges, roofs, hills, character clothes. They are flat colours
  tinted by `_BaseColor`. Next candidates for 1K albedo + normal + mask sets.
- Road paint (`MI_RoadPaintWhite` / `MI_RoadPaintYellow`) is flat colour. Use a 1K decal-style
  set with worn edges and roughness.
- Lawn, hedge and hill materials (grass/leaf tint) are flat; replace with 1K tileable grass/leaf
  albedo + normal.

## 4. What was upgraded in v0.3.3 instead of faking it

- Real PBR sets from `Tools/gen-photoreal-textures.py` and `Tools/gen-v033-extra-textures.py`
  wired into ground (`T_Tarmac`, `T_Paving`, `T_Sand`, `B_concrete_panel`), stucco, facades
  (`F_*`), storefronts (`S_*`), towers/offices/brick (`B_*`), and cars (`T_CarPaint`,
  `T_Rubber`, `T_Trim`). No script adds fake geometric detail to low-poly meshes.
