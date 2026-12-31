using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// v0.4.1 setup pass:
//  - new lit character materials (skin / hair / cloth with roughness + cloth weave normal) for the Blender hero and peds
//  - imports V041_Hero.fbx (humanoid), V041_Ped.fbx (modular ped), V041_SportCar.fbx, V041_FishingBoat.fbx
//  - swaps the player model, rebuilds the FleeingDriver prefab, swaps the hero car body + wheels
//  - places the moored fishing boat and runs the coastal ridge + docks detail builders
public static class V041Builder
{
    public const string V041 = "Assets/ViceCity/V041";
    public const string MatDir = V041 + "/Materials";
    public const string ModelsDir = V041 + "/Models";
    public const string HeroFbx = ModelsDir + "/Characters/V041_Hero.fbx";
    public const string PedFbx = "Assets/ViceCity/Resources/Characters/V041_Ped.fbx";
    public const string CarFbx = ModelsDir + "/V041_SportCar.fbx";
    public const string BoatFbx = ModelsDir + "/V041_FishingBoat.fbx";
    public const string ScenePath = "Assets/Scenes/ViceCity.unity";
    public const string ThirdPersonController = "Assets/GamedevDreamer/Controller/ThirdPersonController/Character/Animations/ThirdPerson.controller";
    const string ClothNormal = "Assets/ViceCity/Resources/Characters/T_Cloth_N.png";
    const string DriverPrefabPath = "Assets/ViceCity/Resources/FleeingDriver.prefab";

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = Path.GetDirectoryName(path).Replace('\\', '/');
        string name = Path.GetFileName(path);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, name);
    }

    static Scene OpenScene()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (scene.path != ScenePath) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        return scene;
    }

    static void SaveScene(Scene scene)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
    }

    static Material Lit(string name, Color c, float metallic, float smoothness, bool cloth = false, float bump = 0.5f,
        Color? emission = null, float emissionBoost = 1f, float fill = 0f)
    {
        Shader sh = Shader.Find("Universal Render Pipeline/Lit");
        if (sh == null) sh = Shader.Find("Standard");
        EnsureFolder(MatDir);
        string path = MatDir + "/" + name + ".mat";
        // v0.4.1: update the material asset IN PLACE (same object / GUID, keywords set on the live asset).
        // EditorUtility.CopySerialized into an existing material kept the YAML keyword but lost it at runtime,
        // so the self-fill emission never rendered until the asset was re-set through the material API.
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = m == null;
        if (isNew) m = new Material(sh);
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Metallic", metallic);
        m.SetFloat("_Smoothness", smoothness);
        var n = cloth ? AssetDatabase.LoadAssetAtPath<Texture2D>(ClothNormal) : null;
        if (n != null)
        {
            m.SetTexture("_BumpMap", n);
            m.SetFloat("_BumpScale", bump);
            m.EnableKeyword("_NORMALMAP");
        }
        else m.DisableKeyword("_NORMALMAP");
        if (emission.HasValue || fill > 0f)
        {
            // A small self-fill keeps characters readable when they are backlit at golden hour.
            Color e = emission ?? c * fill;
            e.a = 1f;
            m.SetColor("_EmissionColor", e * emissionBoost);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            m.SetColor("_EmissionColor", Color.black);
            m.DisableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
        }
        m.name = name;
        if (isNew) AssetDatabase.CreateAsset(m, path);
        else EditorUtility.SetDirty(m);
        return m;
    }

    // ---------------------------------------------------------------- materials
    public static void Materials()
    {
        // hero / pedestrian character materials
        Lit("MI_V041_Hero_Skin", new Color(0.80f, 0.56f, 0.40f), 0f, 0.40f, fill: 0.08f);
        Lit("MI_V041_Hero_Hair", new Color(0.11f, 0.075f, 0.055f), 0f, 0.45f, false, 1f, fill: 0.04f);
        Lit("MI_V041_Hero_Jacket", new Color(0.05f, 0.46f, 0.48f), 0f, 0.24f, true, 0.5f, fill: 0.16f);
        Lit("MI_V041_Hero_Tee", new Color(0.93f, 0.91f, 0.86f), 0f, 0.16f, true, 0.4f, fill: 0.14f);
        Lit("MI_V041_Hero_Pants", new Color(0.15f, 0.20f, 0.34f), 0f, 0.16f, true, 0.55f, fill: 0.18f);
        Lit("MI_V041_Hero_Shoes", new Color(0.90f, 0.89f, 0.85f), 0f, 0.46f, fill: 0.05f);
        Lit("MI_V041_Hero_EyeWhite", new Color(0.93f, 0.93f, 0.90f), 0f, 0.78f);
        Lit("MI_V041_Hero_Iris", new Color(0.22f, 0.13f, 0.07f), 0f, 0.82f);
        Lit("MI_V041_Hero_Lips", new Color(0.66f, 0.33f, 0.29f), 0f, 0.36f);

        // shared ped / driver materials (runtime peds build their own palette materials; these are for the driver prefab)
        Lit("MI_V041_Ped_Skin", new Color(0.76f, 0.52f, 0.37f), 0f, 0.38f, fill: 0.08f);
        Lit("MI_V041_Ped_Hair", new Color(0.10f, 0.075f, 0.06f), 0f, 0.42f, fill: 0.04f);
        Lit("MI_V041_Driver_Shirt", new Color(0.30f, 0.17f, 0.12f), 0f, 0.22f, true, 0.5f, fill: 0.16f);
        Lit("MI_V041_Driver_Pants", new Color(0.16f, 0.19f, 0.27f), 0f, 0.16f, true, 0.5f, fill: 0.18f);
        Lit("MI_V041_Ped_Shoes", new Color(0.16f, 0.12f, 0.09f), 0f, 0.35f, fill: 0.05f);

        // hero sports car
        Lit("MI_V041_Car_Body", new Color(0.62f, 0.045f, 0.035f), 0.55f, 0.86f);
        Lit("MI_V041_Car_Plastic", new Color(0.035f, 0.035f, 0.04f), 0f, 0.40f);
        Lit("MI_V041_Car_Chrome", new Color(0.80f, 0.82f, 0.86f), 1.0f, 0.88f);
        Lit("MI_V041_Car_Glass", new Color(0.025f, 0.04f, 0.055f), 0.8f, 0.95f);
        Lit("MI_V041_Car_Interior", new Color(0.055f, 0.05f, 0.048f), 0f, 0.25f);
        Lit("MI_V041_Car_UnderCar", new Color(0.018f, 0.018f, 0.02f), 0.1f, 0.15f);
        Lit("MI_V041_Car_Front_Light", new Color(0.88f, 0.88f, 0.82f), 0.4f, 0.92f, false, 1f, new Color(1.5f, 1.4f, 1.1f), 1.4f);
        Lit("MI_V041_Car_Rear_Light", new Color(0.42f, 0.035f, 0.025f), 0.3f, 0.86f, false, 1f, new Color(2.2f, 0.13f, 0.07f), 1.5f);
        Lit("MI_V041_Car_Plate", new Color(0.86f, 0.87f, 0.90f), 0.1f, 0.38f);
        Lit("MI_V041_Car_Tire", new Color(0.028f, 0.028f, 0.03f), 0f, 0.24f);
        Lit("MI_V041_Car_Rim", new Color(0.70f, 0.72f, 0.76f), 0.9f, 0.80f);

        // fishing boat
        Lit("MI_V041_Boat_Hull", new Color(0.86f, 0.86f, 0.82f), 0.05f, 0.55f);
        Lit("MI_V041_Boat_Bottom", new Color(0.36f, 0.06f, 0.05f), 0f, 0.35f);
        Lit("MI_V041_Boat_Deck", new Color(0.62f, 0.48f, 0.32f), 0f, 0.25f);
        Lit("MI_V041_Boat_Cabin", new Color(0.84f, 0.84f, 0.80f), 0.05f, 0.5f);
        Lit("MI_V041_Boat_Trim", new Color(0.07f, 0.16f, 0.36f), 0.25f, 0.45f);
        Lit("MI_V041_Boat_Window", new Color(0.04f, 0.07f, 0.10f), 0.75f, 0.92f);
        Lit("MI_V041_Boat_Plastic", new Color(0.04f, 0.04f, 0.045f), 0f, 0.3f);
        Lit("MI_V041_Boat_Rope", new Color(0.68f, 0.58f, 0.38f), 0f, 0.08f);
        Lit("MI_V041_Boat_Crate", new Color(0.10f, 0.36f, 0.60f), 0.1f, 0.35f);

        AssetDatabase.SaveAssets();
        Debug.Log("[V041] materials done");
    }

    // ---------------------------------------------------------------- model import
    static void Remap(ModelImporter mi, string slot, string matPath)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null) { Debug.LogWarning("[V041] remap material missing " + matPath); return; }
        mi.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), slot), mat);
    }

    public static void ImportModels()
    {
        AssetDatabase.Refresh();

        // ---- hero (humanoid)
        var hi = AssetImporter.GetAtPath(HeroFbx) as ModelImporter;
        if (hi == null) Debug.LogError("[V041] hero FBX missing: " + HeroFbx);
        else
        {
            hi.animationType = ModelImporterAnimationType.Human;
            hi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            hi.importAnimation = false;
            hi.importBlendShapes = false;
            hi.optimizeGameObjects = false;
            hi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            hi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            string[] slots = { "Skin", "Hair", "Shirt", "Shirt2", "Pants", "Shoes", "Eyes", "Iris", "Lips" };
            string[] mats = { "MI_V041_Hero_Skin", "MI_V041_Hero_Hair", "MI_V041_Hero_Jacket", "MI_V041_Hero_Tee", "MI_V041_Hero_Pants", "MI_V041_Hero_Shoes", "MI_V041_Hero_EyeWhite", "MI_V041_Hero_Iris", "MI_V041_Hero_Lips" };
            for (int i = 0; i < slots.Length; i++) Remap(hi, slots[i], MatDir + "/" + mats[i] + ".mat");
            hi.SaveAndReimport();
        }

        // ---- ped (modular parts, generic)
        var pi = AssetImporter.GetAtPath(PedFbx) as ModelImporter;
        if (pi == null) Debug.LogError("[V041] ped FBX missing: " + PedFbx);
        else
        {
            pi.animationType = ModelImporterAnimationType.None;
            pi.importAnimation = false;
            pi.importBlendShapes = false;
            pi.optimizeGameObjects = false;
            pi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            pi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            pi.SaveAndReimport();
        }

        // ---- sports car
        var ci = AssetImporter.GetAtPath(CarFbx) as ModelImporter;
        if (ci == null) Debug.LogError("[V041] car FBX missing: " + CarFbx);
        else
        {
            ci.animationType = ModelImporterAnimationType.None;
            ci.importAnimation = false;
            ci.importBlendShapes = false;
            ci.importCameras = false;
            ci.importLights = false;
            ci.optimizeGameObjects = false;
            ci.isReadable = false;
            ci.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            ci.materialLocation = ModelImporterMaterialLocation.InPrefab;
            string[] slots = { "Car_Body", "Plastic", "Chrome", "Glass", "Interior", "Under_Car", "Front_Light", "Rear_Light", "Plate", "Tire", "Rim" };
            string[] mats = { "MI_V041_Car_Body", "MI_V041_Car_Plastic", "MI_V041_Car_Chrome", "MI_V041_Car_Glass", "MI_V041_Car_Interior", "MI_V041_Car_UnderCar", "MI_V041_Car_Front_Light", "MI_V041_Car_Rear_Light", "MI_V041_Car_Plate", "MI_V041_Car_Tire", "MI_V041_Car_Rim" };
            for (int i = 0; i < slots.Length; i++) Remap(ci, slots[i], MatDir + "/" + mats[i] + ".mat");
            ci.meshCompression = ModelImporterMeshCompression.Off;
            ci.SaveAndReimport();
        }

        // ---- fishing boat
        var bi = AssetImporter.GetAtPath(BoatFbx) as ModelImporter;
        if (bi == null) Debug.LogError("[V041] boat FBX missing: " + BoatFbx);
        else
        {
            bi.animationType = ModelImporterAnimationType.None;
            bi.importAnimation = false;
            bi.importBlendShapes = false;
            bi.importCameras = false;
            bi.importLights = false;
            bi.optimizeGameObjects = false;
            bi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
            bi.materialLocation = ModelImporterMaterialLocation.InPrefab;
            string[] slots = { "Boat_Hull", "Boat_Bottom", "Boat_Deck", "Boat_Cabin", "Boat_Trim", "Boat_Window", "Boat_Plastic", "Boat_Rope", "Boat_Crate" };
            for (int i = 0; i < slots.Length; i++) Remap(bi, slots[i], MatDir + "/MI_V041_" + slots[i] + ".mat");
            bi.SaveAndReimport();
        }

        foreach (string p in new[] { "Assets/ViceCity/Textures/V041/T_RidgeRock.png", "Assets/ViceCity/Textures/V041/T_RidgeScrub.png", "Assets/ViceCity/Textures/V041/T_RidgeSand.png", ClothNormal })
        {
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti != null && ti.textureType != TextureImporterType.NormalMap && p.EndsWith("_N.png"))
            {
                ti.textureType = TextureImporterType.NormalMap;
                ti.SaveAndReimport();
            }
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[V041] models imported");
    }

    // ---------------------------------------------------------------- avatar fallback
    static Avatar BuildHeroAvatar(GameObject model)
    {
        string[] humanNames = {
            "Hips", "Spine", "Chest", "Neck", "Head",
            "LeftShoulder", "LeftUpperArm", "LeftLowerArm", "LeftHand",
            "RightShoulder", "RightUpperArm", "RightLowerArm", "RightHand",
            "LeftUpperLeg", "LeftLowerLeg", "LeftFoot", "LeftToes",
            "RightUpperLeg", "RightLowerLeg", "RightFoot", "RightToes" };
        var all = model.GetComponentsInChildren<Transform>(true);
        var byName = new Dictionary<string, Transform>();
        foreach (var t in all) if (!byName.ContainsKey(t.name)) byName[t.name] = t;
        var hb = new List<HumanBone>();
        foreach (string hn in humanNames)
        {
            if (!byName.ContainsKey(hn)) { Debug.LogError("[V041] avatar bone missing " + hn); continue; }
            hb.Add(new HumanBone { boneName = hn, humanName = hn, limit = new HumanLimit { useDefaultValues = true } });
        }
        var sk = new List<SkeletonBone>();
        sk.Add(new SkeletonBone { name = model.name, position = Vector3.zero, rotation = Quaternion.identity, scale = Vector3.one });
        foreach (var t in all)
        {
            if (t == model.transform) continue;
            sk.Add(new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale });
        }
        var hd = new HumanDescription
        {
            human = hb.ToArray(), skeleton = sk.ToArray(),
            upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
            armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false
        };
        var av = AvatarBuilder.BuildHumanAvatar(model, hd);
        if (av == null) { Debug.LogError("[V041] BuildHumanAvatar returned null"); return null; }
        av.name = "V041_HeroAvatar";
        string path = MatDir + "/V041_HeroAvatar.asset";
        if (AssetDatabase.LoadAssetAtPath<Avatar>(path) != null) AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(av, path);
        Debug.Log("[V041] built hero avatar valid=" + av.isValid + " human=" + av.isHuman);
        return av;
    }

    // ---------------------------------------------------------------- player hero
    public static void Hero()
    {
        var scene = OpenScene();
        var playerGo = GameObject.Find("Player");
        if (playerGo == null) { Debug.LogError("[V041] Player not found"); return; }
        var model = playerGo.transform.Find("Model");
        if (model == null) { Debug.LogError("[V041] Player/Model not found"); return; }

        foreach (string nm in new[] { "Human", "Torso", "ArmL", "ArmR", "LegL", "LegR" })
        {
            Transform old = model.Find(nm);
            if (old != null) Object.DestroyImmediate(old.gameObject);
        }

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(HeroFbx);
        if (prefab == null) { Debug.LogError("[V041] hero prefab missing"); return; }
        var human = (GameObject)PrefabUtility.InstantiatePrefab(prefab, model);
        human.name = "Human";
        human.transform.localPosition = Vector3.zero;
        human.transform.localRotation = Quaternion.identity;
        human.transform.localScale = Vector3.one;

        var anim = human.GetComponent<Animator>();
        if (anim == null) anim = human.AddComponent<Animator>();
        Avatar avatar = anim.avatar;
        if (avatar == null)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(HeroFbx)) if (o is Avatar a && avatar == null) avatar = a;
        }
        if (avatar == null || !avatar.isValid || !avatar.isHuman)
        {
            var built = BuildHeroAvatar(prefab);
            if (built != null) avatar = built;
        }
        anim.avatar = avatar;
        anim.applyRootMotion = false;
        anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        anim.updateMode = AnimatorUpdateMode.Normal;
        var ctrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ThirdPersonController);
        if (ctrl != null) anim.runtimeAnimatorController = ctrl;

        var rig = human.GetComponent<PlayerRig>();
        if (rig == null) rig = human.AddComponent<PlayerRig>();
        rig.animator = anim;

        // weapon anchor under the right hand bone
        Transform hand = null;
        foreach (var t in human.GetComponentsInChildren<Transform>(true))
            if (t.name == "RightHand" || t.name.IndexOf("RightHand", System.StringComparison.OrdinalIgnoreCase) >= 0) { hand = t; break; }
        var anchorGo = new GameObject("ArmR");
        if (hand != null)
        {
            // v0.4.1: WeaponSystem builds every gun with its grip 0.5 m along the holder's -Y and its barrel along
            // the holder's +Z (after the gun's own 78 deg X tilt). The new rig's RightHand bone has +Y along the
            // fingers, so this anchor puts the grip in the palm and the barrel along the fingers: in the idle pose
            // the gun hangs beside the leg, in the aim pose it points at the target.
            anchorGo.transform.SetParent(hand, false);
            anchorGo.transform.localPosition = new Vector3(0f, -0.41f, -0.08f);
            anchorGo.transform.localRotation = Quaternion.Euler(-168f, 0f, 0f);
            anchorGo.transform.localScale = Vector3.one;
        }
        else anchorGo.transform.SetParent(human.transform, false);

        var player = playerGo.GetComponent<PlayerController>();
        if (player != null)
        {
            player.rig = rig;
            player.torso = null; player.armL = null; player.armR = anchorGo.transform; player.legL = null; player.legR = null;
            EditorUtility.SetDirty(player);
        }
        EditorUtility.SetDirty(rig);
        SaveScene(scene);
        var smr = human.GetComponentInChildren<SkinnedMeshRenderer>();
        Debug.Log("[V041] hero placed: avatar=" + (avatar != null ? avatar.name + " valid=" + avatar.isValid + " human=" + avatar.isHuman : "null")
            + " hand=" + (hand != null ? hand.name : "null") + " controller=" + (anim.runtimeAnimatorController != null)
            + " smr=" + (smr != null ? smr.sharedMesh.name + " mats=" + string.Join(",", smr.sharedMaterials.Select(m => m != null ? m.name : "null")) : "none"));
    }

    // ---------------------------------------------------------------- fleeing driver prefab
    public static void DriverPrefab()
    {
        GameObject template = AssetDatabase.LoadAssetAtPath<GameObject>(PedFbx);
        if (template == null) { Debug.LogError("[V041] ped FBX missing for driver prefab"); return; }
        var mats = new Dictionary<string, Material>();
        foreach (var kv in new[] {
            new KeyValuePair<string, string>("Skin", "MI_V041_Ped_Skin"), new KeyValuePair<string, string>("Hair", "MI_V041_Ped_Hair"),
            new KeyValuePair<string, string>("Shirt", "MI_V041_Driver_Shirt"), new KeyValuePair<string, string>("Pants", "MI_V041_Driver_Pants"),
            new KeyValuePair<string, string>("Shoes", "MI_V041_Ped_Shoes"), new KeyValuePair<string, string>("Eyes", "MI_V041_Hero_EyeWhite"),
            new KeyValuePair<string, string>("Iris", "MI_V041_Hero_Iris"), new KeyValuePair<string, string>("Lips", "MI_V041_Hero_Lips") })
            mats[kv.Key] = AssetDatabase.LoadAssetAtPath<Material>(MatDir + "/" + kv.Value + ".mat");

        var root = new GameObject("FleeingDriver");
        var inst = (GameObject)PrefabUtility.InstantiatePrefab(template);
        inst.name = "Model";
        inst.transform.SetParent(root.transform, false);
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one;
        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
        {
            var src = r.sharedMaterials;
            var dst = new Material[src.Length];
            for (int i = 0; i < src.Length; i++)
            {
                string slot = src[i] != null ? src[i].name : "";
                Material m;
                if (!mats.TryGetValue(slot, out m)) m = mats["Shirt"];
                dst[i] = m;
            }
            r.sharedMaterials = dst;
        }
        string dir = Path.GetDirectoryName(DriverPrefabPath).Replace('\\', '/');
        EnsureFolder(dir);
        PrefabUtility.SaveAsPrefabAsset(root, DriverPrefabPath);
        Object.DestroyImmediate(root);
        Debug.Log("[V041] FleeingDriver prefab rebuilt from V041_Ped");
    }

    // ---------------------------------------------------------------- hero car
    public static void Car()
    {
        var scene = OpenScene();
        var carGo = GameObject.Find("SportsCar");
        if (carGo == null) { Debug.LogError("[V041] SportsCar not found"); return; }
        var visual = carGo.transform.Find("Visual");
        if (visual == null) { Debug.LogError("[V041] SportsCar/Visual not found"); return; }
        for (int i = visual.childCount - 1; i >= 0; i--) Object.DestroyImmediate(visual.GetChild(i).gameObject);
        var oldLg = visual.GetComponent<LODGroup>();
        if (oldLg != null) Object.DestroyImmediate(oldLg);

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CarFbx);
        if (prefab == null) { Debug.LogError("[V041] car prefab missing"); return; }
        // Plain clone (not a prefab instance) so the FBX children can be moved directly under Visual:
        // CarController expects Visual/Body (body roll/pitch) and Visual/Wheel_*.
        var inst = Object.Instantiate(prefab, visual, false);
        inst.name = "V041_SportCar_Src";
        inst.transform.localPosition = Vector3.zero;
        inst.transform.localRotation = Quaternion.identity;
        inst.transform.localScale = Vector3.one;
        // move the FBX children (Body, Wheel_FL, ...) directly under Visual so CarController finds Visual/Body
        var kids = new List<Transform>();
        foreach (Transform ch in inst.transform) kids.Add(ch);
        foreach (var ch in kids)
        {
            var lp = ch.localPosition; var lr = ch.localRotation; var ls = ch.localScale;
            ch.SetParent(visual, false);
            ch.localPosition = lp; ch.localRotation = lr; ch.localScale = ls;
        }
        Object.DestroyImmediate(inst);

        Transform body = visual.Find("Body");
        Transform wfl = visual.Find("Wheel_FL"), wfr = visual.Find("Wheel_FR"), wrl = visual.Find("Wheel_RL"), wrr = visual.Find("Wheel_RR");
        foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
        }
        var car = carGo.GetComponent<CarController>();
        if (car != null)
        {
            if (body != null && wfl != null && wfr != null && wrl != null && wrr != null)
            {
                car.frontWheels = new[] { wfl, wfr };
                car.rearWheels = new[] { wrl, wrr };
            }
            car.wheelRadius = 0.341f;
            EditorUtility.SetDirty(car);
        }
        SaveScene(scene);
        Debug.Log("[V041] hero car swapped: body=" + (body != null) + " wheels=" + (wfl != null) + "," + (wfr != null) + "," + (wrl != null) + "," + (wrr != null)
            + " wheelFL rot=" + (wfl != null ? wfl.localEulerAngles.ToString("0.0") + " pos=" + wfl.localPosition.ToString("0.00") : "?")
            + " bodyMats=" + (body != null ? string.Join(",", body.GetComponent<Renderer>().sharedMaterials.Select(m => m != null ? m.name : "null")) : "?"));
    }

    // ---------------------------------------------------------------- moored fishing boat
    public static void PlaceBoat()
    {
        var scene = OpenScene();
        var mapRoot = GameObject.Find("Map v003 (Bigger City)");
        if (mapRoot == null) { Debug.LogError("[V041] map root missing"); return; }
        var old = mapRoot.transform.Find("Moored Fishing Boat (v0.4.1)");
        if (old != null) Object.DestroyImmediate(old.gameObject);
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BoatFbx);
        if (prefab == null) { Debug.LogError("[V041] boat prefab missing"); return; }
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, mapRoot.transform);
        go.name = "Moored Fishing Boat (v0.4.1)";
        go.transform.localPosition = new Vector3(-347.45f, 0.92f, 6f);      // v0.4.1: raised so the deck clears the quay parapet
        go.transform.localRotation = Quaternion.Euler(0f, 3f, 0f);
        go.transform.localScale = Vector3.one;
        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
        {
            r.shadowCastingMode = ShadowCastingMode.On;
            r.receiveShadows = true;
        }
        SaveScene(scene);
        Debug.Log("[V041] boat placed");
    }

    // ---------------------------------------------------------------- run all
    public static void All()
    {
        Materials();
        ImportModels();
        Hero();
        DriverPrefab();
        Car();
        ViceCityBuilder.V041Materials();
        ViceCityBuilder.V041Hills();
        ViceCityBuilder.V041Docks();
        PlaceBoat();
        AssetDatabase.SaveAssets();
        Debug.Log("[V041] All done");
    }
}
