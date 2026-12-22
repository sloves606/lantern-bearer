using System.Collections.Generic;
using UnityEngine;

public class Game : MonoBehaviour
{
    const float W = 960f, H = 540f, WORLD = 4400f, WATER_Y = 470f;
    const float GRAV = 3060f, JUMP_V = 876f, SPEED = 264f;
    const float FOOT_HALF_WIDTH = 24f, LANDING_SNAP = 8f;
    const float LAMP_CHARGE_TIME = 0.55f;
    const float ART = 0.68f;
    const float VIEW = 0.8f;   // масштаб геймплея: зум на 20% меньше
    const int BG_VARIANT = 0;  // 0 = панорама порта на весь уровень, 1 = силуэты города
    const float GOAL_X = 4180f;

    struct Plat { public float x, y, w; }

    class Lamp
    {
        public float x, y, charge;
        public bool lit;
        public SpriteRenderer sr;
        public SpriteRenderer glow;
    }

    class TrailFrame
    {
        public float time, vy, runPhase, idlePhase;
        public Vector2 pos;
        public int face;
        public bool grounded;
    }

    class LevelDef
    {
        public List<Plat> plats = new List<Plat>();
        public List<Lamp> lamps = new List<Lamp>();
    }

    List<Plat> plats;
    List<Lamp> lamps;
    LevelDef[] levels;
    int levelIndex;

    Sprite[] runFrames, jumpFrames, idleFrames;
    Sprite[] shadowRunFrames, shadowJumpFrames, shadowIdleFrames;
    Sprite dockSprite, waterSprite, lampSprite, lampUnlitSprite, lighthouseSprite, lighthouseUnlitSprite, glowSprite;
    readonly List<SpriteRenderer> waterStrips = new List<SpriteRenderer>();
    SpriteRenderer lighthouseSR;
    SpriteRenderer[] claws = new SpriteRenderer[3];
    float biteTimer, clawTimer;

    Camera cam;
    GameObject player, shadowA, shadowB, nightQuad;
    Transform platsRoot, propsRoot;
    SpriteRenderer playerSR, shadowASR, shadowBSR;
    Material nightMat;
    readonly Vector4[] nightLights = new Vector4[8];

    readonly List<TrailFrame> trail = new List<TrailFrame>();
    float trailTime, trailAccumulator;
    int unlocked = 1;
    float storyT, goalHintT, shadowHintT, shadowHitT;
    bool finalShown;
    Lamp nearLampRef;
    readonly Vector2[] shPos = new Vector2[2];
    readonly Vector2[] shVel = new Vector2[2];
    readonly int[] shState = new int[2];
    readonly float[] shT = new float[2];
    bool nearLamp;
    readonly List<Transform> bits = new List<Transform>();
    readonly List<Vector3> bitVel = new List<Vector3>();

    Vector2 pos, vel, checkpoint;
    bool onGround = true;
    int face = 1;
    float oil = 100f, t, runTimer, animTimer;
    bool raised, paused, won, deadOverlay;
    float dying;
    string dyingType = "";
    int deaths;
    float hintTimer;
    float shake, hitFlash, camX;
    float lightningT = 7f, flashA;
    float hudHintT, winAnimT;
    bool wonShown, fullscreen;
    bool shadowWasActive;
    int shadowFrame;
    float coyoteT, jumpBufferT;
    bool wasAirborne;
    SpriteRenderer lhGlow;

    Font uiFont;
    Texture2D white, menuCampfire, menuDock, menuFireLogs;
    Texture2D[] menuFlameFrames, menuSittingFrames;
    int coatChoice;
    readonly string[] coatPrefixes = { "", "coat_blue_", "coat_red_", "coat_green_" };
    Sprite square;
    GUIStyle labelStyle, bigStyle, btnStyle, hotBtnStyle, smallStyle, hugeStyle, subStyle;

    int uiPhase;          // 0 = заставка, 1 = главное меню, 2 = игра
    float splashT;
    bool showHelp, showLevelSelect, showCustomization;

    string shotPath;
    float shotWarm, shotX = -1f, shotDelay = 1.2f;
    string shotShow;
    bool shotRaise, shotRight, shotAuto;
    bool shotDone;
    float shotClock;
    float previousShotRealtime;

    void Awake()
    {
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;
        previousShotRealtime = Time.realtimeSinceStartup;

        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-shot") shotPath = args[i + 1];
            if (args[i] == "-warm") float.TryParse(args[i + 1], out shotWarm);
            if (args[i] == "-delay") float.TryParse(args[i + 1], out shotDelay);
            if (args[i] == "-atx") float.TryParse(args[i + 1], out shotX);
            if (args[i] == "-show") shotShow = args[i + 1];
            if (args[i] == "-raise") shotRaise = true;
            if (args[i] == "-right") shotRight = true;
            if (args[i] == "-autoplay") shotAuto = true;
        }

        unlocked = Mathf.Clamp(PlayerPrefs.GetInt("LB_Unlocked", 1), 1, PLAYABLE_LEVELS);
        white = new Texture2D(1, 1);
        white.SetPixel(0, 0, Color.white);
        white.Apply();
        square = Sprite.Create(white, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        coatChoice = Mathf.Clamp(PlayerPrefs.GetInt("LB_Coat", 0), 0, 3);
        runFrames = LoadFrames(coatPrefixes[coatChoice] + "run", 8);
        jumpFrames = LoadFrames(coatPrefixes[coatChoice] + "jump", 6);
        idleFrames = LoadFrames(coatPrefixes[coatChoice] + "idle", 4);
        shadowRunFrames = LoadFrames("shadow_run", 8);
        shadowJumpFrames = LoadFrames("shadow_jump", 6);
        shadowIdleFrames = LoadFrames("shadow_idle", 4);
        dockSprite = Resources.Load<Sprite>("dock_unified");
        waterSprite = Resources.Load<Sprite>("water");
        lampSprite = Resources.Load<Sprite>("lamp");
        lampUnlitSprite = Resources.Load<Sprite>("lamp_unlit");
        lighthouseSprite = Resources.Load<Sprite>("lighthouse");
        lighthouseUnlitSprite = Resources.Load<Sprite>("lighthouse_unlit");
        menuCampfire = Resources.Load<Texture2D>("menu_campfire");
        menuDock = Resources.Load<Texture2D>("menu_dock");
        menuFireLogs = Resources.Load<Texture2D>("menu_fire_logs");
        menuSittingFrames = new Texture2D[4];
        for (int i = 0; i < menuSittingFrames.Length; i++)
            menuSittingFrames[i] = Resources.Load<Texture2D>("menu_sitting_" + i);
        menuFlameFrames = new Texture2D[32];
        for (int i = 0; i < menuFlameFrames.Length; i++)
            menuFlameFrames[i] = Resources.Load<Texture2D>("menu_flame_" + i.ToString("00"));
        glowSprite = MakeGlowSprite();

        cam = Camera.main;
        if (cam == null)
        {
            var camGo = new GameObject("Main Camera");
            cam = camGo.AddComponent<Camera>();
            camGo.tag = "MainCamera";
        }
        cam.orthographic = true;
        cam.orthographicSize = H / 2f / VIEW;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.03f, 0.05f, 0.09f);
        cam.transform.position = new Vector3(W / 2f, H / 2f / VIEW, -10f);

        // координаты платформ заданы сверху вниз (как в исходной игре) — переводим в Unity (y вверх)
        levels = BuildLevels();
        plats = new List<Plat>();
        lamps = new List<Lamp>();
        levelIndex = 0;
        if (shotShow == "level2") levelIndex = 1;
        else if (shotShow == "level3") levelIndex = 2;
        LoadLevelData(levelIndex);

        BuildBackdrop();
        BuildBackground();
        BuildWater();
        BuildEdgeFade();
        BuildPlatforms();
        BuildProps();
        BuildClaws();
        BuildFx();
        BuildPlayer();
        BuildNight();
        BuildBits();

        uiPhase = shotPath != null ? 2 : 0;
        ResetGame();

