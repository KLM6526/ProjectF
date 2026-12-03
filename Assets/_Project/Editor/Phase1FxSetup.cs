using System.Linq;
using UnityEditor;
using UnityEditor.Rendering.Universal.ShaderGUI;
using UnityEngine;
using UnityEngine.UI;

// Wires delivered art (Assets/_Project/Art) into the game: import settings, VFX prefabs,
// FxLibrary, HUD canvas, arena materials and boss part icons. Called from Phase1CombatSetup.Run
// with the Arena scene open. Safe to re-run; the HUD is rebuilt each time.
static class Phase1FxSetup
{
    const string Art = "Assets/_Project/Art";
    const string WeaponSfx = "Assets/FreeWeaponSFX_v1.1"; // Asset Store pack (user-imported)
    const string FxMatDir = "Assets/_Project/Materials/Fx";
    const string FxPrefabDir = "Assets/_Project/Prefabs/Fx";
    const string LibraryPath = "Assets/_Project/Tuning/FxLibrary.asset";
    const string BossPath = "Assets/_Project/Prefabs/Boss.prefab";
    const int HudLayoutVersion = 5; // bump when BuildHud or the menu layout changes

    public static void Run()
    {
        ImportSettings();
        var library = BuildLibrary();
        SetupBossIcons();
        SetupScene(library);
    }

    // ---------- Import settings ----------

    static void ImportSettings()
    {
        foreach (var path in Pngs($"{Art}/Effects"))
            Configure(path, ti =>
            {
                ti.textureType = TextureImporterType.Default;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
            });

        // Per Art/UI/PRODUCTION.md.
        foreach (var path in Pngs($"{Art}/UI"))
            Configure(path, ti =>
            {
                ti.textureType = TextureImporterType.Sprite;
                ti.spriteImportMode = SpriteImportMode.Single;
                ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.spriteBorder = path.EndsWith("UI_BarFrame_Player.png") ? new Vector4(80, 20, 80, 20) : Vector4.zero;
            });

        var bgm = (AudioImporter)AssetImporter.GetAtPath($"{Art}/Audio/BGM_Boss_Loop_01.wav");
        if (bgm && bgm.defaultSampleSettings.loadType != AudioClipLoadType.Streaming)
        {
            var s = bgm.defaultSampleSettings;
            s.loadType = AudioClipLoadType.Streaming;
            bgm.defaultSampleSettings = s;
            bgm.SaveAndReimport();
        }
    }

    static string[] Pngs(string folder) =>
        AssetDatabase.FindAssets("t:Texture2D", new[] { folder })
            .Select(AssetDatabase.GUIDToAssetPath)
            .Where(p => p.EndsWith(".png") && !p.Contains("~"))
            .ToArray();

    // Identical settings write an identical .meta, so re-runs leave git clean.
    static void Configure(string path, System.Action<TextureImporter> apply)
    {
        var ti = (TextureImporter)AssetImporter.GetAtPath(path);
        apply(ti);
        ti.SaveAndReimport();
    }

