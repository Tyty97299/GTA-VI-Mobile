# Asset shortlist for GTA VI Mobile

> **Imported on 2026-12-28:** The 5 top picks are now in the project, with the URP variant, in one folder per pack under `Assets/ViceCity/Imported/` (3.9 MB total). Nothing else was imported.
>
> | Asset | Imported folder (`Assets/ViceCity/Imported/...`) | Prefab to use |
> | --- | --- | --- |
> | LP_Palm_Tree_02 | `PolyG_LowPolyNaturePackLite/` | `Prefabs/Trees/Palm_Trees/LP_Palm_Tree_02.prefab` |
> | Building01Blue | `MarpaStudio_BuildingPack/` | `Built-In/Prefab/Building01Blue.prefab` |
> | Car_Sedan_Yellow | `AbduoBricks_CarPackFree/` | `Prefabs/Car_Sedan_Yellow.prefab` |
> | StreetProps_TrafficLight | `LoafbrrAssets_Bricktown/` | `prefabs/StreetSignProps/StreetProps_TrafficLight.prefab` (the pole signs, road blocks, pedestrian light and traffic cone are meshes in `fbx/StreetSigns.fbx`, same `01_StreetPropsMat.mat`) |
> | UNS_Water_Flat | `InnerverseInteractive_UltimateNature_Starter/` | `Environment/Water/Prefabs/UNS_Water_Flat.prefab` |
>
> All prefab and material GUIDs did not change on the move, so references inside the packs still work.

Free Unity Asset Store content for a Miami look, in Unity 6.7 URP, for iPhone 15 Pro.

- Every asset here is **free** and has a **URP** variant.
- The data comes from `unity assetlibrary search` and `show` on 2026-12-28.
- The catalogue gives triangle count, material count and file size. It does not give the pixel size of a texture, so the texture column shows the texture files and their byte size.
- This list was written before the import. The top 5 picks are imported now; see the table at the top. The other assets are not imported.
- To import an asset later, run in the project folder:
  `unity assetlibrary import "<detailsId>" --render-pipeline urp --format json --non-interactive`

## 1. Palm trees and tropical plants

**My pick:** LP_Palm_Tree_02. 574 triangles, 1 material, 88 KB, one 22 KB texture.

### LP_Palm_Tree_02
- Price: free
- Triangles: 574 (vertices 1,119)
- Materials: 1
- Textures: 1 PNG, 22 KB (`Texture_01.png`)
- File size: 88 KB
- Unity version: 2021.3 (URP)
- What it gives the game: a clean low-poly palm for sidewalks and the beach. One material keeps draw calls low.
- Pack: https://assetstore.unity.com/packages/slug/289716
- `assetId`: `01a12340-5d2a-7514-9cf2-92d510ac81aa`
- `detailsId`: `alt1.a=AaEjQF0qdRSc8pLVEKyBqg.s=AaK9Da9-cYOAjYXSppctEA.r=5.uRP22h_F4VQ`

### Palm Tree O1
- Price: free
- Triangles: 635 (vertices 1,345)
- Materials: 1
- Textures: 2 small palette PNGs, 6 KB each (`color_palette_base.png`, `color_palette_emission.png`)
- File size: 59 KB
- Unity version: 6000.0 (URP)
- What it gives the game: a low-poly palm that shares one palette material with other trees in the same pack. Very light on memory.
- Pack: https://assetstore.unity.com/packages/slug/305817
- `assetId`: `01a1a3e4-a3dc-7b01-bc4f-2cf42907e109`
- `detailsId`: `alt1.a=AaGj5KPcewG8Tyz0KQfhCQ.s=AaK9Da9-cYOAjYXSppctEA.r=1.JAmsNQIRmVc`

### Plant_03
- Price: free
- Triangles: 288 (vertices 576)
- Materials: 1 (plus one shared material in the pack)
- Textures: 1 PNG, 4.2 MB (`Plant_Texture_02.png`) plus one 22 KB PNG
- File size: 4.3 MB
- Unity version: 2021.3 (URP)
- What it gives the game: small tropical plants for planters and garden edges. The mesh is very light, but the texture is 4.2 MB, so use it in a few places only.
- Pack: https://assetstore.unity.com/packages/slug/289716
- `assetId`: `01a12340-5d2a-7512-a997-4c4940ba89d8`
- `detailsId`: `alt1.a=AaEjQF0qdRKpl0xJQLqJ2A.s=AaK9DcR8d6iinRue6XI9Rw.r=2.nDxKBS1fJVo`

Note: Super_Palm_16 has only 164 triangles, but its files are 48 MB (a 42 MB TGA leaf texture). Do not use it on the phone without resizing the textures first.

## 2. City buildings (Miami / Art Deco / beach hotels)

**My pick:** Building01Blue. 752 triangles, 1 material, 1 texture set, 1.05 MB.

