using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the whole scene from the models and pictures: menu Game > Rebuild scene.
public static class SceneMaker
{
    public const string ScenePath = "Assets/Playground.unity", LoadingPath = "Assets/Loading.unity";
    const string Made = "Assets/Generated";
    static readonly Color Night = new Color(0.030f, 0.042f, 0.060f), Lamp = new Color(1, 0.72f, 0.38f, 0.26f);
    static readonly Vector3 FlickerLamp = new Vector3(-11.82f, 5.75f, -14.21f); // this lamp is not in the baked light

    // Glowing bulbs of the lamps that never fail
    static readonly float[,] Lamps = { { -4.8f, 5.8f, 2 }, { 5.96f, 5.8f, -10.4f }, { 25.8f, 5.8f, 3 }, { 4, 5.8f, 29.2f }, { -26.96f, 5.8f, 8.6f },
        { 17.41f, 5.8f, 27.13f }, { 4.96f, 5.8f, 51.6f }, { -6.4f, 5.8f, -37.96f }, { 35.04f, 5.8f, -38.4f }, { -41.6f, 5.8f, -42.04f },
        { 42.2f, 5.8f, 14 }, { -40.04f, 5.8f, -4.4f }, { -38.04f, 5.8f, 32.6f }, { 34.04f, 5.8f, 37.4f }, { 42.04f, 5.8f, -13.4f } };
    // Both fort towers, the HELP blocks, dome, monkey bars, doll, pipe, teddy, spinner and gate,
    // then the net top, elephant, caterpillar, carousel roof, a playhouse, the highest stump and a hill
    // Pairs of eyes between the trees outside the fence; they close when you come near
    static readonly float[,] Eyes = { { -65, 2.3f, -12 }, { -16, 2.5f, -66 }, { 18, 2.1f, -65 }, { 66, 2.6f, 5 }, { -66, 2.2f, 30 }, { 22, 2.4f, 65 }, { 65, 2.3f, -40 }, { -30, 2.2f, 66 } };

    // The corners of a hand that stick out furthest in any direction, in hand space.
    static Vector3[] Corners(Mesh mesh, string[] bones, string bone)
    {
        int id = System.Array.IndexOf(bones, bone);
        var weights = mesh.boneWeights;
        var toHand = Rest(bone).inverse;
        var all = mesh.vertices.Where((_, i) => weights[i].boneIndex0 == id && weights[i].weight0 > 0.5f).Select(v => G.U(toHand.MultiplyPoint3x4(v))).ToArray();
        var found = new HashSet<Vector3>();
        for (int k = 0; k < 120; k++) // directions spread evenly over a ball
        {
            float y = 1 - (k + 0.5f) / 60, r = Mathf.Sqrt(1 - y * y), a = k * 2.399963f;
            var d = new Vector3(r * Mathf.Cos(a), y, r * Mathf.Sin(a));
            found.Add(all.OrderByDescending(v => Vector3.Dot(v, d)).First());
        }
        return found.ToArray();
    }

    // Red and green light by the worst toys. Places are in map coordinates.
    static Mood.Glow[] Glows()
    {
        Color red = new Color(1, 0.10f, 0.05f), green = new Color(0.35f, 1, 0.25f);
        Mood.Glow At(float x, float y, float z, Color c, float reach) => new Mood.Glow { at = new Vector3(x, y, z), color = c, reach = reach };
        return new[] { At(0, 1.6f, 55, red, 11), At(-22.6f, 0.9f, 18.6f, red, 7), At(-4.6f, 0.8f, 18.2f, red, 7), At(-17.5f, 2.5f, -15.5f, red, 10), At(45, 2.2f, -38.5f, red, 9),
            At(-46, 2.6f, 2, green, 10), At(47, 1.0f, 9.5f, green, 9), At(-46, 1.2f, -46, green, 8), At(24, 0.9f, -15, green, 8), At(6.5f, 0.5f, 22.4f, green, 7) };
    }