    internal static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (!asset) throw new System.IO.FileNotFoundException($"Missing art: {path}");
        return asset;
    }

    // ---------- VFX + library ----------

    static FxLibrary BuildLibrary()
    {
        System.IO.Directory.CreateDirectory(FxMatDir);
        System.IO.Directory.CreateDirectory(FxPrefabDir);

        var spark = FxMat("HitSpark", additive: true);
        var slash = FxMat("SlashArc", additive: true);
        var streak = FxMat("DashStreak", additive: true);
        var flash = FxMat("PerfectDodge", additive: true);
        var ring = FxMat("ImpactRing", additive: true);
        var debris = FxMat("Debris", additive: false);
        var telegraph = FxMat("Telegraph_Circle", additive: false);

        var hitLight = Vfx("VFX_HitLight", spark, 0.3f, 1.4f, new Color(1f, 0.85f, 0.5f), flipbook: true);
        var hitHeavy = Vfx("VFX_HitHeavy", spark, 0.4f, 2.4f, new Color(1f, 0.6f, 0.25f), flipbook: true);
        var slashLight = Vfx("VFX_SlashLight", slash, 0.16f, 1f, new Color(0.8f, 0.95f, 1f), size3D: new Vector3(2.4f, 1.2f, 1f));
        var slashHeavy = Vfx("VFX_SlashHeavy", slash, 0.22f, 1f, new Color(1f, 0.85f, 0.4f), size3D: new Vector3(3.6f, 1.8f, 1f));
        var dash = Vfx("VFX_Dash", streak, 0.25f, 1f, new Color(0.6f, 0.85f, 1f, 0.8f), size3D: new Vector3(0.8f, 3f, 1f), local: true);
        var dodge = Vfx("VFX_PerfectDodge", flash, 0.4f, 3f, new Color(0.5f, 1f, 1f), grow: true);
        var impact = Vfx("VFX_Impact", ring, 0.45f, 1f, new Color(1f, 0.55f, 0.2f), local: true, grow: true);
        var partBreak = Vfx("VFX_PartBreak", debris, 0.8f, 3f, new Color(0.75f, 0.65f, 0.55f), flipbook: true);

        var lib = AssetDatabase.LoadAssetAtPath<FxLibrary>(LibraryPath);
        if (!lib)
        {
            lib = ScriptableObject.CreateInstance<FxLibrary>();
            AssetDatabase.CreateAsset(lib, LibraryPath);
        }
        var old = lib.entries ?? new FxEntry[0];
        FxEntry Entry(FxEvent evt, AudioClip[] clips, GameObject vfx, float volume) => new()
        {
            evt = evt,
            clips = clips,
            vfx = vfx,
            // Keep volumes tuned in the inspector across re-runs, unless the sound itself was replaced.
            volume = old.FirstOrDefault(o => o.evt == evt && o.clips?.FirstOrDefault() == clips[0])?.volume ?? volume,
        };
        // Several prefixes = fallbacks: the first delivered set wins (placeholders until Phase 2 audio lands).
        FxEntry E(FxEvent evt, string sfxPrefix, GameObject vfx, params string[] fallbacks) =>
            Entry(evt, Clips($"{Art}/Audio", new[] { sfxPrefix }.Concat(fallbacks).ToArray()), vfx, 0.8f);
        // Weapon pack sounds; default volumes balance its louder masters against the art SFX.
        FxEntry W(FxEvent evt, string prefix, float volume, GameObject vfx = null) =>
            Entry(evt, Clips(WeaponSfx, new[] { prefix }), vfx, volume);
        lib.entries = new[]
        {
            E(FxEvent.SwingLight, "SFX_Swing_Light", slashLight),
            E(FxEvent.SwingHeavy, "SFX_Swing_Heavy", slashHeavy),
            E(FxEvent.HitLight, "SFX_Hit_Light", hitLight),
            E(FxEvent.HitHeavy, "SFX_Hit_Heavy", hitHeavy),
            E(FxEvent.Dash, "SFX_Dash", dash),
            E(FxEvent.PerfectDodge, "SFX_PerfectDodge", dodge),
            E(FxEvent.Hurt, "SFX_Player_Hurt", null),
            E(FxEvent.Telegraph, "SFX_Boss_Telegraph", null),
            E(FxEvent.Slam, "SFX_Boss_Slam", impact),
            E(FxEvent.Stomp, "SFX_Boss_Stomp", impact),
            E(FxEvent.PartBreak, "SFX_PartBreak", partBreak),
            E(FxEvent.MobDeath, "SFX_Mob_Death", partBreak, "SFX_PartBreak"),
            E(FxEvent.LevelUp, "SFX_LevelUp", dodge, "SFX_PerfectDodge"),
            E(FxEvent.Roar, "SFX_Skill_Wolf_E", impact, "SFX_Boss_Stomp"),
            E(FxEvent.Counter, "SFX_Skill_Wolf_C", dodge, "SFX_PerfectDodge"),
            E(FxEvent.Frenzy, "SFX_Skill_Wolf_F", dodge, "SFX_PerfectDodge"),
            W(FxEvent.Shot, "sfx_wpn_ar_gunshot", 0.5f),
            W(FxEvent.ShotHeavy, "sfx_wpn_ar_gunshot", 0.8f),
            W(FxEvent.ShotTail, "sfx_wpn_ar_tail", 1f),
            W(FxEvent.ShotBuck, "sfx_wpn_sgn_gunshot", 0.7f),
            W(FxEvent.ShotMark, "sfx_wpn_hgn_gunshot", 0.6f),
            W(FxEvent.ShotHuge, "sfx_wpn_gl_fire", 1f),
            W(FxEvent.Aim, "sfx_wpn_ar_foley_aim", 1f),
            W(FxEvent.Equip, "sfx_wpn_ar_foley_equip", 1f),
            W(FxEvent.ReloadOut, "sfx_wpn_ar_reload_01", 0.7f),
            W(FxEvent.ReloadIn, "sfx_wpn_ar_reload_03", 0.7f),
            W(FxEvent.ReloadCharge, "sfx_wpn_ar_reload_04", 0.7f),
            W(FxEvent.Explosion, "sfx_wpn_gl_explosion", 0.7f, impact),
            W(FxEvent.StormHit, "sfx_wpn_ar_gunshot", 0.3f, hitHeavy),
        };
        CombatSoundForge.Bind(lib);
        lib.bgm = Load<AudioClip>($"{Art}/Audio/BGM_Boss_Loop_01.wav");
        lib.telegraph = telegraph;
        lib.tracer = streak;
        EditorUtility.SetDirty(lib);
        return lib;
    }

    static AudioClip[] Clips(string folder, string[] prefixes)
    {
        foreach (var prefix in prefixes)
        {
            var clips = AssetDatabase.FindAssets($"{prefix} t:AudioClip", new[] { folder })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Where(p => System.IO.Path.GetFileNameWithoutExtension(p) == prefix
                            || System.IO.Path.GetFileName(p).StartsWith(prefix + "_"))
                .OrderBy(p => p)
                .Select(AssetDatabase.LoadAssetAtPath<AudioClip>)
                .ToArray();
            if (clips.Length > 0) return clips;
        }
        throw new System.IO.FileNotFoundException($"No clips for {string.Join("/", prefixes)}");
    }

    static Material FxMat(string name, bool additive)
    {
        string path = $"{FxMatDir}/Fx_{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.SetTexture("_BaseMap", Load<Texture2D>($"{Art}/Effects/VFX_{name}_01.png"));
        mat.SetFloat("_Surface", 1f);               // transparent
        mat.SetFloat("_Blend", additive ? 2f : 0f); // additive : alpha
        BaseShaderGUI.SetMaterialKeywords(mat, null, ParticleGUI.SetMaterialKeywords);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>One-burst, self-destroying particle. local = oriented by the spawn rotation (flat decals).</summary>
    static GameObject Vfx(string name, Material mat, float life, float size, Color color,
        bool flipbook = false, Vector3? size3D = null, bool local = false, bool grow = false)
    {
        var go = new GameObject(name);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = life;
        main.loop = false;
        main.startLifetime = life;
        main.startSpeed = 0f;
        main.startColor = color;
        main.maxParticles = 1;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy; // Fx.Play scale reaches the particle
        main.stopAction = ParticleSystemStopAction.Destroy;
        if (size3D is Vector3 s)
        {
            main.startSize3D = true;
            main.startSizeX = s.x;
            main.startSizeY = s.y;
            main.startSizeZ = s.z;
        }
        else main.startSize = size;

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });

        var shape = ps.shape;
        shape.enabled = false;

        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.4f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;

        if (grow)
        {
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.5f, 1f, 1.1f));
        }

        if (flipbook)
        {
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.numTilesX = 4;
            tsa.numTilesY = 4;
        }

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.alignment = local ? ParticleSystemRenderSpace.Local : ParticleSystemRenderSpace.View;

        var prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{FxPrefabDir}/{name}.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    // ---------- Boss part icons ----------

    static void SetupBossIcons()
    {
        var arm = Load<Sprite>($"{Art}/UI/UI_Icon_Part_Arm.png");
        var armBroken = Load<Sprite>($"{Art}/UI/UI_Icon_Part_Arm_Broken.png");
        var core = Load<Sprite>($"{Art}/UI/UI_Icon_Part_Core.png");
        var coreBroken = Load<Sprite>($"{Art}/UI/UI_Icon_Part_Core_Broken.png");

        var root = PrefabUtility.LoadPrefabContents(BossPath);
        foreach (var part in root.GetComponentsInChildren<BossPart>())
        {
            bool isArm = part.name.Contains("Arm"), isCore = part.name == "Core";
            part.icon = isArm ? arm : isCore ? core : null;
            part.iconBroken = isArm ? armBroken : isCore ? coreBroken : null;
        }
        PrefabUtility.SaveAsPrefabAsset(root, BossPath);
        PrefabUtility.UnloadPrefabContents(root);
    }

    // ---------- Scene: Fx, HUD, arena materials ----------

    static void SetupScene(FxLibrary library)
    {
        var fx = Object.FindAnyObjectByType<Fx>();
        if (!fx) fx = new GameObject("Fx").AddComponent<Fx>();
        Assign(fx, "library", library);

        // Rebuild only when the layout changed; an unconditional rebuild churns the scene file every run.
        var oldHud = Object.FindAnyObjectByType<Hud>();
        if (!oldHud || oldHud.layoutVersion != HudLayoutVersion)
        {
            if (oldHud) Object.DestroyImmediate(oldHud.gameObject);
            BuildHud();
            Phase2UiSetup.BuildMenu(Load<Font>($"{Art}/UI/Fonts/DoHyeon-Regular.ttf"));
        }

        var floor = ArenaMat("ArenaFloor", "TEX_ArenaFloor_01", new Vector2(15f, 15f));
        var pillar = ArenaMat("ArenaPillar", "TEX_ArenaPillar_01", new Vector2(1f, 2f));
        foreach (var r in Object.FindObjectsByType<MeshRenderer>())
        {
            if (r.name == "Ground") r.sharedMaterial = floor;
            else if (r.name == "Pillar") r.sharedMaterial = pillar;
        }
        BuildWalls(ArenaMat("ArenaWall", "TEX_ArenaWall_01", new Vector2(30f, 0.5f)));
        BuildDecals();
    }

    const float ArenaHalf = 30f; // Ground plane is 60 x 60 m

    /// <summary>Low stone wall on the ground edge (keeps players and hovering hawks inside).</summary>
    static void BuildWalls(Material mat)
    {
        if (GameObject.Find("ArenaWalls")) return; // built once; delete it in the scene to rebuild (keeps scene diffs quiet)
        var root = new GameObject("ArenaWalls");
        const float height = 1f, thick = 1f;
        float c = ArenaHalf - thick / 2f;
        for (int i = 0; i < 4; i++)
        {
            bool alongX = i < 2;
            float side = i % 2 == 0 ? 1f : -1f;
            var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.name = "Wall";
            wall.transform.SetParent(root.transform);
            wall.transform.position = alongX ? new Vector3(0f, height / 2f, c * side) : new Vector3(c * side, height / 2f, 0f);
            wall.transform.localScale = alongX ? new Vector3(ArenaHalf * 2f, height, thick) : new Vector3(thick, height, ArenaHalf * 2f);
            wall.GetComponent<Renderer>().sharedMaterial = mat;

            // Tall invisible barrier; Ignore Raycast so shots and aim rays pass over the wall.
            var barrier = new GameObject("Barrier", typeof(BoxCollider)) { layer = 2 };
            barrier.transform.SetParent(wall.transform, false);
            barrier.GetComponent<BoxCollider>().center = new Vector3(0f, 10f, 0f);
            barrier.GetComponent<BoxCollider>().size = new Vector3(1f, 20f, 1f);
        }
    }

    /// <summary>Moss and crack decals scattered on the floor (fixed seed so the layout is stable).</summary>
    static void BuildDecals()
    {
        if (GameObject.Find("ArenaDecals")) return; // built once, like the walls
        var root = new GameObject("ArenaDecals");
        var moss = Decal("DecalMoss", "DEC_Moss_01", 2990, new Color(0.7f, 0.75f, 0.65f)); // tone down to sit in the grey stone
        var crack = Decal("DecalCrack", "DEC_Crack_01", 2991, Color.white);
        var rng = new System.Random(7);
        float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        for (int i = 0; i < 26; i++)
        {
            bool isMoss = i % 2 == 0;
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>()); // never block shots or feet
            quad.name = isMoss ? "Moss" : "Crack";
            quad.transform.SetParent(root.transform);
            // Moss hugs the edge and pillars; cracks spread across the fight area.
            float dist = isMoss ? R(14f, ArenaHalf - 2f) : R(3f, 24f);
            float angle = R(0f, Mathf.PI * 2f);
            quad.transform.position = new Vector3(Mathf.Cos(angle) * dist, 0.015f + i * 0.0005f, Mathf.Sin(angle) * dist);
            quad.transform.rotation = Quaternion.Euler(90f, R(0f, 360f), 0f);
            quad.transform.localScale = Vector3.one * (isMoss ? R(4f, 8f) : R(3f, 6f));
            var r = quad.GetComponent<MeshRenderer>();
            r.sharedMaterial = isMoss ? moss : crack;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    /// <summary>Toon material in alpha-blend mode, queued before other transparents so telegraphs draw on top.</summary>
    static Material Decal(string name, string texture, int queue, Color tint)
    {
        string path = $"Assets/_Project/Materials/{name}.mat";
        var toon = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/Toon.shader");
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            mat = new Material(toon);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.shader = toon;
        mat.mainTexture = Load<Texture2D>($"{Art}/Maps/Arena/{texture}.png");
        mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetFloat("_ZWrite", 0f);
        mat.SetFloat("_RimStrength", 0f);
        mat.SetColor("_BaseColor", tint);
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.renderQueue = queue;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static Material ArenaMat(string name, string texture, Vector2 tiling)
    {
        string path = $"Assets/_Project/Materials/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!mat)
        {
            var prim = GameObject.CreatePrimitive(PrimitiveType.Cube); // borrow the URP Lit default
            mat = new Material(prim.GetComponent<Renderer>().sharedMaterial);
            Object.DestroyImmediate(prim);
            AssetDatabase.CreateAsset(mat, path);
        }
        mat.mainTexture = Load<Texture2D>($"{Art}/Maps/Arena/{texture}.png");
        mat.mainTextureScale = tiling;
        EditorUtility.SetDirty(mat);
        return mat;
    }

    static void BuildHud()
    {
        var font = Load<Font>($"{Art}/UI/Fonts/DoHyeon-Regular.ttf");
        var playerFrame = Load<Sprite>($"{Art}/UI/UI_BarFrame_Player.png");
        var bossFrame = Load<Sprite>($"{Art}/UI/UI_BarFrame_Boss.png");
        var lockSprite = Load<Sprite>($"{Art}/UI/UI_LockOn_01.png");

        var canvasGo = new GameObject("HUD", typeof(Canvas), typeof(CanvasScaler));
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var root = (RectTransform)canvasGo.transform;
        var hud = canvasGo.AddComponent<Hud>();
        hud.layoutVersion = HudLayoutVersion;

        // Insets measured from the frame art: the fill sits inside the frame's inner channel.
        var hpFill = Bar(root, "PlayerHP", new Vector2(0, 0), new Vector2(40, 100), new Vector2(520, 64),
            playerFrame, Image.Type.Sliced, new Vector2(62, 20), new Color(0.85f, 0.2f, 0.2f));
        var staminaFill = Bar(root, "Stamina", new Vector2(0, 0), new Vector2(40, 40), new Vector2(400, 56),
            playerFrame, Image.Type.Sliced, new Vector2(62, 18), new Color(0.95f, 0.8f, 0.25f));

        var bossBar = Rect(root, "BossBar", new Vector2(0.5f, 1f), new Vector2(0, -40), new Vector2(1024, 64));
        var bossFill = Bar(bossBar, "HP", Vector2.zero, Vector2.zero, Vector2.zero,
            bossFrame, Image.Type.Simple, new Vector2(40, 22), new Color(0.8f, 0.15f, 0.15f), stretch: true);

        var partRow = Rect(bossBar, "Parts", new Vector2(0.5f, 0f), new Vector2(0, -64), new Vector2(600, 56));
        var layout = partRow.gameObject.AddComponent<HorizontalLayoutGroup>();
        layout.childAlignment = TextAnchor.MiddleCenter;
        layout.spacing = 12f;
        layout.childControlWidth = layout.childControlHeight = false;
        layout.childForceExpandWidth = layout.childForceExpandHeight = false;
        var iconTemplate = Rect(partRow, "PartIcon", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(56, 56))
            .gameObject.AddComponent<Image>();
        iconTemplate.raycastTarget = false;

        // Team XP bar along the bottom edge, level and phase text.
        var xpBar = Rect(root, "XP", new Vector2(0.5f, 0f), new Vector2(0, 12), new Vector2(900, 14));
        var xpFill = Bar(xpBar, "Bar", Vector2.zero, Vector2.zero, Vector2.zero,
            null, Image.Type.Simple, Vector2.zero, new Color(0.45f, 0.8f, 1f), stretch: true);
        var levelText = Label(root, "Level", font, 40, new Vector2(0.5f, 0f), new Vector2(0, 30), new Vector2(300, 50));
        var phaseText = Label(root, "Phase", font, 36, new Vector2(1f, 1f), new Vector2(-40, -40), new Vector2(560, 50));
        phaseText.alignment = TextAnchor.MiddleRight;

        var marker = Rect(root, "LockOn", new Vector2(0, 0), Vector2.zero, new Vector2(72, 72));
        var markerImg = marker.gameObject.AddComponent<Image>();
        markerImg.sprite = lockSprite;
        markerImg.color = new Color(1f, 0.45f, 0.35f);
        markerImg.raycastTarget = false;

        var bannerRt = Rect(root, "Banner", new Vector2(0.5f, 0.62f), Vector2.zero, new Vector2(1400, 140));
        var banner = bannerRt.gameObject.AddComponent<Text>();
        banner.font = font;
        banner.fontSize = 84;
        banner.alignment = TextAnchor.MiddleCenter;
        banner.color = Color.white;
        banner.raycastTarget = false;
        var outline = bannerRt.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
        outline.effectDistance = new Vector2(3, -3);

        var so = new SerializedObject(hud);
        so.FindProperty("playerHpFill").objectReferenceValue = hpFill;
        so.FindProperty("staminaFill").objectReferenceValue = staminaFill;
        so.FindProperty("bossHpFill").objectReferenceValue = bossFill;
        so.FindProperty("bossBar").objectReferenceValue = bossBar.gameObject;
        so.FindProperty("partRow").objectReferenceValue = partRow;
        so.FindProperty("partIconTemplate").objectReferenceValue = iconTemplate;
        so.FindProperty("lockMarker").objectReferenceValue = marker;
        so.FindProperty("banner").objectReferenceValue = banner;
        so.FindProperty("xpFill").objectReferenceValue = xpFill;
        so.FindProperty("levelText").objectReferenceValue = levelText;
        so.FindProperty("phaseText").objectReferenceValue = phaseText;
        so.ApplyModifiedPropertiesWithoutUndo();
        Phase2UiSetup.Extend(root, hud, font);
    }

    internal static RectTransform Rect(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    internal static Text Label(Transform parent, string name, Font font, int size, Vector2 anchor, Vector2 pos, Vector2 box)
    {
        var t = Rect(parent, name, anchor, pos, box).gameObject.AddComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = Color.white;
        t.raycastTarget = false;
        var outline = t.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0f, 0f, 0f, 0.8f);
        outline.effectDistance = new Vector2(2, -2);
        return t;
    }

    internal static RectTransform Stretch(Transform parent, string name, Vector2 inset)
    {
        var rt = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = inset;
        rt.offsetMax = -inset;
        return rt;
    }

    /// <returns>The fill rect; Hud drives its anchorMax.x.</returns>
    internal static RectTransform Bar(RectTransform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size,
        Sprite frame, Image.Type frameType, Vector2 inset, Color fillColor, bool stretch = false)
    {
        var root = stretch ? Stretch(parent, name, Vector2.zero) : Rect(parent, name, anchor, pos, size);

        var track = Stretch(root, "Track", inset);
        var trackImg = track.gameObject.AddComponent<Image>();
        trackImg.color = new Color(0f, 0f, 0f, 0.55f);
        trackImg.raycastTarget = false;

        var fill = Stretch(track, "Fill", Vector2.zero);
        var fillImg = fill.gameObject.AddComponent<Image>();
        fillImg.color = fillColor;
        fillImg.raycastTarget = false;

        if (!frame) return fill;
        var frameImg = Stretch(root, "Frame", Vector2.zero).gameObject.AddComponent<Image>();
        frameImg.sprite = frame;
        frameImg.type = frameType;
        frameImg.color = new Color(0.95f, 0.88f, 0.72f);
        frameImg.raycastTarget = false;
        return fill;
    }

    static void Assign(Object target, string field, Object value)
    {
        var so = new SerializedObject(target);
        so.FindProperty(field).objectReferenceValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