        uiPhase = shotPath != null ? 2 : 0;
        if (shotShow == "splash") { uiPhase = 0; splashT = 1.2f; }
        else if (shotShow == "menu") uiPhase = 1;
        else if (shotShow == "help") { uiPhase = 1; showHelp = true; }
        else if (shotShow == "levels") { uiPhase = 1; showLevelSelect = true; }
        else if (shotShow == "custom") { uiPhase = 1; showCustomization = true; }
    }

    Sprite[] LoadFrames(string key, int n)
    {
        var arr = new Sprite[n];
        for (int i = 0; i < n; i++)
        {
            arr[i] = Resources.Load<Sprite>(key + "_" + i);
        }
        return arr;
    }

    void BuildBackdrop()
    {
        var root = new GameObject("Sky").transform;
        int w = 4, h = 256;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        {
            float t = (float)y / (h - 1);
            Color c = Color.Lerp(new Color(0.05f, 0.078f, 0.108f, 1f), new Color(0.010f, 0.018f, 0.034f, 1f), t);
            for (int x = 0; x < w; x++) tex.SetPixel(x, y, c);
        }
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        var sp = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 1f);

        var sky = new GameObject("sky");
        sky.transform.SetParent(root, false);
        var sr = sky.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingOrder = -200;
        sky.transform.localScale = new Vector3((WORLD + 1200f) / w, 780f / h, 1f);
        sky.transform.position = new Vector3(WORLD / 2f, 300f, 3f);

        int hh = 128;
        var gtex = new Texture2D(2, hh, TextureFormat.RGBA32, false);
        for (int y = 0; y < hh; y++)
        {
            float t = (float)y / (hh - 1);
            float a = Mathf.Sin(t * Mathf.PI);
            for (int x = 0; x < 2; x++) gtex.SetPixel(x, y, new Color(0.01f, 0.018f, 0.033f, a * 0.45f));
        }
        gtex.Apply();
        gtex.filterMode = FilterMode.Bilinear;
        var topSp = Sprite.Create(gtex, new Rect(0, 0, 2, hh), new Vector2(0.5f, 0f), 1f);

        var top = new GameObject("topShade");
        top.transform.SetParent(root, false);
        var tsr = top.AddComponent<SpriteRenderer>();
        tsr.sprite = topSp;
        tsr.sortingOrder = -80;
        top.transform.localScale = new Vector3((WORLD + 700f) / 2f, 300f / hh, 1f);
        top.transform.position = new Vector3(WORLD / 2f, 240f, 1.8f);

        var bot = new GameObject("botShade");
        bot.transform.SetParent(root, false);
        var bsr = bot.AddComponent<SpriteRenderer>();
        bsr.sprite = topSp;
        bsr.flipY = true;
        bsr.sortingOrder = -79;
        bot.transform.localScale = new Vector3((WORLD + 700f) / 2f, 220f / hh, 1f);
        bot.transform.position = new Vector3(WORLD / 2f, 160f, 1.8f);

        // луна и её ореол
        if (glowSprite != null)
        {
            var moonGlow = new GameObject("moonGlow");
            moonGlow.transform.SetParent(root, false);
            var mgsr = moonGlow.AddComponent<SpriteRenderer>();
            mgsr.sprite = glowSprite;
            mgsr.color = new Color(0.66f, 0.78f, 0.98f, 0.5f);
            mgsr.sortingOrder = -78;
            moonGlow.transform.localScale = new Vector3(2.6f, 2.6f, 1f);
            moonGlow.transform.position = new Vector3(4020f, 470f, 1.7f);

            var moon = new GameObject("moon");
            moon.transform.SetParent(root, false);
            var msr = moon.AddComponent<SpriteRenderer>();
            msr.sprite = glowSprite;
            msr.color = new Color(0.9f, 0.94f, 1f, 0.85f);
            msr.sortingOrder = -77;
            moon.transform.localScale = new Vector3(0.6f, 0.6f, 1f);
            moon.transform.position = new Vector3(4020f, 470f, 1.7f);
        }
    }

    void BuildBackground()
    {
        var root = new GameObject("BG").transform;
        if (BG_VARIANT == 0)
        {
            // Единый масштаб по обеим осям: размер окружения не зависит от длины уровня.
            if (dockSprite != null)
            {
                float scale = (H / VIEW) / dockSprite.texture.height;
                float tileW = dockSprite.texture.width * scale;
                int count = Mathf.CeilToInt(WORLD / tileW);
                for (int i = 0; i < count; i++)
                {
                    var go = new GameObject("bgHarbor" + i);
                    go.transform.SetParent(root, false);
                    var sr = go.AddComponent<SpriteRenderer>();
                    sr.sprite = dockSprite;
                    sr.flipX = i % 2 == 1;
                    sr.sortingOrder = -100;
                    sr.color = new Color(1.15f, 1.22f, 1.30f, 1f);
                    go.transform.localScale = new Vector3(scale, scale, 1f);
                    go.transform.position = new Vector3(tileW * (i + 0.5f), -30f, 2f);
                }
            }
        }
        else
        {
            // вариант B: слои силуэтов города
            AddSkyline(root, 160f, 460f, new Color(0.150f, 0.225f, 0.320f, 1f), 11);
            AddSkyline(root, 90f,  380f, new Color(0.100f, 0.155f, 0.225f, 1f), 23);
            AddSkyline(root, 20f,  280f, new Color(0.055f, 0.095f, 0.145f, 1f), 37);
        }
    }

    void AddSkyline(Transform root, float baseY, float h, Color col, int seed)
    {
        int w = 2048, H = Mathf.RoundToInt(h);
        var tex = new Texture2D(w, H, TextureFormat.RGBA32, false);
        var rnd = new System.Random(seed);
        for (int yy = 0; yy < H; yy++) for (int xx = 0; xx < w; xx++) tex.SetPixel(xx, yy, Color.clear);
        float x = 0;
        while (x < w)
        {
            int bw = rnd.Next(24, 72);
            int bh = rnd.Next((int)(H * 0.25f), H);
            for (int bx = (int)x; bx < Mathf.Min(w, (int)x + bw); bx++)
                for (int by = 0; by < bh; by++) tex.SetPixel(bx, by, col);
            if (rnd.Next(0, 3) == 0)
            {
                int tw = 16, th = rnd.Next(8, 20);
                int cx = (int)x + bw / 2;
                for (int tx = cx - tw / 2; tx < cx + tw / 2; tx++)
                    for (int ty = bh; ty < bh + th && ty < H; ty++) tex.SetPixel(tx, ty, col);
            }
            x += bw + rnd.Next(2, 14);
        }
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        var sp = Sprite.Create(tex, new Rect(0, 0, w, H), new Vector2(0.5f, 0f), 1f);
        var go = new GameObject("skyline");
        go.transform.SetParent(root, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingOrder = -100;
        go.transform.localScale = new Vector3(WORLD * 1.6f / w, 1f, 1f);
        go.transform.position = new Vector3(WORLD / 2f, baseY, 2f);
    }

    Sprite MakeFadeSprite(bool toLeft)
    {
        int w = 256;
        var tex = new Texture2D(w, 4, TextureFormat.RGBA32, false);
        for (int x = 0; x < w; x++)
        {
            float t = (float)x / (w - 1);
            float a = Mathf.Pow(toLeft ? 1f - t : t, 1.6f);
            for (int y = 0; y < 4; y++) tex.SetPixel(x, y, new Color(0.008f, 0.014f, 0.026f, a));
        }
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        return Sprite.Create(tex, new Rect(0, 0, w, 4), new Vector2(toLeft ? 1f : 0f, 0.5f), 1f);
    }

    void BuildEdgeFade()
    {
        var root = new GameObject("EdgeFade").transform;

        var left = new GameObject("fadeL");
        left.transform.SetParent(root, false);
        var lsr = left.AddComponent<SpriteRenderer>();
        lsr.sprite = MakeFadeSprite(true);
        lsr.sortingOrder = 7;
        left.transform.localScale = new Vector3(520f / 256f, 620f / 4f, 1f);
        left.transform.position = new Vector3(0f, 270f, 1.2f);

        var right = new GameObject("fadeR");
        right.transform.SetParent(root, false);
        var rsr = right.AddComponent<SpriteRenderer>();
        rsr.sprite = MakeFadeSprite(false);
        rsr.sortingOrder = 7;
        right.transform.localScale = new Vector3(520f / 256f, 620f / 4f, 1f);
        right.transform.position = new Vector3(WORLD, 270f, 1.2f);
    }

    void BuildWater()
    {
        var root = new GameObject("Water").transform;
        if (waterSprite == null) return;
        const float tileW = 760f, tileH = 150f;
        var waterTile = Sprite.Create(waterSprite.texture, new Rect(260f, 280f, tileW, tileH), new Vector2(0.5f, 0f), 1f);
        int count = Mathf.CeilToInt(WORLD / tileW) + 1;
        for (int i = 0; i < count; i++)
        {
            var go = new GameObject("waterTile" + i);
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = waterTile;
            sr.sortingOrder = 2;
            sr.color = new Color(0.16f, 0.25f, 0.32f, 0.72f);
            go.transform.position = new Vector3(tileW * (i + 0.5f), -80f, 1.1f);
            waterStrips.Add(sr);
        }
    }

    void BuildPlatforms()
    {
        if (platsRoot == null) platsRoot = new GameObject("Plats").transform;
        foreach (Transform ch in platsRoot) Object.Destroy(ch.gameObject);
        foreach (var p in plats)
        {
            var deck = new GameObject("deck");
            deck.transform.SetParent(platsRoot, false);
            var sr = deck.AddComponent<SpriteRenderer>();
            sr.sprite = MakeDeckSprite(Mathf.RoundToInt(p.w));
            sr.sortingOrder = 6;
            deck.transform.position = new Vector3(p.x + p.w / 2f, p.y + 2f, 1f);

            int posts = Mathf.Max(2, Mathf.RoundToInt(p.w / 190f));
            for (int i = 0; i < posts; i++)
            {
                float px = p.x + p.w * (i + 0.5f) / posts;
                const float ph = 88f;
                MakeBar(platsRoot, "post", px, p.y - ph / 2f, 13f, ph, new Color(0.075f, 0.06f, 0.055f, 0.95f), 3);
            }
        }
    }

    Sprite MakeDeckSprite(int w)
    {
        int h = 24;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        var rnd = new System.Random(1234 + w);
        var cols = new Color[w * h];
        for (int x = 0; x < w; x++)
        {
            float plank = Mathf.Repeat(x, 54f);
            bool gap = plank < 2.5f;
            float shade = 0.82f + 0.18f * Mathf.PerlinNoise(x * 0.05f, 3.3f);
            for (int y = 0; y < h; y++)
            {
                Color c;
                if (y >= h - 3) c = new Color(0.50f, 0.41f, 0.29f);
                else if (y >= h - 5) c = new Color(0.34f, 0.26f, 0.19f);
                else if (y <= 2) c = new Color(0.09f, 0.07f, 0.065f);
                else c = new Color(0.215f, 0.165f, 0.125f);
                float grain = 0.86f + 0.14f * Mathf.PerlinNoise(x * 0.4f, y * 0.9f + 7f);
                c *= shade * grain;
                if (gap && y > 2) c *= 0.45f;
                if (y > 2 && y < 6 && (x % 54) > 26 && (x % 54) < 29) c *= 0.7f;
                if ((x % 54 == 8 || x % 54 == 45) && (y == h - 8 || y == h - 12)) c = new Color(0.08f, 0.075f, 0.07f);
                c.a = 1f;
                cols[y * w + x] = c;
            }
        }
        tex.SetPixels(cols);
        tex.Apply();
        tex.filterMode = FilterMode.Point;
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 1f), 1f);
    }

    GameObject MakeBar(Transform parent, string name, float cx, float cy, float w, float h, Color col, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = square;
        sr.color = col;
        sr.sortingOrder = order;
        go.transform.position = new Vector3(cx, cy, 1f);
        go.transform.localScale = new Vector3(w, h, 1f);
        return go;
    }

    Sprite MakeGlowSprite()
    {
        int n = 128;
        var tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n * 2f - 1f;
                float dy = (y + 0.5f) / n * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a;
                tex.SetPixel(x, y, new Color(1f, 0.78f, 0.48f, a * 0.85f));
            }
        }
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        return Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), 1f);
    }

    void BuildProps()
    {
        if (propsRoot == null) propsRoot = new GameObject("Props").transform;
        foreach (Transform ch in propsRoot) Object.Destroy(ch.gameObject);

        if (lighthouseSprite != null)
        {
            var lh = new GameObject("lighthouse");
            lh.transform.SetParent(propsRoot, false);
            var sr = lh.AddComponent<SpriteRenderer>();
            sr.sprite = lighthouseUnlitSprite != null ? lighthouseUnlitSprite : lighthouseSprite;
            sr.sortingOrder = -20;
            lighthouseSR = sr;
            float lighthouseY = H - 300f - (levelIndex == 2 ? 24f : 0f);
            lh.transform.position = new Vector3(4246f, lighthouseY, 1.4f);

            var beam = new GameObject("lhglow");
            beam.transform.SetParent(lh.transform, false);
            var bsr = beam.AddComponent<SpriteRenderer>();
            bsr.sprite = glowSprite;
            bsr.sortingOrder = 3;
            bsr.color = new Color(1f, 0.74f, 0.42f, 0.025f);
            beam.transform.localPosition = new Vector3(0f, 300f, 0f);
            beam.transform.localScale = new Vector3(1.6f, 1.6f, 1f);
            lhGlow = bsr;
        }

        for (int i = 0; i < lamps.Count; i++)
        {
            var go = new GameObject("lamp" + i);
            go.transform.SetParent(propsRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = lampUnlitSprite != null ? lampUnlitSprite : lampSprite;
            sr.sortingOrder = 16;
            sr.color = new Color(0.72f, 0.78f, 0.86f, 1f);
            go.transform.position = new Vector3(lamps[i].x, lamps[i].y - 2f, 1.3f);
            lamps[i].sr = sr;

            var g = new GameObject("lampglow" + i);
            g.transform.SetParent(go.transform, false);
            var gsr = g.AddComponent<SpriteRenderer>();
            gsr.sprite = glowSprite;
            gsr.sortingOrder = 15;
            gsr.color = new Color(1f, 0.76f, 0.45f, 0f);
            g.transform.localPosition = new Vector3(0f, 128f, 0f);
            g.transform.localScale = new Vector3(1.6f, 1.6f, 1f);
            lamps[i].glow = gsr;
        }
    }

    void BuildClaws()
    {
        var root = new GameObject("Claws").transform;
        for (int i = 0; i < claws.Length; i++)
        {
            var go = new GameObject("claw" + i);
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = square;
            sr.color = new Color(0.86f, 0.13f, 0.1f, 0f);
            sr.sortingOrder = 25;
            go.SetActive(false);
            claws[i] = sr;
        }
    }

    class Fx
    {
        public Transform tr;
        public SpriteRenderer sr;
        public float vx, vy, phase;
    }

    readonly List<Fx> rains = new List<Fx>();
    readonly List<Fx> fogs = new List<Fx>();
    readonly List<Fx> embers = new List<Fx>();

    Sprite MakeFogSprite()
    {
        int w = 512, h = 128;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        for (int y = 0; y < h; y++)
        {
            for (int x = 0; x < w; x++)
            {
                float nx = (x + 0.5f) / w * 2f - 1f;
                float ny = (y + 0.5f) / h * 2f - 1f;
                float d = Mathf.Sqrt(nx * nx * 1.3f + ny * ny);
                float a = Mathf.Clamp01(1f - d);
                a *= a;
                float n = Mathf.PerlinNoise(x * 0.012f, y * 0.03f);
                a *= 0.55f + 0.7f * n;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
        }
        tex.Apply();
        tex.filterMode = FilterMode.Bilinear;
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 1f);
    }

    void BuildFx()
    {
        var root = new GameObject("FX").transform;
        var fogSpr = MakeFogSprite();

        for (int i = 0; i < 3; i++)
        {
            var go = new GameObject("fog" + i);
            go.transform.SetParent(root, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = fogSpr;
            sr.color = new Color(0.62f, 0.76f, 0.9f, 0.13f - i * 0.025f);
            sr.sortingOrder = -70 + i;
            go.transform.position = new Vector3(400f + i * 700f, 330f - i * 45f, 1.9f);
            go.transform.localScale = new Vector3(4.6f, 1.7f + i * 0.3f, 1f);
            fogs.Add(new Fx { tr = go.transform, sr = sr, vx = 5f + i * 3.5f, vy = 0f, phase = i * 1.7f });
        }

        for (int i = 0; i < 64; i++)
        {
            var go = new GameObject("rain" + i);
            go.transform.SetParent(cam.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = square;
            sr.color = new Color(0.7f, 0.83f, 1f, 0.12f);
            sr.sortingOrder = 40;
            var f = new Fx
            {
                tr = go.transform,
                sr = sr,
                vy = 620f + Random.value * 420f,
                vx = -60f,
                phase = Random.value * 6.28f
            };
            go.transform.localPosition = new Vector3(Random.Range(-520f, 520f), Random.Range(-280f, 280f), 6f);
            go.transform.localScale = new Vector3(1.4f, 11f + Random.value * 9f, 1f);
            rains.Add(f);
        }

        for (int i = 0; i < 16; i++)
        {
            var go = new GameObject("ember" + i);
            go.transform.SetParent(cam.transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = glowSprite != null ? glowSprite : square;
            sr.color = new Color(1f, 0.74f, 0.42f, 0.5f);
            sr.sortingOrder = 41;
            var f = new Fx
            {
                tr = go.transform,
                sr = sr,
                vy = 16f + Random.value * 26f,
                vx = Random.Range(-10f, 10f),
                phase = Random.value * 6.28f
            };
            go.transform.localPosition = new Vector3(Random.Range(-480f, 480f), Random.Range(-260f, 260f), 6f);
            go.transform.localScale = new Vector3(0.035f, 0.035f, 1f);
            embers.Add(f);
        }
    }

    void UpdateFx(float dt, float time)
    {
        for (int i = 0; i < waterStrips.Count; i++)
        {
            var p = waterStrips[i].transform.position;
            p.y = -80f + Mathf.Sin(time * 1.15f + i * 0.7f) * 1.5f;
            waterStrips[i].transform.position = p;
        }
        for (int i = 0; i < lamps.Count; i++)
        {
            if (lamps[i].lit && lamps[i].glow != null)
                lamps[i].glow.color = new Color(1f, 0.76f, 0.45f, 0.78f + Mathf.Sin(time * 3f + i) * 0.1f);
        }
        for (int i = 0; i < fogs.Count; i++)
        {
            var f = fogs[i];
            var p = f.tr.position;
            p.x += f.vx * dt;
            p.y = f.tr.position.y + Mathf.Sin(time * 0.4f + f.phase) * 2f * dt;
            if (p.x - 1100f > camX) p.x = camX - 1200f;
            if (p.x + 1100f < camX) p.x = camX + 1200f;
            f.tr.position = p;
            var c = f.sr.color;
            c.a = (0.11f - i * 0.02f) * (0.75f + 0.25f * Mathf.Sin(time * 0.5f + f.phase));
            f.sr.color = c;
        }

        for (int i = 0; i < rains.Count; i++)
        {
            var f = rains[i];
            var p = f.tr.localPosition;
            p.y -= f.vy * dt;
            p.x += f.vx * dt;
            if (p.y < -300f || p.x < -560f)
            {
                p.y = Random.Range(240f, 320f);
                p.x = Random.Range(-540f, 560f);
            }
            f.tr.localPosition = p;
        }

        for (int i = 0; i < embers.Count; i++)
        {
            var f = embers[i];
            var p = f.tr.localPosition;
            p.y += f.vy * dt;
            p.x += Mathf.Sin(time * 1.3f + f.phase) * 12f * dt;
            if (p.y > 300f)
            {
                p.y = -280f;
                p.x = Random.Range(-480f, 480f);
            }
            f.tr.localPosition = p;
            var c = f.sr.color;
            c.a = 0.22f + 0.3f * (0.5f + 0.5f * Mathf.Sin(time * 2.4f + f.phase));
            f.sr.color = c;
        }
    }

    void BuildPlayer()
    {        player = new GameObject("Player");
        playerSR = player.AddComponent<SpriteRenderer>();
        playerSR.sprite = idleFrames[0];
        playerSR.sortingOrder = 20;
        player.transform.localScale = new Vector3(ART * face, ART, 1f);

        shadowA = new GameObject("shadowA");
        shadowA.SetActive(false);
        shadowASR = shadowA.AddComponent<SpriteRenderer>();
        shadowASR.sprite = shadowIdleFrames[0];
        shadowASR.color = new Color(1f, 1f, 1f, 0.94f);
        shadowASR.sortingOrder = 5;

        shadowB = new GameObject("shadowB");
        shadowB.SetActive(false);
        shadowBSR = shadowB.AddComponent<SpriteRenderer>();
        shadowBSR.sprite = shadowIdleFrames[0];
        shadowBSR.color = new Color(0.82f, 0.88f, 1f, 0.76f);
        shadowBSR.sortingOrder = 4;
    }

    void BuildNight()
    {
        var shader = Shader.Find("Game/Night");
        if (shader == null) return;
        nightQuad = new GameObject("night");
        nightQuad.transform.SetParent(cam.transform, false);
        nightQuad.transform.localPosition = new Vector3(0f, 0f, 5f);
        nightQuad.transform.localScale = new Vector3(1200f, 700f, 1f);
        var mr = nightQuad.AddComponent<MeshRenderer>();
        var mf = nightQuad.AddComponent<MeshFilter>();
        mf.sharedMesh = QuadMesh();
        nightMat = new Material(shader);
        nightMat.renderQueue = 3100;
        mr.sharedMaterial = nightMat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
    }

    static Mesh QuadMesh()
    {
        var m = new Mesh();
        m.vertices = new Vector3[]
        {
            new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
            new Vector3(-0.5f, 0.5f, 0f),  new Vector3(0.5f, 0.5f, 0f)
        };
        m.uv = new Vector2[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
        m.triangles = new int[] { 0, 2, 1, 2, 3, 1 };
        m.RecalculateNormals();
        return m;
    }

    void BuildBits()
    {
        for (int i = 0; i < 26; i++)
        {
            var go = new GameObject("bit" + i);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = square;
            sr.sortingOrder = 30;
            go.SetActive(false);
            bits.Add(go.transform);
            bitVel.Add(Vector3.zero);
        }
    }

    // ───────────────────────── уровни

    const int PLAYABLE_LEVELS = 3;

    LevelDef[] BuildLevels()
    {
        return new[] { OriginalLevel(), SecondLevel(), ThirdLevel() };
    }

    static void AddPlatform(LevelDef def, float x, float y, float w)
    {
        def.plats.Add(new Plat { x = x, y = y, w = w });
    }

    LevelDef OriginalLevel()
    {
        var def = new LevelDef();
        AddPlatform(def, 0f, 430f, 620f);
        AddPlatform(def, 690f, 420f, 530f);
        AddPlatform(def, 1290f, 430f, 520f);
        AddPlatform(def, 1880f, 390f, 280f);
        AddPlatform(def, 2230f, 340f, 270f);
        AddPlatform(def, 2570f, 300f, 300f);
        AddPlatform(def, 2940f, 330f, 280f);
        AddPlatform(def, 3290f, 300f, 260f);
        AddPlatform(def, 3620f, 300f, 780f);
        def.lamps.Add(new Lamp { x = 980f, y = 420f });
        def.lamps.Add(new Lamp { x = 2020f, y = 390f });
        def.lamps.Add(new Lamp { x = 3420f, y = 300f });
        return def;
    }

    LevelDef SecondLevel()
    {
        var def = new LevelDef();
        AddPlatform(def, 0f, 430f, 600f);
        AddPlatform(def, 680f, 420f, 280f);
        AddPlatform(def, 1050f, 360f, 220f);
        AddPlatform(def, 1340f, 410f, 200f);
        AddPlatform(def, 1640f, 330f, 190f);
        AddPlatform(def, 1900f, 380f, 220f);
        AddPlatform(def, 2220f, 300f, 180f);
        AddPlatform(def, 2480f, 350f, 200f);
        AddPlatform(def, 2770f, 280f, 180f);
        AddPlatform(def, 3020f, 340f, 200f);
        AddPlatform(def, 3290f, 300f, 220f);
        AddPlatform(def, 3620f, 300f, 780f);
        def.lamps.Add(new Lamp { x = 1160f, y = 360f });
        def.lamps.Add(new Lamp { x = 2860f, y = 280f });
        return def;
    }

    LevelDef ThirdLevel()
    {
        var def = new LevelDef();
        AddPlatform(def, 0f, 430f, 560f);
        AddPlatform(def, 680f, 400f, 190f);
        AddPlatform(def, 1000f, 330f, 170f);
        AddPlatform(def, 1290f, 390f, 160f);
        AddPlatform(def, 1570f, 310f, 160f);
        AddPlatform(def, 1840f, 390f, 150f);
        AddPlatform(def, 2100f, 320f, 150f);
        AddPlatform(def, 2350f, 400f, 150f);
        AddPlatform(def, 2600f, 320f, 140f);
        AddPlatform(def, 2840f, 390f, 150f);
        AddPlatform(def, 3090f, 300f, 140f);
        AddPlatform(def, 3340f, 360f, 160f);
        AddPlatform(def, 3620f, 300f, 780f);
        def.lamps.Add(new Lamp { x = 1370f, y = 390f });
        def.lamps.Add(new Lamp { x = 2915f, y = 390f });
        return def;
    }

    void LoadLevelData(int idx)
    {
        var def = levels[idx];
        plats = new List<Plat>(def.plats.Count);
        foreach (var p in def.plats)
        {
            var np = p;
            np.y = H - p.y;
            plats.Add(np);
        }
        lamps = new List<Lamp>(def.lamps.Count);
        foreach (var l in def.lamps)
        {
            lamps.Add(new Lamp { x = l.x, y = H - l.y, lit = false });
        }
    }

    void LoadLevel(int idx)
    {
        levelIndex = idx;
        LoadLevelData(idx);
        BuildPlatforms();
        BuildProps();
        ResetGame();
        storyT = 5.5f;
    }

    // ───────────────────────── состояние

    void ResetGame()
    {
        pos = new Vector2(230f, H - 430f);
        vel = Vector2.zero;
        onGround = true;
        face = 1;
        oil = 100f;
        raised = false;
        t = 0f;
        runTimer = 0f;
        animTimer = 0f;
        paused = false;
        won = false;
        deadOverlay = false;
        finalShown = false;
        dying = 0f;
        dyingType = "";
        deaths = 0;
        hintTimer = 0f;
        goalHintT = shadowHintT = shadowHitT = 0f;
        shake = 0f;
        hitFlash = 0f;
        camX = 0f;
        hudHintT = 0f;
        winAnimT = 0f;
        wonShown = false;
        shadowWasActive = false;
        shadowFrame = 0;
        coyoteT = jumpBufferT = 0f;
        wasAirborne = false;
        checkpoint = new Vector2(230f, H - 430f);
        trail.Clear();
        trailTime = trailAccumulator = 0f;
        nearLampRef = null;
        foreach (var l in lamps)
        {
            l.lit = false;
            l.charge = 0f;
            if (l.sr != null)
            {
                l.sr.sprite = lampUnlitSprite != null ? lampUnlitSprite : lampSprite;
                l.sr.color = new Color(0.72f, 0.78f, 0.86f, 1f);
            }
            if (l.glow != null) l.glow.color = new Color(1f, 0.76f, 0.45f, 0f);
        }
        if (lighthouseSR != null) lighthouseSR.sprite = lighthouseUnlitSprite != null ? lighthouseUnlitSprite : lighthouseSprite;
        if (lhGlow != null) lhGlow.color = new Color(1f, 0.74f, 0.42f, 0.025f);
        biteTimer = 0f;
        clawTimer = 0f;
        nearLamp = false;
        for (int i = 0; i < 2; i++)
        {
            shPos[i] = pos;
            shVel[i] = Vector2.zero;
            shState[i] = 0;
            shT[i] = 0f;
        }
        for (int i = 0; i < claws.Length; i++) if (claws[i] != null) claws[i].gameObject.SetActive(false);
        for (int i = 0; i < bits.Count; i++) bits[i].gameObject.SetActive(false);
        RecordTrailFrame();
        ApplyCamera();

        if (shotX >= 0f)
        {
            pos.x = shotX;
            checkpoint = pos;
            for (int i = 0; i < plats.Count; i++)
            {
                var p = plats[i];
                if (pos.x >= p.x && pos.x <= p.x + p.w) { pos.y = p.y; onGround = true; break; }
            }
            trail.Clear();
            RecordTrailFrame();
        }
        if (shotPath != null && shotShow == "lit")
        {
            for (int i = 0; i < lamps.Count; i++) IgniteLamp(lamps[i]);
            pos = new Vector2(4170f, 0f);
            for (int i = 0; i < plats.Count; i++)
            {
                var p = plats[i];
                if (pos.x >= p.x && pos.x <= p.x + p.w) { pos.y = p.y; onGround = true; break; }
            }
            trail.Clear();
            RecordTrailFrame();
        }
        if (shotWarm > 0f)
        {
            for (int i = 0; i < (int)shotWarm; i++) Step(1f / 60f);
            Animate(0f);
            ApplyCamera();
            UpdateNight();
        }

        if (shotPath != null && shotShow == "shadowlamp")
        {
            pos = new Vector2(980f, 120f);
            vel = Vector2.zero;
            onGround = true;
            Step(1f / 60f);
            Animate(0f);
            ApplyCamera();
        }
        if (shotShow == "pause") paused = true;
        else if (shotShow == "win") { won = true; wonShown = true; t = 42f; deaths = 1; oil = 37f; }
        else if (shotShow == "dead") { deadOverlay = true; }
        else if (shotShow == "final") { finalShown = true; levelIndex = PLAYABLE_LEVELS - 1; }
    }

    void Update()
    {
        float dt = Mathf.Min(Time.deltaTime, 0.05f);

        lightningT -= dt;
        if (lightningT <= 0f)
        {
            lightningT = Random.Range(9f, 19f);
            flashA = 1f;
        }
        flashA = Mathf.Max(0f, flashA - dt * 2.6f);

        if (uiPhase == 0)
        {
            if (!(shotPath != null && shotShow == "splash")) splashT += dt;
            if (splashT > 0.5f && (Input.anyKeyDown || splashT > 4.5f)) { uiPhase = 1; splashT = 0f; }
        }
        else if (uiPhase == 1)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) StartGame();
        }
        else
        {
            if (Input.GetKeyDown(KeyCode.P) || Input.GetKeyDown(KeyCode.Escape)) TogglePause();
            if (Input.GetKeyDown(KeyCode.R)) ResetGame();
            if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow)) jumpBufferT = 0.12f;
        }

        ApplyViewport();
        Step(dt);
        Animate(dt);
        UpdateClaws(dt);
        ApplyCamera();
        UpdateFx(dt, Time.time);
        UpdateNight();

        if (won && !wonShown)
        {
            winAnimT += dt;
            float k = Mathf.Clamp01(winAnimT / 1.6f);
            if (lhGlow != null)
            {
                lhGlow.color = new Color(1f, 0.74f, 0.42f, 0.18f + k * 0.62f);
                float sc = 1.6f + k * 1.6f;
                lhGlow.transform.localScale = new Vector3(sc, sc, 1f);
            }
            if (winAnimT >= 1.6f) wonShown = true;
        }

        if (Input.GetKeyDown(KeyCode.F11)) ToggleFullscreen();

        if (shotPath != null)
        {
            float currentRealtime = Time.realtimeSinceStartup;
            shotClock += currentRealtime - previousShotRealtime;
            previousShotRealtime = currentRealtime;
            float captureDelay = Mathf.Max(won ? 2.0f : 1.2f, shotDelay);
            if (!shotDone && shotClock > captureDelay)
            {
                Debug.Log("SHOT_STATE show=" + shotShow + " level=" + (levelIndex + 1) +
                    " x=" + pos.x.ToString("F1") + " y=" + pos.y.ToString("F1") +
                    " oil=" + oil.ToString("F1") + " lit=" + LitLampCount() + "/" + lamps.Count +
                    " won=" + won + " wonShown=" + wonShown + " unlocked=" + unlocked +
                    " deaths=" + deaths + " deadOverlay=" + deadOverlay);
                ScreenCapture.CaptureScreenshot(shotPath);
                shotDone = true;
                shotClock = 0f;
            }
            else if (shotDone && shotClock > 0.6f)
            {
                Application.Quit();
            }
        }
    }

    void TogglePause()
    {
        if (!won && dying == 0) paused = !paused;
    }

    void StartGame()
    {
        StartGame(unlocked - 1);
    }

    void StartGame(int idx)
    {
        if (idx < 0 || idx >= unlocked) return;
        LoadLevel(idx);
        showHelp = false;
        showLevelSelect = false;
        showCustomization = false;
        uiPhase = 2;
    }

    void NextLevel()
    {
        if (levelIndex < levels.Length - 1) LoadLevel(levelIndex + 1);
        else ShowFinal();
    }

    void ShowFinal()
    {
        wonShown = false;
        finalShown = true;
        if (lighthouseSR != null) lighthouseSR.sprite = lighthouseSprite;
        if (lhGlow != null) lhGlow.color = new Color(1f, 0.74f, 0.42f, 0.85f);
    }

    void Step(float dt)
    {
        if (uiPhase != 2) return;
        if (paused) return;
        if (dying > 0)
        {
            TickDeath(dt);
            return;
        }
        if (won || deadOverlay) return;

        t += dt;
        hudHintT += dt;
        storyT = Mathf.Max(0f, storyT - dt);
        goalHintT = Mathf.Max(0f, goalHintT - dt);
        shadowHintT = Mathf.Max(0f, shadowHintT - dt);
        shadowHitT = Mathf.Max(0f, shadowHitT - dt);

        if (shotPath != null && shotAuto)
        {
            shotRight = true;
            shotRaise = false;
            for (int i = 0; i < lamps.Count; i++)
            {
                var lamp = lamps[i];
                if (!lamp.lit && Mathf.Abs(pos.x - lamp.x) < 42f && Mathf.Abs(pos.y - lamp.y) < 100f)
                {
                    shotRight = false;
                    shotRaise = true;
                    break;
                }
            }
            if (pos.x >= GOAL_X - 24f && LitLampCount() == lamps.Count) shotRaise = true;
            if (onGround)
            {
                for (int i = 0; i < plats.Count; i++)
                {
                    var platform = plats[i];
                    if (Mathf.Abs(pos.y - platform.y) < 2f && pos.x >= platform.x && pos.x <= platform.x + platform.w &&
                        platform.x + platform.w - pos.x < 4f && platform.x + platform.w < GOAL_X - 10f)
                    {
                        jumpBufferT = 0.12f;
                        break;
                    }
                }
            }
        }

        bool left = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
        bool right = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) || (shotPath != null && shotRight);
        raised = Input.GetKey(KeyCode.F) || Input.GetKey(KeyCode.LeftShift) || (shotPath != null && shotRaise);

        if (right && !left) { face = 1; pos.x += SPEED * dt; runTimer += dt; }
        else if (left && !right) { face = -1; pos.x -= SPEED * dt; runTimer += dt; }

        pos.x = Mathf.Clamp(pos.x, 20f, WORLD - 60f);

        coyoteT -= dt;
        jumpBufferT -= dt;
        if (onGround) coyoteT = 0.12f;

        if (jumpBufferT > 0f && (onGround || coyoteT > 0f))
        {
            vel.y = JUMP_V;
            onGround = false;
            coyoteT = 0f;
            jumpBufferT = 0f;
        }

        bool wasAir = !onGround;
        float fallSpeed = 0f;
        float prevY = pos.y;
        vel.y -= GRAV * dt;
        pos.y += vel.y * dt;

        bool landed = false;
        if (vel.y <= 0f)
        {
            for (int i = 0; i < plats.Count; i++)
            {
                var p = plats[i];
                if (pos.x + FOOT_HALF_WIDTH < p.x || pos.x - FOOT_HALF_WIDTH > p.x + p.w) continue;
                if (prevY >= p.y - LANDING_SNAP && pos.y <= p.y)
                {
                    fallSpeed = prevY - pos.y;
                    pos.y = p.y;
                    vel.y = 0f;
                    onGround = true;
                    landed = true;
                    break;
                }
            }
        }
        if (landed && wasAir)
        {
            LandDust(fallSpeed);
            if (fallSpeed > 840f) shake = Mathf.Max(shake, 4f);
        }
        bool stillOnPlat = false;
        if (onGround)
        {
            for (int i = 0; i < plats.Count; i++)
            {
                var p = plats[i];
                if (pos.x + FOOT_HALF_WIDTH >= p.x && pos.x - FOOT_HALF_WIDTH <= p.x + p.w && Mathf.Abs(pos.y - p.y) < 2f)
                {
                    stillOnPlat = true;
                    break;
                }
            }
            if (!stillOnPlat)
            {
                onGround = false;
                vel.y = 0f;
            }
        }

        float passiveDrain = 1.4f + levelIndex * 0.35f;
        float raisedDrain = 7f + levelIndex * 1f;
        oil -= (raised ? raisedDrain : passiveDrain) * dt;

        nearLamp = false;
        nearLampRef = null;
        for (int i = 0; i < lamps.Count; i++)
        {
            var l = lamps[i];
            if (l.lit) continue;
            bool here = Mathf.Abs(pos.x - l.x) < 54f && Mathf.Abs(pos.y - l.y) < 100f;
            if (!here) { l.charge = 0f; continue; }
            nearLamp = true;
            nearLampRef = l;
            if (raised)
            {
                l.charge += dt;
                if (l.charge >= LAMP_CHARGE_TIME) IgniteLamp(l);
            }
            else l.charge = 0f;
        }

        RecordTrail(dt);

        // затухание частиц пыли после приземления
        for (int i = 0; i < bits.Count; i++)
        {
            var b = bits[i];
            if (!b.gameObject.activeSelf) continue;
            var sr = b.GetComponent<SpriteRenderer>();
            var c = sr.color;
            c.a *= Mathf.Pow(0.95f, dt * 60f);
            sr.color = c;
            b.position += bitVel[i] * dt * 60f;
            var v = bitVel[i]; v.y -= 180f * dt; bitVel[i] = v;
            if (c.a < 0.05f) b.gameObject.SetActive(false);
        }

        UpdateShadows(dt);

        if (hintTimer > 0f) hintTimer -= dt;
        if (shake > 0.3f) shake *= Mathf.Pow(0.92f, dt * 60f);
        if (hitFlash > 0f) hitFlash = Mathf.Max(0f, hitFlash - dt * 2.2f);

        if (oil <= 0f)
        {
            oil = 0f;
            StartDeath("oil");
            return;
        }
        if (pos.y <= H - WATER_Y)
        {
            StartDeath("water");
            return;
        }
        if (pos.x >= GOAL_X)
        {
            pos.x = GOAL_X;
            if (LitLampCount() < lamps.Count)
            {
                goalHintT = 2.5f;
                hudHintT = Mathf.Max(hudHintT, 6f);
            }
            else if (!raised)
            {
                goalHintT = 2.5f;
            }
            else
            {
                won = true;
                winAnimT = 0f;
                unlocked = Mathf.Max(unlocked, Mathf.Min(PLAYABLE_LEVELS, levelIndex + 2));
                PlayerPrefs.SetInt("LB_Unlocked", unlocked);
                PlayerPrefs.Save();
                if (lighthouseSR != null) lighthouseSR.sprite = lighthouseSprite;
            }
        }
    }

    int LitLampCount()
    {
        int count = 0;
        for (int i = 0; i < lamps.Count; i++) if (lamps[i].lit) count++;
        return count;
    }

    void IgniteLamp(Lamp lamp)
    {
        lamp.lit = true;
        lamp.charge = LAMP_CHARGE_TIME;
        checkpoint = new Vector2(lamp.x, lamp.y);
        oil = Mathf.Min(100f, oil + 32f);
        hintTimer = 3.5f;
        shake = Mathf.Max(shake, 2.5f);
        if (lamp.sr != null)
        {
            lamp.sr.sprite = lampSprite;
            lamp.sr.color = Color.white;
        }
        if (lamp.glow != null) lamp.glow.color = new Color(1f, 0.76f, 0.45f, 0.9f);
        for (int i = 0; i < 12; i++)
        {
            var b = bits[i];
            b.gameObject.SetActive(true);
            b.position = new Vector3(lamp.x + Random.Range(-18f, 18f), lamp.y + 105f + Random.Range(-8f, 16f), 0f);
            b.localScale = new Vector3(2f, 2f, 1f);
            var sr = b.GetComponent<SpriteRenderer>();
            sr.color = new Color(1f, 0.72f, 0.32f, 0.95f);
            bitVel[i] = new Vector3(Random.Range(-2f, 2f), Random.Range(1f, 3.5f), 0f);
        }
    }

    void RecordTrail(float dt)
    {
        trailTime += dt;
        trailAccumulator += dt;
        const float sampleStep = 1f / 60f;
        while (trailAccumulator >= sampleStep)
        {
            trailAccumulator -= sampleStep;
            RecordTrailFrame();
            if (trail.Count > 600) trail.RemoveAt(0);
        }
    }

    void RecordTrailFrame()
    {
        trail.Add(new TrailFrame
        {
            time = trailTime,
            pos = pos,
            face = face,
            grounded = onGround,
            vy = vel.y,
            runPhase = runTimer,
            idlePhase = animTimer
        });
    }

    void LandDust(float fallSpeed)
    {
        int n = Mathf.Clamp(Mathf.RoundToInt(fallSpeed / 180f), 3, 8);
        for (int i = 0; i < n; i++)
        {
            var b = bits[i];
            b.gameObject.SetActive(true);
            b.position = new Vector3(pos.x + Random.Range(-14f, 14f), pos.y + 4f, 0f);
            b.localScale = new Vector3(2f, 2f, 1f);
            var sr = b.GetComponent<SpriteRenderer>();
            sr.color = new Color(0.55f, 0.50f, 0.42f, 0.8f);
            bitVel[i] = new Vector3(Random.Range(-1.6f, 1.6f), Random.Range(0.4f, 1.4f), 0f);
        }
    }

    void UpdateShadows(float dt)
    {
        float startX = levelIndex == 0 ? 1000f : levelIndex == 1 ? 700f : 480f;
        // Однажды встреченные тени не исчезают при возвращении к первому фонарю.
        bool shadowActive = (shadowWasActive || pos.x > startX) && !won;
        if (shadowActive && !shadowWasActive) shadowHintT = 5f;
        shadowWasActive = shadowActive;
        for (int i = 0; i < 2; i++)
        {
            var go = i == 0 ? shadowA : shadowB;
            var sr = i == 0 ? shadowASR : shadowBSR;
            go.SetActive(false);
            shT[i] = Mathf.Max(0f, shT[i] - dt);
            if (!shadowActive || trail.Count == 0) continue;

            float delay = levelIndex == 0 ? (i == 0 ? 1.5f : 2.7f)
                        : levelIndex == 1 ? (i == 0 ? 1.25f : 2.2f)
                        : (i == 0 ? 1.0f : 1.8f);
            float target = trailTime - delay;
            if (trail[0].time > target) continue;
            int idx = trail.Count - 1;
            while (idx > 0 && trail[idx].time > target) idx--;
            TrailFrame frame = trail[idx];
            // Каждая тень проявляется на собственном участке пути, а не вся группа одновременно.
            float visibility = Mathf.SmoothStep(0f, 1f, (frame.pos.x - (startX - 90f)) / 130f);
            if (visibility < 0.01f) continue;
            shPos[i] = frame.pos;
            go.SetActive(true);

            bool near = visibility > 0.65f && Mathf.Abs(pos.x - frame.pos.x) < 48f && Mathf.Abs(pos.y - frame.pos.y) < 62f;
            if (near)
            {
                oil -= 7f * dt;
                shadowHitT = 0.35f;
                if (shT[i] <= 0f)
                {
                    shT[i] = 0.75f;
                    Bite(i);
                }
            }

            float sc = frame.face < 0 ? -1f : 1f;
            go.transform.position = new Vector3(frame.pos.x, frame.pos.y, 0.5f);
            go.transform.localScale = new Vector3(ART * sc, ART, 1f);

            Sprite s;
            if (!frame.grounded)
            {
                int jumpIndex = frame.vy > 360f ? 0 : frame.vy > 60f ? 1 : frame.vy > -90f ? 2 : frame.vy > -360f ? 3 : 4;
                s = shadowJumpFrames[Mathf.Clamp(jumpIndex, 0, shadowJumpFrames.Length - 1)];
            }
            else
            {
                float previousX = idx > 0 ? trail[idx - 1].pos.x : frame.pos.x;
                bool moving = Mathf.Abs(frame.pos.x - previousX) > 0.01f;
                s = moving ? shadowRunFrames[Mathf.Abs(Mathf.FloorToInt(frame.runPhase * 11f)) % shadowRunFrames.Length]
                           : shadowIdleFrames[Mathf.FloorToInt(frame.idlePhase * 5f) % shadowIdleFrames.Length];
            }
            sr.sprite = s;
            sr.flipX = false; // направление уже учтено знаком localScale, двойной разворот не нужен
            sr.color = i == 0 ? new Color(1f, 1f, 1f, 0.94f * visibility) : new Color(0.82f, 0.88f, 1f, 0.76f * visibility);
        }
    }

    void Bite(int i)
    {
        oil -= 2f;
        TriggerClaws(shPos[i]);
        shake = Mathf.Max(shake, 7f);
        hitFlash = Mathf.Max(hitFlash, 0.6f);
    }

    void TriggerClaws(Vector2 at)
    {
        clawTimer = 0.15f;
        float side = at.x < pos.x ? -1f : 1f;
        for (int i = 0; i < claws.Length; i++)
        {
            var c = claws[i];
            if (c == null) continue;
            c.gameObject.SetActive(true);
            c.transform.position = new Vector3(at.x - side * (6f + i * 2f), at.y + 8f + i * 20f, 0.4f);
            c.transform.rotation = Quaternion.Euler(0f, 0f, side * (24f - i * 12f) + Random.Range(-6f, 6f));
            c.transform.localScale = new Vector3(3.2f, 42f - i * 4f, 1f);
        }
    }

    void UpdateClaws(float dt)
    {
        if (clawTimer > 0f)
        {
            clawTimer -= dt;
            float a = Mathf.Clamp01(clawTimer / 0.15f) * 0.9f;
            for (int i = 0; i < claws.Length; i++)
            {
                if (claws[i] == null) continue;
                var col = claws[i].color;
                col.a = a;
                claws[i].color = col;
                claws[i].gameObject.SetActive(clawTimer > 0f);
            }
        }
        else
        {
            for (int i = 0; i < claws.Length; i++)
            {
                if (claws[i] != null && claws[i].gameObject.activeSelf) claws[i].gameObject.SetActive(false);
            }
        }
    }

    void Animate(float dt)
    {
        animTimer += dt;
        Sprite s;
        if (!onGround && dying == 0)
        {
            int idx = vel.y > 360f ? 0 : vel.y > 60f ? 1 : vel.y > -90f ? 2 : vel.y > -360f ? 3 : 4;
            s = jumpFrames[Mathf.Clamp(idx, 0, jumpFrames.Length - 1)];
        }
        else if (dying > 0)
        {
            s = playerSR.sprite;
        }
        else
        {
            bool moving = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow) || (shotPath != null && shotRight);
            if (moving) s = runFrames[Mathf.Abs(Mathf.FloorToInt(runTimer * 11f)) % runFrames.Length];
            else s = idleFrames[Mathf.FloorToInt(animTimer * 5f) % idleFrames.Length];
        }

        playerSR.sprite = s;
        playerSR.enabled = dying == 0;
        playerSR.flipX = false;
        player.transform.position = new Vector3(pos.x, pos.y, 0f);
        player.transform.localScale = new Vector3(ART * face, ART, 1f);
    }

    float visW = 960f;

    void ApplyViewport()
    {
        cam.rect = new Rect(0f, 0f, 1f, 1f);
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        float visH = H / VIEW;
        visW = Mathf.Max(W, visH * aspect);
        if (nightQuad != null) nightQuad.transform.localScale = new Vector3(visW + 8f, visH + 8f, 1f);
    }

    void ApplyCamera()
    {
        camX = Mathf.Clamp(pos.x - visW / 2f, 0f, WORLD - visW);
        cam.transform.position = new Vector3(camX + visW / 2f + shake * 0.4f, H / 2f / VIEW + shake * 0.2f, -10f);
    }

    void UpdateNight()
    {
        if (nightMat == null) return;
        float visH = H / VIEW;
        int n = 0;
        float r = (raised ? 320f : 185f);
        if (dying > 0f) r = Mathf.Max(46f, r * Mathf.Max(0f, 1f - dying / 1f));
        nightLights[n++] = new Vector4((pos.x - camX) / visW, (pos.y + 46f) / visH, r / visH, 0f);
        for (int i = 0; i < lamps.Count && n < 8; i++)
        {
            if (!lamps[i].lit) continue;
            float lx = lamps[i].x - camX;
            if (lx < -200f || lx > visW + 200f) continue;
            nightLights[n++] = new Vector4(lx / visW, (lamps[i].y + 128f) / visH, 150f / visH, 0f);
        }
        float lhx = 4246f - camX;
        if (won && lhx > -320f && lhx < visW + 320f && n < 8)
        {
            nightLights[n++] = new Vector4(lhx / visW, 540f / visH, 240f / visH, 0f);
        }
        nightMat.SetVectorArray("_Lights", nightLights);
        nightMat.SetFloat("_LightCount", n);
        nightMat.SetFloat("_Aspect", (visW + 8f) / (visH + 8f));
    }

    // ───────────────────────── смерть

    void StartDeath(string type)
    {
        if (shotPath != null && shotAuto)
            Debug.Log("AUTOTEST_DEATH type=" + type + " level=" + (levelIndex + 1) +
                " x=" + pos.x.ToString("F1") + " oil=" + oil.ToString("F1") + " lit=" + LitLampCount());
        dying = 0.001f;
        dyingType = type;
        deadOverlay = false;
        shake = 11f;
        hitFlash = type == "oil" ? 0.9f : 0.45f;
        for (int i = 0; i < bits.Count; i++)
        {
            var b = bits[i];
            b.gameObject.SetActive(true);
            b.position = new Vector3(pos.x + Random.Range(-22f, 22f), pos.y + Random.Range(10f, 100f), 0f);
            float sz = Random.Range(2f, 5f);
            b.localScale = new Vector3(sz, sz, 1f);
            var sr = b.GetComponent<SpriteRenderer>();
            sr.color = type == "oil" ? new Color(1f, 0.69f, 0.36f, 0.95f) : new Color(0.69f, 0.85f, 0.97f, 0.95f);
            bitVel[i] = new Vector3(Random.Range(-1.4f, 1.4f), type == "oil" ? Random.Range(0.7f, 2.3f) : Random.Range(-1.2f, -2.6f), 0f);
        }
    }

    void TickDeath(float dt)
    {
        dying += dt;
        for (int i = 0; i < bits.Count; i++)
        {
            var b = bits[i];
            if (!b.gameObject.activeSelf) continue;
            var v = bitVel[i];
            v.y += (dyingType == "oil" ? 180f : -432f) * dt;
            b.position += v * dt * 60f;
            var sr = b.GetComponent<SpriteRenderer>();
            var c = sr.color;
            c.a *= Mathf.Pow(0.975f, dt * 60f);
            sr.color = c;
            if (c.a < 0.03f) b.gameObject.SetActive(false);
        }
        shake = Mathf.Max(shake * Mathf.Pow(0.94f, dt * 60f), 0f);
        hitFlash = Mathf.Max(0f, hitFlash - dt * 1.6f);

        if (dyingType == "water")
        {
            if (dying > 0.85f)
            {
                pos = checkpoint;
                vel = Vector2.zero;
                oil = Mathf.Max(0f, oil - 14f);
                trail.Clear();
                trailTime = trailAccumulator = 0f;
                RecordTrailFrame();
                deaths++;
                dying = 0f;
                dyingType = "";
                for (int i = 0; i < 2; i++)
                {
                    shPos[i] = pos;
                    shVel[i] = Vector2.zero;
                    shState[i] = 0;
                    shT[i] = 0f;
                }
                for (int i = 0; i < bits.Count; i++) bits[i].gameObject.SetActive(false);
                if (oil <= 0f) StartDeath("oil");
            }
        }
        else if (dying > 1.4f)
        {
            deadOverlay = true;
        }
    }

    // ───────────────────────── HUD

    void EnsureStyles()
    {
        if (uiFont == null)
        {
            var embedded = Resources.Load<Font>("simhei");
            uiFont = embedded != null ? embedded : Font.CreateDynamicFontFromOSFont(new string[] { "Microsoft YaHei", "微软雅黑", "SimHei", "Arial" }, 18);
        }
        if (labelStyle != null) return;
        labelStyle = new GUIStyle(GUI.skin.label);
        labelStyle.font = uiFont;
        labelStyle.fontSize = 15;
        labelStyle.normal.textColor = new Color(0.83f, 0.77f, 0.66f);

        bigStyle = new GUIStyle(labelStyle);
        bigStyle.fontSize = 32;
        bigStyle.alignment = TextAnchor.MiddleCenter;
        bigStyle.normal.textColor = new Color(0.95f, 0.83f, 0.57f);

        smallStyle = new GUIStyle(labelStyle);
        smallStyle.fontSize = 13;
        smallStyle.alignment = TextAnchor.MiddleCenter;
        smallStyle.normal.textColor = new Color(0.72f, 0.7f, 0.64f, 0.75f);

        hugeStyle = new GUIStyle(labelStyle);
        hugeStyle.fontSize = 88;
        hugeStyle.alignment = TextAnchor.MiddleCenter;
        hugeStyle.normal.textColor = new Color(0.95f, 0.83f, 0.57f);

        subStyle = new GUIStyle(labelStyle);
        subStyle.fontSize = 17;
        subStyle.alignment = TextAnchor.MiddleCenter;
        subStyle.normal.textColor = new Color(0.8f, 0.76f, 0.68f);

        btnStyle = new GUIStyle(GUI.skin.button);
        btnStyle.font = uiFont;
        btnStyle.fontSize = 18;
        btnStyle.normal.textColor = new Color(0.89f, 0.85f, 0.75f);
        btnStyle.hover.textColor = Color.white;

        hotBtnStyle = new GUIStyle(btnStyle);
        hotBtnStyle.normal.textColor = new Color(0.09f, 0.13f, 0.19f);
    }

    void OnGUI()
    {
        EnsureStyles();
        bool menu = paused || wonShown || deadOverlay || finalShown;
        float k = Mathf.Min(Screen.width / W, Screen.height / H);
        float offX = (Screen.width - W * k) * 0.5f;
        float offY = (Screen.height - H * k) * 0.5f;
        GUI.matrix = Matrix4x4.TRS(new Vector3(offX, offY, 0f), Quaternion.identity, new Vector3(k, k, 1f));

        if (uiPhase == 0) { DrawSplash(); return; }
        if (uiPhase == 1) { DrawMenu(); return; }

        if (!menu)
        {
            // полоска масла
            Fill(new Rect(24f, 22f, 300f, 46f), new Color(0.03f, 0.055f, 0.09f, 0.62f));
            Fill(new Rect(36f, 38f, 200f, 12f), new Color(0.16f, 0.21f, 0.28f, 1f));
            Fill(new Rect(36f, 38f, 2f * oil, 12f), oil > 30f ? new Color(0.94f, 0.75f, 0.44f) : new Color(0.88f, 0.4f, 0.31f));
            Out(new Rect(36f, 38f, 200f, 12f), new Color(0.94f, 0.86f, 0.7f, 0.5f));
            GUI.Label(new Rect(244f, 42f, 90f, 22f), "灯油 " + Mathf.CeilToInt(oil) + "%", labelStyle);
            GUI.Label(new Rect(550f, 42f, 280f, 22f), "第 " + (levelIndex + 1) + " / " + levels.Length + " 关  ·  灯座 " + LitLampCount() + " / " + lamps.Count, labelStyle);
            float hintA = storyT > 0f ? 0f : hudHintT < 5f ? 1f : Mathf.Clamp01(1f - (hudHintT - 5f) / 2f);
            if (hintA > 0.01f)
            {
                var hst = new GUIStyle(labelStyle);
                hst.normal.textColor = new Color(0.83f, 0.77f, 0.66f, hintA);
                GUI.Label(new Rect(24f, 80f, 780f, 24f), "A / D 移动    SPACE 跳跃    F / Shift 举灯    P 暂停    R 重新开始", hst);
            }
            if (hintTimer > 0f) GUI.Label(new Rect(24f, 104f, 500f, 24f), "灯座已点燃：+32 灯油 · 存档点", labelStyle);
            else if (nearLamp) GUI.Label(new Rect(24f, 104f, 600f, 24f), "靠近并按住 F 0.55 秒，点亮灯座", labelStyle);
            if (shadowHintT > 0f) GUI.Label(new Rect(24f, 128f, 750f, 24f), "影子重复你走过的路。不要停下，也不要回头撞上它们。", labelStyle);
            else if (shadowHitT > 0f) GUI.Label(new Rect(24f, 128f, 600f, 24f), "影子正在消耗灯油——立即离开！", labelStyle);
            else if (pos.x < 900f) GUI.Label(new Rect(24f, 128f, 500f, 24f), "→ 点亮所有灯座，把火种送到灯塔", labelStyle);
            if (goalHintT > 0f)
            {
                string goalText = LitLampCount() < lamps.Count ? "灯塔没有回应：还有灯座未点亮" : "按住 F，把火种交给灯塔";
                GUI.Label(new Rect(24f, 154f, 650f, 24f), goalText, labelStyle);
            }

            if (Btn(new Rect(840f, 22f, 96f, 36f), "暂停", false)) TogglePause();
            DrawWorldHint(k, offX, offY);
            DrawLevelIntro();
        }

        if (flashA > 0.01f)
        {
            float a = flashA * flashA * 0.22f;
            Fill(new Rect(-400f, -400f, W + 800f, H + 800f), new Color(0.62f, 0.72f, 0.95f, a * 0.35f));
            Fill(new Rect(-400f, -400f, W + 800f, H + 800f), new Color(0.75f, 0.83f, 1f, a * 0.18f));
        }

        if (paused && !won && !deadOverlay)
        {
            Fill(new Rect(-400f, -400f, W + 800f, H + 800f), new Color(0.015f, 0.025f, 0.045f, 0.72f));
            Panel(new Rect(300f, 110f, 360f, 348f));
            StageLabel(134f, "暂停");
            GUI.Label(new Rect(0f, 154f, W, 44f), "已暂停", bigStyle);
            ThinLine(W / 2f, 208f, 150f, new Color(0.93f, 0.78f, 0.5f, 0.3f));
            CenteredLabel(222f, "火光停在半途，真实的时间仍在走");
            if (Btn(new Rect(W / 2f - 138f, 262f, 132f, 46f), "继续", true)) paused = false;
            if (Btn(new Rect(W / 2f + 6f, 262f, 132f, 46f), "重新开始", false)) ResetGame();
            if (Btn(new Rect(W / 2f - 138f, 320f, 132f, 40f), "主菜单", false)) GoMenu();
            if (Btn(new Rect(W / 2f + 6f, 320f, 132f, 40f), "退出游戏", false)) QuitGame();
            if (Btn(new Rect(W / 2f - 66f, 376f, 132f, 36f), fullscreen ? "窗口化" : "全屏", false)) ToggleFullscreen();
            GUI.Label(new Rect(0f, 424f, W, 22f), "也可以按 P 继续 · F11 全屏", smallStyle);
        }

        if (deadOverlay)
        {
            Fill(new Rect(-400f, -400f, W + 800f, H + 800f), new Color(0.02f, 0.012f, 0.016f, 0.88f));
            Panel(new Rect(285f, 118f, 390f, 306f), new Color(0.9f, 0.36f, 0.3f, 0.3f));
            StageLabel(142f, "终局");
            var red = new GUIStyle(bigStyle);
            red.normal.textColor = new Color(0.9f, 0.47f, 0.36f);
            GUI.Label(new Rect(0f, 162f, W, 44f), "灯灭了", red);
            ThinLine(W / 2f, 216f, 150f, new Color(0.9f, 0.47f, 0.36f, 0.3f));
            CenteredLabel(228f, "灯油耗尽，信使被夜吞下");
            CenteredLabel(254f, "只剩水里的影子还在找路");
            if (Btn(new Rect(W / 2f - 138f, 302f, 132f, 46f), "重来一关", true)) ResetGame();
            if (Btn(new Rect(W / 2f + 6f, 302f, 132f, 46f), "退出游戏", false)) QuitGame();
            GUI.Label(new Rect(0f, 362f, W, 22f), "也可以按 R 直接重来", smallStyle);
        }

        if (wonShown)
        {
            Fill(new Rect(-400f, -400f, W + 800f, H + 800f), new Color(0.014f, 0.028f, 0.052f, 0.84f));
            Panel(new Rect(272f, 86f, 416f, 390f));
            StageLabel(120f, "第 " + (levelIndex + 1) + " 关完成");
            GUI.Label(new Rect(0f, 140f, W, 44f), "火种已送达", bigStyle);
            CenteredLabel(188f, "灯塔亮了，黑暗退到海平面上");
            ThinLine(W / 2f, 226f, 190f, new Color(0.93f, 0.78f, 0.5f, 0.28f));
            Stat(244f, "用时", Mathf.RoundToInt(t) + " 秒");
            Stat(272f, "跌倒", deaths + " 次");
            Stat(300f, "剩余灯油", Mathf.RoundToInt(Mathf.Clamp(oil, 0f, 100f)) + " %");
            ThinLine(W / 2f, 334f, 190f, new Color(0.93f, 0.78f, 0.5f, 0.18f));
            bool lastLevel = levelIndex >= levels.Length - 1;
            if (Btn(new Rect(W / 2f - 138f, 352f, 132f, 46f), lastLevel ? "回到菜单" : "下一关", true))
            {
                if (lastLevel) ShowFinal(); else NextLevel();
            }
            if (Btn(new Rect(W / 2f + 6f, 352f, 132f, 46f), "再玩一次", false)) ResetGame();
            if (Btn(new Rect(W / 2f - 138f, 412f, 276f, 40f), "返回主菜单", false)) GoMenu();
        }

        if (finalShown)
        {
            Fill(new Rect(-400f, -400f, W + 800f, H + 800f), new Color(0.02f, 0.04f, 0.065f, 0.78f));
            Panel(new Rect(220f, 78f, 520f, 388f), new Color(0.95f, 0.8f, 0.5f, 0.5f));
            StageLabel(104f, "终章");
            GUI.Label(new Rect(0f, 132f, W, 48f), "黎明归港", bigStyle);
            ThinLine(W / 2f, 192f, 220f, new Color(0.93f, 0.78f, 0.5f, 0.35f));
            CenteredLabel(216f, "灯塔亮起，船影穿过晨雾。 ");
            CenteredLabel(248f, "你带来的不是太阳，而是回家的方向。");
            CenteredLabel(280f, "影子没有消失，但不再阻挡归路。");
            Stat(326f, "完成关卡", "3 / 3");
            if (Btn(new Rect(W / 2f - 138f, 378f, 132f, 46f), "回到菜单", true)) GoMenu();
            if (Btn(new Rect(W / 2f + 6f, 378f, 132f, 46f), "再玩终章", false)) StartGame(PLAYABLE_LEVELS - 1);
        }

        if (hitFlash > 0f)
        {            var c = new Color(0.78f, 0.1f, 0.1f, 0.42f * hitFlash);
            Fill(new Rect(0f, 0f, 24f, H), c);
            Fill(new Rect(W - 24f, 0f, 24f, H), c);
        }
    }

    string LevelName()
    {
        if (levelIndex == 1) return "倒影巷";
        if (levelIndex == 2) return "归航";
        return "第一盏灯";
    }

    string LevelStory()
    {
        if (levelIndex == 1) return "影子是你犹豫时留下的自己。继续前进，不要停在它们的路上。";
        if (levelIndex == 2) return "风暴正在逼近。让灯塔重新亮起，带夜港的人们回家。";
        return "夜港的船仍在外面。点亮灯座，把最后的火种送往旧灯塔。";
    }

    void DrawLevelIntro()
    {
        if (storyT <= 0f) return;
        Panel(new Rect(180f, 102f, 600f, 116f));
        StageLabel(116f, "第 " + (levelIndex + 1) + " 关");
        var title = new GUIStyle(bigStyle);
        title.fontSize = 25;
        GUI.Label(new Rect(0f, 136f, W, 36f), LevelName(), title);
        CenteredLabel(180f, LevelStory());
    }

    void DrawWorldHint(float scale, float offX, float offY)
    {
        if (nearLampRef == null || nearLampRef.lit || storyT > 0f) return;
        Vector3 screen = cam.WorldToScreenPoint(new Vector3(nearLampRef.x, nearLampRef.y + 205f, 0f));
        float x = (screen.x - offX) / scale;
        float y = (Screen.height - screen.y - offY) / scale;
        var box = new Rect(x - 58f, y - 18f, 116f, 40f);
        Fill(box, new Color(0.025f, 0.04f, 0.065f, 0.9f));
        Out(box, new Color(0.95f, 0.8f, 0.5f, 0.7f));
        var st = new GUIStyle(labelStyle);
        st.alignment = TextAnchor.MiddleCenter;
        st.normal.textColor = new Color(0.95f, 0.83f, 0.57f);
        GUI.Label(box, nearLampRef.charge > 0f ? "点灯 " + Mathf.RoundToInt(nearLampRef.charge / LAMP_CHARGE_TIME * 100f) + "%" : "按住 F", st);
    }

    void DrawSplash()
    {
        float fadeIn = Mathf.Clamp01(splashT / 0.8f);
        float fadeOut = splashT > 3.9f ? Mathf.Clamp01((4.5f - splashT) / 0.5f) : 1f;
        float a = fadeIn * fadeOut;

        Fill(new Rect(-400f, -400f, W + 800f, H + 800f), new Color(0.012f, 0.02f, 0.035f, 1f));

        var t1 = new GUIStyle(hugeStyle);
        t1.normal.textColor = new Color(0.95f, 0.83f, 0.57f, a);
        var t2 = new GUIStyle(subStyle);
        t2.normal.textColor = new Color(0.8f, 0.76f, 0.68f, a * 0.85f);
        var t3 = new GUIStyle(smallStyle);
        t3.fontSize = 15;
        t3.normal.textColor = new Color(0.72f, 0.7f, 0.64f, a * 0.55f);

        GUI.Label(new Rect(0f, 168f, W, 112f), "灯使", t1);
        ThinLine(W / 2f, 286f, 220f, new Color(0.93f, 0.78f, 0.5f, 0.35f * a));
        GUI.Label(new Rect(0f, 298f, W, 24f), "THE LANTERN BEARER", t2);
        GUI.Label(new Rect(0f, 476f, W, 24f), "按 任 意 键 继 续", t3);
    }

    void DrawMenuAmbience()
    {
        float time = Time.realtimeSinceStartup;
        const float fireLift = 60f; // Основание костра на верхних досках, а не на торце причала.
        if (menuSittingFrames != null && menuSittingFrames.Length > 0)
        {
            // Четыре кадра исходной сидящей позы: движутся голова/плечи, ноги закреплены.
            int frame = Mathf.FloorToInt(time * 5f) % menuSittingFrames.Length;
            GUI.DrawTexture(new Rect(590f, 267f, 230f, 230f), menuSittingFrames[frame], ScaleMode.StretchToFill, true);
        }
        if (glowSprite != null)
        {
            var old = GUI.color;
            float firePulse = 1f + Mathf.Sin(time * 9f) * 0.06f + Mathf.Sin(time * 17f) * 0.035f;
            GUI.color = new Color(1f, 0.52f, 0.18f, 0.16f * firePulse);
            GUI.DrawTexture(new Rect(568f - 110f * firePulse, 438f - fireLift - 88f * firePulse,
                220f * firePulse, 176f * firePulse), glowSprite.texture);
            GUI.color = new Color(1f, 0.73f, 0.32f, 0.07f + Mathf.Sin(time * 1.7f) * 0.018f);
            GUI.DrawTexture(new Rect(574f, 60f, 164f, 164f), glowSprite.texture);
            GUI.color = old;
        }

        // Исходные поленья отдельно от пламени: огонь горит на дровах, а не на досках причала.
        if (menuFireLogs != null)
            GUI.DrawTexture(new Rect(511.25f, 378.4f - fireLift, 112.45f, 132.95f), menuFireLogs, ScaleMode.StretchToFill, true);

        // Покадровое пламя: контуры языков меняются независимо от пульсации света.
        if (menuFlameFrames != null && menuFlameFrames.Length > 0)
        {
            int frame = Mathf.FloorToInt(time * 15f) % menuFlameFrames.Length;
            if (menuFlameFrames[frame] != null)
            {
                var old = GUI.color;
                GUI.color = Color.white;
                GUI.DrawTexture(new Rect(511.25f, 378.4f - fireLift, 112.45f, 132.95f), menuFlameFrames[frame], ScaleMode.StretchToFill);
                GUI.color = old;
            }
        }

        // Медленный дождь поверх статичной иллюстрации.
        for (int i = 0; i < 42; i++)
        {
            float x = Mathf.Repeat(i * 197.3f + time * 22f, W + 80f) - 40f;
            float y = Mathf.Repeat(i * 83.7f + time * (170f + i % 5 * 13f), H + 40f) - 20f;
            Fill(new Rect(x, y, 1f, 9f + i % 4 * 2f), new Color(0.56f, 0.68f, 0.78f, 0.075f));
        }

        // Искры поднимаются именно над костром и исчезают, не перелетая через интерфейс.
        for (int i = 0; i < 15; i++)
        {
            float age = Mathf.Repeat(time * 0.28f + i * 0.173f, 1f);
            float x = 558f + Mathf.Sin(i * 12.3f + age * 5f) * (10f + age * 34f);
            float y = 456f - fireLift - age * 152f;
            float size = 2f + (i % 3);
            Fill(new Rect(x, y, size, size), new Color(1f, 0.48f + age * 0.25f, 0.16f, (1f - age) * 0.72f));
        }
    }

    void DrawMenu()
    {
        if (menuCampfire != null)
        {
            GUI.DrawTexture(new Rect(0f, 0f, W, H), menuCampfire, ScaleMode.ScaleAndCrop);
            if (menuDock != null) GUI.DrawTexture(new Rect(0f, 0f, W, H), menuDock, ScaleMode.ScaleAndCrop, true);
            DrawMenuAmbience();
        }
        else
            Fill(new Rect(-400f, -400f, W + 800f, H + 800f), new Color(0.014f, 0.024f, 0.042f, 1f));
        // Лёгкое затемнение только под панелью: иллюстрация с героем остаётся видимой.
        Fill(new Rect(0f, 0f, 500f, H), new Color(0.006f, 0.012f, 0.022f, 0.28f));

        var t1 = new GUIStyle(hugeStyle);
        t1.fontSize = 62;
        t1.alignment = TextAnchor.MiddleLeft;
        GUI.Label(new Rect(76f, 48f, 390f, 84f), "灯使", t1);
        var tSub = new GUIStyle(labelStyle);
        tSub.alignment = TextAnchor.MiddleLeft;
        tSub.fontSize = 18;
        tSub.normal.textColor = new Color(0.88f, 0.84f, 0.76f);
        GUI.Label(new Rect(80f, 142f, 360f, 24f), "夜港的第一盏灯", tSub);
        ThinLine(258f, 190f, 316f, new Color(0.93f, 0.78f, 0.5f, 0.34f));

        if (Btn(new Rect(96f, 204f, 300f, 48f), unlocked > 1 ? "继续游戏" : "开始游戏", true)) StartGame();
        if (Btn(new Rect(96f, 268f, 300f, 44f), "选择关卡", false)) { showLevelSelect = true; showHelp = false; showCustomization = false; }
        if (Btn(new Rect(96f, 328f, 300f, 44f), "角色外观", false)) { showCustomization = true; showHelp = false; showLevelSelect = false; }
        if (Btn(new Rect(96f, 388f, 144f, 40f), "操作说明", false)) { showHelp = !showHelp; showLevelSelect = false; showCustomization = false; }
        if (Btn(new Rect(252f, 388f, 144f, 40f), fullscreen ? "窗口化" : "全屏", false)) ToggleFullscreen();

        var cr = new GUIStyle(smallStyle);
        cr.alignment = TextAnchor.MiddleLeft;
        cr.fontSize = 15;
        GUI.Label(new Rect(80f, 454f, 430f, 24f), "按 Enter 或空格开始 · F11 切换全屏", cr);

        if (showHelp)
        {
            Fill(new Rect(-400f, -400f, W + 800f, H + 800f), new Color(0.01f, 0.018f, 0.03f, 0.92f));
            Panel(new Rect(280f, 108f, 400f, 322f));
            GUI.Label(new Rect(0f, 126f, W, 34f), "操作", bigStyle);
            ThinLine(W / 2f, 172f, 120f, new Color(0.93f, 0.78f, 0.5f, 0.26f));
            HelpRow(188f, "A / D", "左右移动");
            HelpRow(214f, "SPACE", "跳跃（短按即为完整跳跃）");
            HelpRow(240f, "F / SHIFT", "举灯；靠近灯座时按住以点亮");
            HelpRow(266f, "P", "暂停");
            HelpRow(290f, "R", "重新开始");
            CenteredLabel(322f, "点亮全部灯座，最后在灯塔前按住 F 交付火种");
            if (Btn(new Rect(W / 2f - 80f, 366f, 160f, 42f), "关闭", true)) showHelp = false;
        }

        if (showLevelSelect)
        {
            Fill(new Rect(-400f, -400f, W + 800f, H + 800f), new Color(0.01f, 0.018f, 0.03f, 0.88f));
            Panel(new Rect(280f, 94f, 400f, 362f));
            GUI.Label(new Rect(0f, 116f, W, 38f), "选择关卡", bigStyle);
            ThinLine(W / 2f, 164f, 120f, new Color(0.93f, 0.78f, 0.5f, 0.26f));
            string[] names = { "第一盏灯", "倒影巷", "归航" };
            var lockStyle = new GUIStyle(labelStyle);
            lockStyle.alignment = TextAnchor.MiddleCenter;
            lockStyle.fontSize = 16;
            lockStyle.normal.textColor = new Color(0.5f, 0.53f, 0.6f, 0.9f);
            for (int i = 0; i < PLAYABLE_LEVELS; i++)
            {
                Rect r = new Rect(340f, 182f + i * 56f, 280f, 44f);
                if (i < unlocked)
                {
                    if (Btn(r, (i + 1) + "  ·  " + names[i], i == unlocked - 1)) StartGame(i);
                }
                else
                {
                    Fill(r, new Color(0.04f, 0.06f, 0.09f, 0.9f));
                    Out(r, new Color(0.2f, 0.23f, 0.28f, 0.5f));
                    GUI.Label(r, (i + 1) + "  ·  锁定", lockStyle);
                }
            }
            if (Btn(new Rect(W / 2f - 80f, 382f, 160f, 42f), "返回", true)) showLevelSelect = false;
        }

        if (showCustomization)
        {
            Fill(new Rect(-400f, -400f, W + 800f, H + 800f), new Color(0.01f, 0.018f, 0.03f, 0.88f));
            Panel(new Rect(280f, 86f, 400f, 382f));
            GUI.Label(new Rect(0f, 106f, W, 38f), "角色外观", bigStyle);
            ThinLine(W / 2f, 154f, 120f, new Color(0.93f, 0.78f, 0.5f, 0.26f));
            GUI.DrawTexture(new Rect(418f, 160f, 124f, 150f), idleFrames[0].texture, ScaleMode.ScaleToFit, true);
            string[] coatNames = { "港口黄", "风暴蓝", "余烬红", "苔原绿" };
            for (int i = 0; i < coatNames.Length; i++)
            {
                if (Btn(new Rect(340f + i * 72f, 322f, 64f, 58f), coatNames[i], coatChoice == i)) ChooseCoat(i);
            }
            if (Btn(new Rect(W / 2f - 80f, 404f, 160f, 42f), "保存并返回", true)) showCustomization = false;
        }
    }

    void ChooseCoat(int choice)
    {
        coatChoice = Mathf.Clamp(choice, 0, coatPrefixes.Length - 1);
        PlayerPrefs.SetInt("LB_Coat", coatChoice);
        PlayerPrefs.Save();
        runFrames = LoadFrames(coatPrefixes[coatChoice] + "run", 8);
        jumpFrames = LoadFrames(coatPrefixes[coatChoice] + "jump", 6);
        idleFrames = LoadFrames(coatPrefixes[coatChoice] + "idle", 4);
        if (playerSR != null) playerSR.sprite = idleFrames[0];
    }

    void HelpRow(float y, string key, string text)
    {
        var k = new GUIStyle(labelStyle);
        k.alignment = TextAnchor.MiddleRight;
        k.normal.textColor = new Color(0.95f, 0.83f, 0.57f);
        GUI.Label(new Rect(0f, y, W / 2f - 14f, 22f), key, k);

        var v = new GUIStyle(labelStyle);
        v.alignment = TextAnchor.MiddleLeft;
        v.normal.textColor = new Color(0.93f, 0.9f, 0.83f, 1f);
        GUI.Label(new Rect(W / 2f + 14f, y, W / 2f, 22f), text, v);
    }

    bool Btn(Rect r, string text, bool hot)
    {
        bool hover = r.Contains(Event.current.mousePosition);
        Fill(r, hot
            ? (hover ? new Color(1f, 0.84f, 0.54f, 1f) : new Color(0.94f, 0.75f, 0.44f, 0.95f))
            : (hover ? new Color(0.1f, 0.15f, 0.21f, 0.98f) : new Color(0.055f, 0.086f, 0.133f, 0.92f)));
        Out(r, hot ? new Color(1f, 0.93f, 0.81f, 0.95f) : new Color(0.94f, 0.86f, 0.7f, hover ? 0.9f : 0.45f));
        var st = new GUIStyle(labelStyle);
        st.alignment = TextAnchor.MiddleCenter;
        st.fontSize = 18;
        st.normal.textColor = hot ? new Color(0.09f, 0.13f, 0.19f) : new Color(0.89f, 0.85f, 0.75f);
        GUI.Label(r, text, st);
        return GUI.Button(r, GUIContent.none, GUIStyle.none);
    }

    void CenteredLabel(float y, string text)
    {
        var st = new GUIStyle(labelStyle);
        st.alignment = TextAnchor.MiddleCenter;
        st.fontSize = 17;
        GUI.Label(new Rect(0f, y, W, 26f), text, st);
    }

    void Fill(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, white);
        GUI.color = old;
    }

    void Out(Rect r, Color c)
    {
        Fill(new Rect(r.x, r.y, r.width, 1f), c);
        Fill(new Rect(r.x, r.yMax - 1f, r.width, 1f), c);
        Fill(new Rect(r.x, r.y, 1f, r.height), c);
        Fill(new Rect(r.xMax - 1f, r.y, 1f, r.height), c);
    }

    void Panel(Rect r)
    {
        Panel(r, new Color(0.93f, 0.78f, 0.5f, 0.34f));
    }

    void Panel(Rect r, Color border)
    {
        Fill(new Rect(r.x + 8f, r.y + 10f, r.width, r.height), new Color(0f, 0f, 0f, 0.42f));
        Fill(r, new Color(0.035f, 0.055f, 0.082f, 0.96f));
        Out(r, border);
        Fill(new Rect(r.x, r.y, r.width, 2f), border);
    }

    void ThinLine(float cx, float y, float w, Color c)
    {
        Fill(new Rect(cx - w * 0.5f, y, w, 1f), c);
    }

    void StageLabel(float y, string text)
    {
        var st = new GUIStyle(labelStyle);
        st.alignment = TextAnchor.MiddleCenter;
        st.fontSize = 12;
        st.normal.textColor = new Color(0.93f, 0.78f, 0.5f, 0.62f);
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < text.Length; i++)
        {
            sb.Append(text[i]);
            if (i < text.Length - 1) sb.Append("  ");
        }
        GUI.Label(new Rect(0f, y, W, 20f), sb.ToString(), st);
    }

    void Stat(float y, string name, string val)
    {
        var l = new GUIStyle(labelStyle);
        l.alignment = TextAnchor.MiddleRight;
        l.fontSize = 16;
        l.normal.textColor = new Color(0.78f, 0.75f, 0.68f);
        GUI.Label(new Rect(0f, y, W / 2f - 16f, 24f), name, l);

        var r = new GUIStyle(labelStyle);
        r.alignment = TextAnchor.MiddleLeft;
        r.fontSize = 16;
        r.normal.textColor = new Color(0.95f, 0.83f, 0.57f);
        GUI.Label(new Rect(W / 2f + 16f, y, W / 2f, 24f), val, r);
    }

    void GoMenu()
    {
        paused = false;
        showHelp = false;
        showLevelSelect = false;
        showCustomization = false;
        levelIndex = 0;
        LoadLevelData(0);
        BuildPlatforms();
        BuildProps();
        ResetGame();
        storyT = 0f;
        uiPhase = 1;
    }

    void ToggleFullscreen()
    {
        fullscreen = !fullscreen;
        Screen.fullScreen = fullscreen;
        if (fullscreen) Screen.SetResolution(1920, 1080, true);
    }

    void QuitGame()
    {
        paused = true;
        Application.Quit();
    }
}