    static IEnumerable<Vector3> Spots(float[,] a) { for (int i = 0; i < a.GetLength(0); i++) yield return G.U(new Vector3(a[i, 0], a[i, 1], a[i, 2])); }

    static T Save<T>(T thing, string name) where T : Object
    {
        AssetDatabase.CreateAsset(thing, Made + "/" + name + (thing is Mesh ? ".mesh" : ".mat"));
        return thing;
    }

    static Texture2D Picture(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Textures/" + name + ".png");

    static Material Paint(string shader, string name, string picture)
    {
        var m = new Material(Shader.Find(shader));
        if (picture != null) m.mainTexture = Picture(picture);
        return Save(m, name);
    }

    static GameObject Show(string name, Mesh mesh, Material mat, Transform parent, Vector3 at)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = at;
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        var r = g.AddComponent<MeshRenderer>();
        r.sharedMaterial = mat;
        Plain(r);
        return g;
    }

    static void Plain(Renderer r)
    {
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
        r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
    }

    static Material Sprite(string name, string picture, Color c, bool add, bool fog, bool flat = false, bool lamp = false)
    {
        var m = Paint("Game/Sprite", name, picture);
        m.color = c;
        m.SetFloat("_Dst", add ? 1 : 10); m.SetFloat("_Fogged", fog ? 1 : 0); m.SetFloat("_Flat", flat ? 1 : 0); m.SetFloat("_Lamp", lamp ? 1 : 0);
        return m;
    }

