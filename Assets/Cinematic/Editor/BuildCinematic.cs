using System.IO;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Playables;
using UnityEngine.Timeline;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Splines;
using UnityEngine.UI;
using Unity.Cinemachine;
using Unity.Mathematics;

public class BuildCinematic
{
    const string F = "Assets/Cinematic/Generated/";
    static PlayableDirector director;
    static TimelineAsset timeline;

    [MenuItem("Tools/Build Cinematic")]
    static void Build()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(F);
        AssetDatabase.Refresh();
        EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects);

        MakeTerrain();

        // портал, колонны, камни, деревья
        Material stone = Mat("stone", new Color(0.4f, 0.4f, 0.42f));
        Material wood = Mat("wood", new Color(0.3f, 0.18f, 0.08f));
        Material leaf = Mat("leaf", new Color(0.1f, 0.35f, 0.1f));
        for (int i = 0; i <= 12; i++)
        {
            float a = i * Mathf.PI / 12;
            Shape(PrimitiveType.Cube, new Vector3(100 + Mathf.Cos(a) * 6, 5 + Mathf.Sin(a) * 6, 120), Vector3.one * 1.8f, stone);
        }
        for (int i = 0; i < 6; i++)
        {
            float x = i % 2 == 0 ? 88 : 112;
            float h = 2 + i % 3 * 2;
            Shape(PrimitiveType.Cylinder, new Vector3(x, 5 + h / 2, 92 + i * 5), new Vector3(2, h / 2, 2), stone);
            Shape(PrimitiveType.Sphere, new Vector3(x + 4, 5.5f, 90 + i * 6), new Vector3(3, 2, 2.5f), stone);
        }
        for (int i = 0; i < 30; i++)
        {
            float x = i % 2 == 0 ? 70 - i % 5 * 3 : 130 + i % 5 * 3;
            float z = 50 + i * 4;
            float y = Terrain.activeTerrain.SampleHeight(new Vector3(x, 0, z));
            Shape(PrimitiveType.Cylinder, new Vector3(x, y + 2, z), new Vector3(1, 2, 1), wood);
            Shape(PrimitiveType.Sphere, new Vector3(x, y + 5, z), Vector3.one * 4, leaf);
        }

        GameObject portal = Shape(PrimitiveType.Quad, new Vector3(100, 8, 120), new Vector3(7, 7, 1), Mat("portal", new Color(0.2f, 0.8f, 1f) * 3, "Universal Render Pipeline/Unlit"));
        portal.AddComponent<Spin>();

        Light glow = new GameObject("PortalLight").AddComponent<Light>();
        glow.type = LightType.Point;
        glow.color = Color.cyan;
        glow.range = 30;
        glow.intensity = 200;
        glow.transform.position = new Vector3(100, 8, 117);
        glow.gameObject.SetActive(false);

        // свет и постобработка
        Light sun = Object.FindAnyObjectByType<Light>();
        sun.color = new Color(1f, 0.75f, 0.55f);
        sun.transform.rotation = Quaternion.Euler(20, -30, 0);

        VolumeProfile profile = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(profile, F + "Volume.asset");
        Bloom bloom = profile.Add<Bloom>(true);
        bloom.intensity.value = 1.5f;
        bloom.threshold.value = 1f;
        ColorAdjustments colors = profile.Add<ColorAdjustments>(true);
        colors.contrast.value = 15;
        colors.saturation.value = 10;
        DepthOfField dof = profile.Add<DepthOfField>(true);
        dof.mode.value = DepthOfFieldMode.Gaussian;
        dof.gaussianStart.value = 80;
        dof.gaussianEnd.value = 200;
        foreach (VolumeComponent c in profile.components) AssetDatabase.AddObjectToAsset(c, profile);
        new GameObject("Volume").AddComponent<Volume>().sharedProfile = profile;

        // эффекты
        Material soft = ParticleMat();
        Particles("Fog", new Vector3(100, 6, 90), soft, new Color(0.8f, 0.85f, 0.9f, 0.12f), 15, 10, 0.5f, 8, 40);
        GameObject magic = Particles("Magic", new Vector3(100, 8, 119), soft, new Color(0.3f, 0.8f, 1f, 1f), 0.4f, 2, 2, 80, 4);
        GameObject flash = Particles("Flash", new Vector3(100, 8, 117), soft, Color.white, 3, 1.5f, 25, 0, 1);
        ParticleSystem.MainModule fm = flash.GetComponent<ParticleSystem>().main;
        fm.loop = false;
        flash.GetComponent<ParticleSystem>().emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)200) });

        // персонаж
        GameObject hero = new GameObject("Hero");
        hero.AddComponent<Animator>();
        GameObject body = Shape(PrimitiveType.Capsule, new Vector3(100, 6, 85), Vector3.one, wood);
        body.name = "Body";
        body.transform.SetParent(hero.transform);

        // камеры
        Camera main = Camera.main;
        main.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        CinemachineBrain brain = main.gameObject.AddComponent<CinemachineBrain>();

        SplineContainer path = new GameObject("DollyPath").AddComponent<SplineContainer>();
        path.Spline.Add(new BezierKnot(new float3(70, 25, 40)), TangentMode.AutoSmooth);
        path.Spline.Add(new BezierKnot(new float3(115, 16, 70)), TangentMode.AutoSmooth);
        path.Spline.Add(new BezierKnot(new float3(100, 9, 95)), TangentMode.AutoSmooth);

        CinemachineCamera cam1 = Cam("Cam Dolly", new Vector3(70, 25, 40));
        cam1.LookAt = portal.transform;
        cam1.gameObject.AddComponent<CinemachineRotationComposer>();
        CinemachineSplineDolly dolly = cam1.gameObject.AddComponent<CinemachineSplineDolly>();
        dolly.Spline = path;

        CinemachineCamera cam2 = Cam("Cam Static", new Vector3(82, 9, 100));
        cam2.transform.LookAt(new Vector3(102, 7, 118));

        CinemachineCamera cam3 = Cam("Cam Follow", new Vector3(100, 9, 77));
        cam3.Follow = body.transform;
        cam3.LookAt = body.transform;
        cam3.gameObject.AddComponent<CinemachineFollow>().FollowOffset = new Vector3(2, 3, -8);
        cam3.gameObject.AddComponent<CinemachineRotationComposer>();
        CinemachineBasicMultiChannelPerlin noise = cam3.gameObject.AddComponent<CinemachineBasicMultiChannelPerlin>();
        noise.NoiseProfile = AssetDatabase.LoadAssetAtPath<NoiseSettings>("Packages/com.unity.cinemachine/Presets/Noise/6D Shake.asset");
        noise.AmplitudeGain = 0.5f;

        // интерфейс: затемнение и название
        GameObject ui = new GameObject("UI", typeof(Canvas), typeof(Animator));
        ui.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        GameObject black = new GameObject("Black", typeof(Image), typeof(CanvasGroup));
        black.transform.SetParent(ui.transform, false);
        black.GetComponent<Image>().color = Color.black;
        Stretch(black);
        black.GetComponent<CanvasGroup>().alpha = 0;
        GameObject logo = new GameObject("Logo", typeof(Text));
        logo.transform.SetParent(ui.transform, false);
        Stretch(logo);
        Text text = logo.GetComponent<Text>();
        text.text = "THE LOST PORTAL";
        text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        text.fontSize = 60;
        text.alignment = TextAnchor.MiddleCenter;

        // Timeline
        director = new GameObject("Director").AddComponent<PlayableDirector>();
        timeline = ScriptableObject.CreateInstance<TimelineAsset>();
        AssetDatabase.CreateAsset(timeline, F + "Intro.playable");
        director.playableAsset = timeline;
        director.extrapolationMode = DirectorWrapMode.Hold;

        CinemachineTrack shots = timeline.CreateTrack<CinemachineTrack>(null, "Cameras");
        director.SetGenericBinding(shots, brain);
        AddShot(shots, cam1, 0, 9);
        AddShot(shots, cam2, 7, 7);
        AddShot(shots, cam3, 12, 8);

        Animate(hero.GetComponent<Animator>(), "Walk", "Body", typeof(Transform), "m_LocalPosition.z", AnimationCurve.Linear(0, 85, 18, 115));
        // x и y тоже записываем, чтобы капсула не сместилась
        AnimationClip walk = AssetDatabase.LoadAssetAtPath<AnimationClip>(F + "Walk.anim");
        walk.SetCurve("Body", typeof(Transform), "m_LocalPosition.x", AnimationCurve.Constant(0, 18, 100));
        walk.SetCurve("Body", typeof(Transform), "m_LocalPosition.y", AnimationCurve.Constant(0, 18, 6));
        Animate(ui.GetComponent<Animator>(), "Fade", "Black", typeof(CanvasGroup), "m_Alpha", new AnimationCurve(new Keyframe(0, 0), new Keyframe(17, 0), new Keyframe(18.5f, 1), new Keyframe(20, 1)));

        Activate(portal, 10, 10);
        Activate(magic, 10, 10);
        Activate(flash, 16.5, 3.5);
        Activate(logo, 18.5, 1.5);

        // сигнал включает свет портала
        SignalAsset signal = ScriptableObject.CreateInstance<SignalAsset>();
        AssetDatabase.CreateAsset(signal, F + "OpenPortal.signal");
        SignalTrack signals = timeline.CreateTrack<SignalTrack>(null, "Signals");
        signals.CreateMarker<SignalEmitter>(10).asset = signal;
        SignalReceiver receiver = director.gameObject.AddComponent<SignalReceiver>();
        UnityEvent open = new UnityEvent();
        UnityEventTools.AddBoolPersistentListener(open, glow.gameObject.SetActive, true);
        receiver.AddReaction(signal, open);
        director.SetGenericBinding(signals, receiver);

        DollyMove move = director.gameObject.AddComponent<DollyMove>();
        move.director = director;
        move.dolly = dolly;

        EditorUtility.SetDirty(timeline);
        AssetDatabase.SaveAssets();
        EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), F + "Cinematic.unity");
        Debug.Log("Готово, жми Play");
    }

    static void MakeTerrain()
    {
        TerrainData data = new TerrainData();
        data.heightmapResolution = 257;
        data.alphamapResolution = 256;
        data.size = new Vector3(200, 40, 200);
        AssetDatabase.CreateAsset(data, F + "Terrain.asset");

        float[,] heights = new float[257, 257];
        for (int z = 0; z < 257; z++)
            for (int x = 0; x < 257; x++)
            {
                float side = Mathf.Clamp01((Mathf.Abs(x - 128) - 35) / 80f);
                heights[z, x] = 0.125f + side * Mathf.PerlinNoise(x * 0.03f, z * 0.03f) * 0.6f;
            }
        data.SetHeights(0, 0, heights);

        data.terrainLayers = new[]
        {
            Layer("grass", new Color(0.2f, 0.4f, 0.1f)),
            Layer("dirt", new Color(0.4f, 0.28f, 0.15f)),
            Layer("rock", new Color(0.4f, 0.4f, 0.4f))
        };
        float[,,] map = new float[256, 256, 3];
        for (int z = 0; z < 256; z++)
            for (int x = 0; x < 256; x++)
            {
                int dist = Mathf.Abs(x - 128);
                int layer = dist < 7 ? 1 : dist > 80 ? 2 : 0;
                map[z, x, layer] = 1;
            }
        data.SetAlphamaps(0, 0, map);

        DetailPrototype grass = new DetailPrototype();
        grass.prototypeTexture = Tex("blade", 64, (x, y) => new Color(0.3f, 0.6f, 0.15f, x % 8 < 3 && y < 40 + x % 20 ? 1 : 0));
        grass.renderMode = DetailRenderMode.GrassBillboard;
        grass.usePrototypeMesh = false;
        grass.healthyColor = Color.white;
        grass.dryColor = Color.yellow;
        data.SetDetailResolution(256, 16);
        data.SetDetailScatterMode(DetailScatterMode.InstanceCountMode);
        data.detailPrototypes = new[] { grass };
        int[,] details = new int[256, 256];
        for (int z = 0; z < 256; z++)
            for (int x = 0; x < 256; x++)
                if (Mathf.Abs(x - 128) > 9 && Mathf.Abs(x - 128) < 75 && UnityEngine.Random.value < 0.3f) details[z, x] = 2;
        data.SetDetailLayer(0, 0, 0, details);

        Terrain.CreateTerrainGameObject(data);
    }

    static TerrainLayer Layer(string name, Color color)
    {
        TerrainLayer layer = new TerrainLayer();
        layer.diffuseTexture = Tex(name, 128, (x, y) =>
        {
            Color c = color * (0.7f + Mathf.PerlinNoise(x * 0.15f, y * 0.15f) * 0.6f);
            c.a = 0;
            return c;
        });
        layer.tileSize = new Vector2(10, 10);
        AssetDatabase.CreateAsset(layer, F + name + ".terrainlayer");
        return layer;
    }

    static Texture2D Tex(string name, int size, System.Func<int, int, Color> pixel)
    {
        Texture2D t = new Texture2D(size, size);
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
                t.SetPixel(x, y, pixel(x, y));
        File.WriteAllBytes(F + name + ".png", t.EncodeToPNG());
        AssetDatabase.ImportAsset(F + name + ".png");
        return AssetDatabase.LoadAssetAtPath<Texture2D>(F + name + ".png");
    }

    static Material Mat(string name, Color color, string shader = "Universal Render Pipeline/Lit")
    {
        Material m = new Material(Shader.Find(shader));
        m.SetColor("_BaseColor", color);
        AssetDatabase.CreateAsset(m, F + name + ".mat");
        return m;
    }

    static Material ParticleMat()
    {
        Material m = Mat("particle", Color.white, "Universal Render Pipeline/Particles/Unlit");
        m.SetTexture("_BaseMap", Tex("dot", 64, (x, y) => new Color(1, 1, 1, Mathf.Clamp01(1 - Vector2.Distance(new Vector2(x, y), new Vector2(32, 32)) / 32))));
        m.SetFloat("_Surface", 1);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        m.SetFloat("_ZWrite", 0);
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        return m;
    }

    static GameObject Shape(PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject g = GameObject.CreatePrimitive(type);
        g.transform.position = pos;
        g.transform.localScale = scale;
        g.GetComponent<Renderer>().sharedMaterial = mat;
        return g;
    }

    static GameObject Particles(string name, Vector3 pos, Material mat, Color color, float size, float life, float speed, float rate, float radius)
    {
        GameObject g = new GameObject(name);
        g.transform.position = pos;
        ParticleSystem p = g.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = p.main;
        main.startColor = color;
        main.startSize = size;
        main.startLifetime = life;
        main.startSpeed = speed;
        main.prewarm = name == "Fog";
        ParticleSystem.EmissionModule emission = p.emission;
        emission.rateOverTime = rate;
        ParticleSystem.ShapeModule shape = p.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;
        g.GetComponent<ParticleSystemRenderer>().sharedMaterial = mat;
        return g;
    }

    static CinemachineCamera Cam(string name, Vector3 pos)
    {
        CinemachineCamera cam = new GameObject(name).AddComponent<CinemachineCamera>();
        cam.transform.position = pos;
        return cam;
    }

    static void AddShot(CinemachineTrack track, CinemachineCamera cam, double start, double length)
    {
        TimelineClip clip = track.CreateClip<CinemachineShot>();
        clip.start = start;
        clip.duration = length;
        clip.displayName = cam.name;
        CinemachineShot shot = (CinemachineShot)clip.asset;
        shot.VirtualCamera.exposedName = GUID.Generate().ToString();
        director.SetReferenceValue(shot.VirtualCamera.exposedName, cam);
    }

    static void Animate(Animator target, string name, string path, System.Type type, string property, AnimationCurve curve)
    {
        AnimationClip anim = new AnimationClip();
        anim.SetCurve(path, type, property, curve);
        AssetDatabase.CreateAsset(anim, F + name + ".anim");
        AnimationTrack track = timeline.CreateTrack<AnimationTrack>(null, name);
        TimelineClip clip = track.CreateClip(anim);
        clip.start = 0;
        clip.duration = 20;
        director.SetGenericBinding(track, target);
    }

    static void Activate(GameObject target, double start, double length)
    {
        ActivationTrack track = timeline.CreateTrack<ActivationTrack>(null, target.name);
        TimelineClip clip = track.CreateDefaultClip();
        clip.start = start;
        clip.duration = length;
        director.SetGenericBinding(track, target);
    }

    static void Stretch(GameObject g)
    {
        RectTransform r = g.GetComponent<RectTransform>();
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.zero;
        r.offsetMax = Vector2.zero;
    }
}
