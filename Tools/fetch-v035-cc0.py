"""v0.3.5 CC0 texture fetch (Poly Haven + ambientCG, 1K).

Downloads raw CC0 maps into Assets/ViceCity/Textures/V035/CC0/ :
  Poly Haven: _BC.png (diffuse), _N.png (nor_gl), _Rough.png, _AO.png, _Metal.png (if present)
  ambientCG : unzipped 1K-JPG maps named <asset>_Color.jpg, _NormalGL.jpg, _Roughness.jpg, _AmbientOcclusion.jpg, _Displacement.jpg
V035Builder.PackPBR() then packs R=metallic, G=AO, A=smoothness (inverted roughness) into *_G.png.
"""
import io, json, os, sys, urllib.request, zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "ViceCity", "Textures", "V035", "CC0")
os.makedirs(OUT, exist_ok=True)
UA = {"User-Agent": "gta-mobile-build/1.0"}

def get(url, timeout=120):
    req = urllib.request.Request(url, headers=UA)
    return urllib.request.urlopen(req, timeout=timeout).read()

POLYHAVEN = {
    "worn_asphalt": ["Diffuse", "nor_gl", "Rough", "AO"],
    "concrete_pavement": ["Diffuse", "nor_gl", "Rough", "AO"],
    "brushed_concrete": ["Diffuse", "nor_gl", "Rough", "AO"],
    "white_stucco": ["Diffuse", "nor_gl", "Rough", "AO"],
    "coast_sand_01": ["Diffuse", "nor_gl", "Rough", "AO"],
}
MAPNAME = {"Diffuse": "BC", "nor_gl": "N", "Rough": "Rough", "AO": "AO", "Metal": "Metal"}

for asset, maps in POLYHAVEN.items():
    files = json.loads(get("https://api.polyhaven.com/files/" + asset))
    for m in maps:
        if m not in files:
            print("polyhaven", asset, m, "missing"); continue
        url = files[m]["1k"]["png"]["url"]
        dst = os.path.join(OUT, asset + "_" + MAPNAME[m] + ".png")
        if os.path.exists(dst) and os.path.getsize(dst) > 1000:
            print("have", os.path.basename(dst)); continue
        data = get(url)
        open(dst, "wb").write(data)
        print("polyhaven", asset, MAPNAME[m], len(data), "bytes  (CC0, polyhaven.com/a/" + asset + ")")

AMBIENTCG = {
    "Asphalt033": ["Color", "NormalGL", "Roughness"],
    "Ground054": ["Color", "NormalGL", "Roughness"],
}
for asset, want in AMBIENTCG.items():
    url = "https://ambientcg.com/get?file=%s_1K-JPG.zip" % asset
    try:
        data = get(url)
        zf = zipfile.ZipFile(io.BytesIO(data))
        for n in zf.namelist():
            base = os.path.basename(n)
            for w in want:
                if base.endswith("_%s.jpg" % w):
                    dst = os.path.join(OUT, asset + "_" + w + ".jpg")
                    if not os.path.exists(dst):
                        open(dst, "wb").write(zf.read(n))
                    print("ambientcg", asset, w, os.path.getsize(dst), "bytes  (CC0, ambientcg.com/a/" + asset + ")")
    except Exception as e:
        print("ambientcg FAIL", asset, e)