### Building01Blue
- Price: free
- Triangles: 752 (vertices 1,111)
- Materials: 1
- Textures: 5 PNGs: Albedo 68 KB, AO 739 KB, Height 14 KB, Metallic 40 KB, Normal 43 KB
- File size: 1.05 MB
- Unity version: 2022.3 (URP, HDRP, Built-in)
- What it gives the game: a blue city building with a low triangle count and one material. Good for rows of buildings in the distance. The same pack has Building04Blue if you want a bigger shape.
- Pack: https://assetstore.unity.com/packages/slug/307453
- `assetId`: `01a1a3c8-0040-7ec8-955f-9bde6ddff2e9`
- `detailsId`: `alt1.a=AaGjyABAfsiVX5vebd_y6Q.s=AaK9EgLQfL-1_rzjrPD0Lw.r=19.FPGGnuby3xM`

### Building01 (CitySimple, low poly)
- Price: free
- Triangles: 6,174 (vertices 9,820)
- Materials: 1 (own URP shader graph)
- Textures: 3 tiny PNGs: BaseColor 15 KB, Emission 7 KB, Attributes 0.9 KB
- File size: 190 KB
- Unity version: 6000.0 (URP, HDRP, Built-in)
- What it gives the game: a close-up city building with windows, a base colour map and an emission map for lit windows at night. One material and very small textures.
- Pack: https://assetstore.unity.com/packages/slug/380946
- `assetId`: `01a1a47a-828c-75f3-96e0-18303faaded4`
- `detailsId`: `alt1.a=AaGkeoKMdfOW4BgwP6re1A.s=AaK9Dd8BfSKJyi5IX7605A.r=1.0K-I7_xet6M`

### Building04Blue
- Price: free
- Triangles: 2,750 (vertices 4,073)
- Materials: 1
- Textures: 5 PNGs: Albedo 118 KB, AO 1.29 MB, Height 11 KB, Metallic 65 KB, Normal 38 KB
- File size: 2.26 MB
- Unity version: 2022.3 (URP, HDRP, Built-in)
- What it gives the game: a larger blue building from the same pack as Building01Blue, for mid-distance city blocks. Drop the AO map to save 1.29 MB on the phone.
- Pack: https://assetstore.unity.com/packages/slug/307453
- `assetId`: `01a1a3c8-0040-7ee1-a319-ae9c1a229763`
- `detailsId`: `alt1.a=AaGjyABAfuGjGa6cGiKXYw.s=AaK9EK7veaquNHzWpoVNaA.r=33.OwPDfeU929k`

## 3. Street props (lights, signs, benches, barriers, traffic lights)

**My pick:** StreetProps_TrafficLight. 366 triangles, 1 material, and the same pack has the pole signs and road blocks.

### StreetProps_TrafficLight
- Price: free
- Triangles: 366 (vertices 418)
- Materials: 1 (shared with the other props in the pack)
- Textures: 3 files shared by the pack: Base Color 711 KB, Normal 704 KB, Metal mask EXR 1.18 MB
- File size: 2.69 MB for the asset (most of it is the shared texture set)
- Unity version: 2023.2 (URP)
- What it gives the game: a traffic light for intersections, in a low-poly style. The same pack has `StreetProps_PoleSign_1` to `_4` (78 to 118 triangles) and `StreetProps_RoadBlock_2` (76 triangles).
- Pack: https://assetstore.unity.com/packages/slug/240479
- `assetId`: `01a1233e-5227-726e-916f-ecb909f761e7`
- `detailsId`: `alt1.a=AaEjPlIncm6Rb-y5Cfdh5w.s=AaK9DjBKcTyxxgdVnBq6lA.r=1.z3Ob4557EwM`

### Street bench
- Price: free
- Triangles: 356 (vertices 644)
- Materials: 1
- Textures: 3 tiny palette PNGs: BaseColor 15 KB, Emission 7 KB, Attributes 0.9 KB
- File size: 133 KB
- Unity version: 6000.2 (URP, HDRP, Built-in)
- What it gives the game: a low-poly bench for sidewalks and parks. One material and almost no texture memory.
- Pack: https://assetstore.unity.com/packages/slug/338530
- `assetId`: `01a1a3d0-0edb-7c19-80a3-3ba074721416`
- `detailsId`: `alt1.a=AaGj0A7bfBmAozugdHIUFg.s=AaK9EhodcJ6-eneOGGMYsA.r=10.UCUA40cLcl0`

### Streetlight_1C
- Price: free
- Triangles: 116 (vertices 192)
- Materials: 1
- Textures: 2 PSD source files: 170 KB and 28 KB
- File size: 330 KB
- Unity version: 6000.1 (URP, Built-in)
- What it gives the game: a very light street light for long roads. It comes with a toon outline shader and PSD textures, so check the look in URP before you use many of them.
- Pack: https://assetstore.unity.com/packages/slug/155369
- `assetId`: `01a1220e-8b59-77eb-8192-83b0fbb45b80`
- `detailsId`: `alt1.a=AaEiDotZd-uBkoOw-7RbgA.s=AaK9D0ySdPG5xXClibWfEQ.r=11.J2a83ijNb1A`

Note: a street fence was not picked. The free URP list has fences, but most are farm or garden fences. `PP_Small_Fence_04` (400 triangles, 1 material, Unity 6000.2) is the closest to a city fence.

## 4. Simple cars for traffic