    [MenuItem("Game/Rebuild scene")]
    public static void Make()
    {
        AssetDatabase.DeleteAsset(Made);
        AssetDatabase.CreateFolder("Assets", "Generated");
        Import();
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        NoSky();

        var game = new GameObject("Game").AddComponent<Game>();
        game.playground = Playground();
        game.mood = game.gameObject.AddComponent<Mood>();
        game.mood.glows = Glows();
        game.monster = Monster();
        var fur = Paint("Game/Monkey", "monkey_body", "body");
        var face = Paint("Game/Monkey", "monkey_face", "face");
        var model = new Glb("Assets/Models/ape.glb.bytes");
        var parts = model.Nodes.Where(n => n.mesh >= 0).ToDictionary(n => n.name, n => Save(model.Build(n), "ape_" + n.name));
        foreach (var s in new[] { "Skin", "SkinOwn" }) parts[s].bindposes = model.Bones().Select(b => Rest(b).inverse).ToArray();
        game.playerApe = Monkey("Player monkey", parts, model.Bones(), fur, null);
        game.buddyApe = Monkey("Buddy", parts, model.Bones(), fur, face);

        var cam = new GameObject("Head camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.gameObject.AddComponent<AudioListener>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Night;
        cam.nearClipPlane = 0.05f; cam.farClipPlane = 400;
        cam.transform.position = new Vector3(0, 1.6f, 0);
        cam.allowHDR = false;
        game.cam = cam;
        game.updateLabel = Label("Update notice", cam.transform, new Vector3(0, -0.35f, 0.8f), 36, new Color(1, 0.85f, 0.2f));
        game.menu = new GameObject("Menu").AddComponent<Menu>();
        game.menu.quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        game.menu.paint = Paint("Game/Menu", "menu", null);
        game.menu.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        game.versionCode = AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/version_code.txt");

        EditorSceneManager.SaveScene(scene, ScenePath);
        LoadingScreen(game);
        EditorSceneManager.OpenScene(ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(LoadingPath, true), new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[game] scenes built");
    }

    static void NoSky()
    {
        RenderSettings.fog = false; // the shaders do their own fog
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
    }

    // The app starts here: the signs, a lamp and a copy of the monster in the dark. It has to stay small, because nothing covers its own loading.
    static void LoadingScreen(Game game)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        UnityEngine.SceneManagement.SceneManager.SetActiveScene(scene);
        NoSky();
        var it = new GameObject("Loading").AddComponent<Loading>();
        var cam = it.cam = new GameObject("Head camera") { tag = "MainCamera" }.AddComponent<Camera>();
        cam.transform.SetParent(it.transform, false);
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        cam.nearClipPlane = 0.05f; cam.farClipPlane = 60; cam.allowHDR = false;
        cam.transform.position = new Vector3(0, 1.6f, 0);

        // the signs hang on a ball round your eyes: up is how high you look to see them, in degrees
        var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        it.signs = new GameObject("Signs").transform;
        it.signs.SetParent(it.transform, false);
        void Hang(Transform sign, float up) { var q = Quaternion.Euler(-up, 0, 0); sign.localPosition = q * Vector3.forward * 1.5f; sign.localRotation = q; }
        Renderer Sign(string name, float wide, float up)
        {
            var picture = Picture(name);
            var g = Show("Sign " + name, quad, Paint("Game/Sign", "loading_" + name, name), it.signs, Vector3.zero);
            Hang(g.transform, up);
            g.transform.localScale = new Vector3(wide, wide * picture.height / picture.width, 1);
            return Above(g, 102);
        }
        Renderer Above(GameObject g, int layer) { var r = g.GetComponent<Renderer>(); r.sortingOrder = layer; return r; }
        TextMesh Words(string name, float up, float high) { var w = Label(name, it.signs, Vector3.zero, 72, Color.white); w.characterSize = high * 0.14f; Hang(w.transform, up); Above(w.gameObject, 103); return w; }
        it.title = Sign("title", 0.9f, 24.5f); it.bar = Sign("bar", 1.0f, -20);
        it.words = Words("Words", -23.8f, 0.034f); it.tip = Words("Tip", -27.2f, 0.028f);
        // a soft dark patch behind the bar, so you can read it in front of the lit ground
        var shade = Show("Shade", quad, Paint("Game/Menu", "loading_shade", "glow"), it.signs, Vector3.zero);
        Hang(shade.transform, -23); shade.transform.localScale = new Vector3(2.0f, 0.75f, 1);
        it.shade = Above(shade, 101);
        var black = Paint("Game/Menu", "loading_cover", null);
        black.color = Color.black;
        var cover = Show("Cover", Resources.GetBuiltinResource<Mesh>("Cube.fbx"), black, it.transform, new Vector3(0, 1.6f, 0));
        it.cover = Above(cover, 100); it.cover.enabled = false;

        it.monster = Object.Instantiate(game.monster.gameObject).GetComponent<Monster>();
        it.monster.name = "Monster"; it.monster.yaw = 0;
        G.Place(it.monster.transform, new Vector3(0, 0, -7.5f), Quaternion.identity);
        it.lamp = new GameObject("Lamp").transform;
        var bulb = Object.Instantiate(game.playground.flicker[0], it.lamp);
        bulb.name = "Bulb"; bulb.transform.localPosition = new Vector3(0, Loading.LampHeight, 0);
        var pool = Show("Light on the ground", quad, Sprite("loading_pool", "pool", new Color(1, 1, 1, 0.20f), true, false, true, true), it.lamp, new Vector3(0, 0.01f, 0)).transform;
        pool.localScale = new Vector3(9, 9, 1); pool.localRotation = Quaternion.Euler(90, 0, 0);
        EditorSceneManager.SaveScene(scene, LoadingPath);
    }

    // Picture settings that suit the headset.
    static void Import()
    {
        AssetDatabase.Refresh();
        foreach (var id in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Textures" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(id);
            var t = (TextureImporter)AssetImporter.GetAtPath(path);
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            bool sign = name is "title" or "bar", one = sign || name is "glow" or "moon" or "pool" or "splash" or "body" or "icon" || name.Contains("face") || name.Contains("monster");
            // the splash picture is copied into the app as it is; Unity itself never shows it
            bool relief = path.EndsWith("relief.png"); // directions, not colours
            t.npotScale = TextureImporterNPOTScale.None;
            t.sRGBTexture = !relief;
            t.mipmapEnabled = true; t.anisoLevel = 4; t.filterMode = FilterMode.Trilinear;
            t.wrapMode = one ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            t.SetPlatformTextureSettings(new TextureImporterPlatformSettings { name = "Android", overridden = true, maxTextureSize = sign || name.Contains("monster") ? 2048 : name == "splash" ? 32 : 1024, format = relief ? TextureImporterFormat.ASTC_6x6 : TextureImporterFormat.ASTC_4x4 });
            t.SaveAndReimport();
        }
    }

    static TextMesh Label(string name, Transform parent, Vector3 at, int size, Color c)
    {
        var g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = at;
        var t = g.AddComponent<TextMesh>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        t.fontSize = size; t.characterSize = 0.01f; t.anchor = TextAnchor.MiddleCenter; t.color = c;
        var r = g.GetComponent<MeshRenderer>();
        r.sharedMaterial = t.font.material;
        Plain(r);
        return t;
    }

    static Playground Playground()
    {
        var root = new GameObject("Playground");
        var p = root.AddComponent<Playground>();
        var model = new Glb("Assets/Models/playground.glb.bytes");
        var looks = new Dictionary<string, Material>();
        var moving = new Dictionary<string, Transform>();
        foreach (var n in model.Nodes)
        {
            if (n.mesh < 0) continue;
            var mesh = Save(model.Build(n), n.name);
            var words = n.name.Split('_');
            if (words[0] == "Collide")
            {
                var solid = new GameObject("Solid shapes") { isStatic = true };
                solid.transform.SetParent(root.transform, false);
                solid.AddComponent<MeshCollider>().sharedMesh = mesh;
                continue;
            }
            string look = words.Length > 2 && words[2] == "face" ? "face_" + words[1] : words[1];
            if (!looks.TryGetValue(look, out var mat))
            {
                mat = Paint("Game/Map", "map_" + look, look == "grass" || look == "glow" ? null : look == "sand" || look == "hill" ? "ground" : look);
                if (look == "grass") mat.SetFloat("_Cull", 0);
                looks[look] = mat;
            }
            if (words[0] == "Map") { Show(n.name, mesh, mat, root.transform, model.Place(n)).isStatic = true; continue; }
            // all meshes of one moving piece share a pivot
            if (!moving.TryGetValue(words[0], out var pivot))
            {
                pivot = new GameObject(words[0]).transform;
                pivot.SetParent(root.transform, false);
                pivot.localPosition = model.Place(n);
                moving[words[0]] = pivot;
            }
            Show(n.name, mesh, mat, pivot, Vector3.zero);
        }
        p.swings = moving.Where(m => m.Key.StartsWith("Swing")).OrderBy(m => m.Key).Select(m => m.Value).ToArray();
        p.spinner = moving["Spinner"];
        p.balloons = moving["Balloons"];
        const float F = Locomotion.Fence, T = Locomotion.FenceTop;
        foreach (float side in new[] { -1f, 1f })
            foreach (bool along in new[] { true, false })
            {
                var g = new GameObject("Fence wall") { isStatic = true };
                g.transform.SetParent(root.transform, false);
                // thick, and all of the thickness is on the outside
                float away = side * (F + 0.95f);
                g.transform.localPosition = along ? new Vector3(0, T / 2, away) : new Vector3(away, T / 2, 0);
                g.AddComponent<BoxCollider>().size = along ? new Vector3(2 * F + 4, T, 2) : new Vector3(2, T, 2 * F + 4);
            }

        var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        GameObject Glow(string name, Material m, Vector3 at, float w, float h, Transform parent)
        {
            var g = Show(name, quad, m, parent, at);
            g.transform.localScale = new Vector3(w, h, 1);
            return g;
        }
        Glow("Moon", Sprite("moon", "moon", Color.white, false, false), G.U(new Vector3(0.42f, 0.50f, -0.76f).normalized * 230), 26, 26, root.transform);
        var lamp = Sprite("lamp_glow", "glow", Lamp, true, true);
        lamp.SetFloat("_Lamp", 1);
        foreach (var at in Spots(Lamps)) Glow("Lamp glow", lamp, at, 3.4f, 3.4f, root.transform);
        var bulb = Glow("Dying lamp", lamp, G.U(FlickerLamp), 3.4f, 3.4f, root.transform);
        var pool = Glow("Dying lamp light", Sprite("lamp_pool", "glow", new Color(0.5f, 0.31f, 0.14f, 0.6f), true, true, true, true), G.U(new Vector3(FlickerLamp.x, 0.03f, FlickerLamp.z)), 11, 11, root.transform);
        pool.transform.localRotation = Quaternion.Euler(90, 0, 0);
        p.flicker = new[] { bulb, pool };
        var eye = Sprite("eye", "glow", new Color(1, 0.9f, 0.6f), true, false);
        p.eyes = Spots(Eyes).Select(at =>
        {
            var pair = new GameObject("Eyes").transform;
            pair.SetParent(root.transform, false);
            pair.localPosition = at;
            pair.localRotation = Quaternion.LookRotation(new Vector3(-at.x, 0, -at.z));
            foreach (float side in new[] { -0.16f, 0.16f }) Glow("Eye", eye, new Vector3(side, 0, 0), 0.24f, 0.2f, pair);
            return pair;
        }).ToArray();
        return p;
    }

    // The monster stands under the dying lamp and looks towards the place where players start.
    static Monster Monster()
    {
        var model = new Glb("Assets/Models/monster.glb.bytes");
        var meshes = model.Nodes.Where(n => n.mesh >= 0).ToDictionary(n => n.name, n => Save(model.Build(n), "monster_" + n.name));
        string[] names = model.Bones(); Vector3[] joints = model.Joints(); int[] parents = model.Parents();
        Vector3 spot = new Vector3(FlickerLamp.x, 0, FlickerLamp.z);
        var root = new GameObject("Monster").transform;
        var bones = names.Select(n => new GameObject(n).transform).ToArray();
        for (int i = 0; i < bones.Length; i++)
        {
            int p = parents[i];
            bones[i].SetParent(p < 0 ? root : bones[p], false);
            bones[i].localPosition = joints[i] - (p < 0 ? Vector3.zero : joints[p]);
        }
        Transform Bone(string n) => bones[System.Array.IndexOf(names, n)];
        Transform[] Both(string n) => new[] { Bone(n + "L"), Bone(n + "R") };

        var mat = Paint("Game/Monster", "monster", "monster");
        mat.SetTexture("_Relief", Picture("monster_relief"));
        mat.SetVector("_Over", G.U(FlickerLamp));
        var skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
        skin.transform.SetParent(root, false);
        meshes["Monster"].bindposes = joints.Select(j => Matrix4x4.Translate(-j)).ToArray();
        skin.sharedMesh = meshes["Monster"]; skin.sharedMaterial = mat; skin.bones = bones; skin.rootBone = root;
        skin.quality = SkinQuality.Bone4;
        skin.localBounds = new Bounds(new Vector3(0, 1.4f, 0), Vector3.one * 4);
        Plain(skin);

        // white rings in its eyes that you can see from far away in the dark
        var white = Paint("Game/Monkey", "monster_rings", null);
        white.SetFloat("_Glow", 1.4f);
        Vector3 back = -joints[System.Array.IndexOf(names, "Head")];
        Show("Rings", meshes["Rings"], white, Bone("Head"), back);
        var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        var halo = Sprite("monster_eye", "glow", new Color(0.85f, 0.95f, 1, 0.5f), true, false);
        var halos = new[] { -0.065f, 0.065f }.Select(x => Show("Eye", quad, halo, Bone("Head"), back + G.U(new Vector3(x, 2.506f, 0.33f))).transform).ToArray();
        foreach (var h in halos) h.localScale = new Vector3(0.1f, 0.1f, 1);
        var dark = Sprite("monster_shadow", "glow", new Color(0, 0, 0, 0.85f), false, true, true);
        dark.renderQueue = 3001; // on top of the light on the ground
        var shade = Show("Shadow", quad, dark, root, new Vector3(0, 0.035f, 0)).transform;
        shade.localScale = new Vector3(1.5f, 1.3f, 1); shade.localRotation = Quaternion.Euler(90, 0, 0);

        // nobody walks through it; it is as wide as its body and does not move
        var solid = new GameObject("Monster solid") { isStatic = true }.AddComponent<CapsuleCollider>();
        solid.transform.position = G.U(spot + new Vector3(0, 1.4f, 0));
        solid.radius = 0.27f; solid.height = 2.8f;

        var it = root.gameObject.AddComponent<Monster>();
        it.hips = Bone("Hips"); it.spine = Bone("Spine"); it.chest = Bone("Chest"); it.neck = Bone("Neck"); it.head = Bone("Head"); it.jaw = Bone("Jaw");
        it.upper = Both("Upper"); it.fore = Both("Fore"); it.hand = Both("Hand"); it.fingers = Both("Fingers");
        it.halos = halos; it.skin = skin; it.lamp = FlickerLamp; it.yaw = Mathf.Atan2(-spot.x, -spot.z);
        G.Place(root, spot, G.Turn(G.Up, it.yaw));
        return it;
    }

    // Where a bone is in the resting model, in Unity space.
    static Matrix4x4 Rest(string bone)
    {
        float side = bone.EndsWith("L") ? 1 : -1;
        Vector3 s = Ape.Mirror(Ape.Shoulder, side), e = Ape.Mirror(Ape.Elbow, side), h = Ape.Mirror(Ape.HandJoint, side);
        if (bone.StartsWith("Upper")) return Matrix4x4.TRS(G.U(s), G.U(Ape.Frame(s, e, G.Forward)), Vector3.one);
        if (bone.StartsWith("Hand")) return Matrix4x4.TRS(G.U(Ape.Mirror(new Vector3(0.36f, -0.705f, 0.08f), side)), G.U(G.Turn(G.Up, Mathf.PI)), Vector3.one);
        if (bone.StartsWith("Fore") || bone.StartsWith("Twist")) return Matrix4x4.TRS(G.U(e), G.U(Ape.Frame(e, h, G.Forward)), Vector3.one);
        return Matrix4x4.identity;
    }

    static Ape Monkey(string name, Dictionary<string, Mesh> parts, string[] bones, Material fur, Material face)
    {
        var root = new GameObject(name);
        var ape = root.AddComponent<Ape>();
        var b = bones.ToDictionary(x => x, x =>
        {
            var t = new GameObject(x).transform;
            t.SetParent(root.transform, false);
            var m = Rest(x);
            t.SetPositionAndRotation(m.GetPosition(), m.rotation);
            return t;
        });
        var skin = new GameObject("Skin").AddComponent<SkinnedMeshRenderer>();
        skin.transform.SetParent(root.transform, false);
        skin.sharedMesh = parts[face == null ? "SkinOwn" : "Skin"]; skin.sharedMaterial = fur;
        skin.bones = bones.Select(x => b[x]).ToArray();
        skin.rootBone = b["Body"];
        skin.localBounds = new Bounds(Vector3.zero, Vector3.one * 5); // the arms reach far outside the resting shape
        Plain(skin);
        ape.body = b["Body"]; ape.neckBone = b["Neck"];
        ape.upper = new[] { b["UpperL"], b["UpperR"] };
        ape.fore = new[] { b["ForeL"], b["ForeR"] };
        ape.twist = new[] { b["TwistL"], b["TwistR"] };
        ape.hands = new[] { b["HandL"], b["HandR"] };
        ape.cornersL = Corners(skin.sharedMesh, bones, "HandL");
        ape.cornersR = Corners(skin.sharedMesh, bones, "HandR");
        ape.head = b["Head"];
        if (face != null) { Show("Ears", parts["Head"], fur, ape.head, Vector3.zero); Show("Face", parts["Face"], face, ape.head, Vector3.zero); }
        return ape;
    }
}