**My pick:** Car_Sedan_Yellow. 408 triangles, 61 KB, no textures. The same pack has a van and other colours.

### Car_Sedan_Yellow
- Price: free
- Triangles: 408 (vertices 546)
- Materials: 5 (paint, glass, tire, hub, trim)
- Textures: none (flat colours)
- File size: 61 KB
- Unity version: 6000.3 (URP)
- What it gives the game: a very light low-poly sedan for traffic. No textures means almost no memory. The pack also has `Car_Van_White` (404 triangles, 61 KB) and more colours.
- Pack: https://assetstore.unity.com/packages/slug/391830
- `assetId`: `01a1a3bc-b329-7226-8e3c-dc83c760cd89`
- `detailsId`: `alt1.a=AaGjvLMpciaOPNyDx2DNiQ.s=AaK9Drx5dd249uYSnGJguA.r=24.5G6i463KAoM`

### Car_03
- Price: free
- Triangles: 1,070 (vertices 1,769)
- Materials: 1
- Textures: 1 PNG, 8 KB (`Texture_01.png`)
- File size: 130 KB
- Unity version: 2020.3 (URP, HDRP, Built-in)
- What it gives the game: a cartoon low-poly car with wheels and one material. A good second traffic car shape.
- Pack: https://assetstore.unity.com/packages/slug/166617
- `assetId`: `0142604c-f0b9-44e8-ab96-53d6407db5a4`
- `detailsId`: `alt1.a=AUJgTPC5ROirllPWQH21pA.s=AaK9Drx5dd249uYSnGJguA.r=21.Kxt6Nys44SA`

### Car 01
- Price: free
- Triangles: 3,970 (vertices 4,086)
- Materials: 1
- Textures: 2 PNGs: main texture 544 KB, emission 56 KB
- File size: 726 KB
- Unity version: 6000.4 (URP, HDRP, Built-in)
- What it gives the game: a more detailed low-poly car with one material and a night-light emission map. Use it for hero traffic near the player.
- Pack: https://assetstore.unity.com/packages/slug/388800
- `assetId`: `01a1a3b7-a322-76cf-abc5-6280c4c7b886`
- `detailsId`: `alt1.a=AaGjt6Mids-rxWKAxMe4hg.s=AaK9Drx5dd249uYSnGJguA.r=1._i2OYcwb7js`

## 5. Sky, water and clouds

**My pick:** UNS_Water_Flat. 2 triangles, 22 KB, no textures. Add rpgpp_lt_sky_01 for a sky.

Note: the free URP catalogue returned no material-class water, sky or cloud assets in this search. These picks are sky domes, sky boxes and water planes that come with their own URP material or shader.

### UNS_Water_Flat
- Price: free
- Triangles: 2 (vertices 4)
- Materials: 1
- Textures: none
- File size: 22 KB
- Unity version: 6000.5 (URP)
- What it gives the game: a flat water plane with its own URP material. It is the lightest water base for the phone, and you can add a simple wave or reflection shader later.
- Pack: https://assetstore.unity.com/packages/slug/176906
- `assetId`: `01a12158-66e4-71ab-aea4-d6178bd17328`
- `detailsId`: `alt1.a=AaEhWGbkcauupNYXi9FzKA.s=AaK9E4E3dxKMpGhEoHfzlg.r=11.sqz5t1gPK7A`

### rpgpp_lt_sky_01
- Price: free
- Triangles: 154 (vertices 307)
- Materials: 1
- Textures: 1 TGA, 10 KB (`rpgpp_lt_sky_a.tga`)
- File size: 35 KB
- Unity version: 6000.6 (URP)
- What it gives the game: a low-poly sky dome with a tiny sky texture. Very light, and it fits the low-poly look of the palms and props above.
- Pack: https://assetstore.unity.com/packages/slug/148410
- `assetId`: `508b4d81-cbf6-4b32-bfbb-e3f8f966c680`
- `detailsId`: `alt1.a=UItNgcv2SzK_u-P4-WbGgA.s=AaK9E3kfcgS7exfBJdYvFg.r=3.vdBbngwmQE0`

### Day-Night-Manager
- Price: free
- Triangles: 768 (vertices 441)
- Materials: 3 (sky, clouds, moon)
- Textures: 3 PNGs: Clouds cubemap 2.2 MB, sky layer 1.3 MB, moon 1.7 MB
- File size: 5.5 MB
- Unity version: 6000.0 (URP)
- What it gives the game: a sky box with clouds, moon, stars, fog control and a day/night setup. It gives you clouds and a night sky in one pack, but the 5.5 MB of textures is the heaviest item on this list, so compress or resize them first.
- Pack: https://assetstore.unity.com/packages/slug/379910
- `assetId`: `01a1a3c7-08d9-7678-b9a3-e270bbb2bc38`
- `detailsId`: `alt1.a=AaGjxwjZdni5o-Jwu7K8OA.s=AaK9E3kfcgS7exfBJdYvFg.r=7.71HHGzt77e0`

Other option: Water_Plane (200 triangles, 927 KB, no big textures, Unity 2021.2, URP) comes with a reflection and refraction water shader graph. It may cost more frame time on the phone than UNS_Water_Flat.
