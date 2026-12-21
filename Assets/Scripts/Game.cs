using System.Collections.Generic;
using UnityEngine;

public class Game : MonoBehaviour
{
    const float W = 960f, H = 540f, WORLD = 4400f, WATER_Y = 470f;
    const float GRAV = 0.85f, JUMP_V = 14.6f, SPEED = 4.4f;
    const float ART = 0.68f;
    const float VIEW = 0.8f;   // масштаб геймплея: зум на 20% меньше
    const int BG_VARIANT = 0;  // 0 = док-фото на весь уровень, 1 = силуэты города
    const float GOAL_X = 4180f;

    struct Plat { public float x, y, w; }

    class Lamp
    {
        public float x, y;
        public bool lit;
        public SpriteRenderer sr;
        public SpriteRenderer glow;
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
    Sprite dockSprite, waterSprite, lampSprite, lighthouseSprite, glowSprite;
    SpriteRenderer[] claws = new SpriteRenderer[3];
    float biteTimer, clawTimer;

    Camera cam;
    GameObject player, shadowA, shadowB, nightQuad;
    Transform platsRoot, propsRoot;
    SpriteRenderer playerSR, shadowASR, shadowBSR;
    Material nightMat;

    readonly List<Vector3> trail = new List<Vector3>();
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
    int dying;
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
    bool jumpHeld;
    bool wasAirborne;
    SpriteRenderer lhGlow;

    Font uiFont;
    Texture2D white;
    Sprite square;
    GUIStyle labelStyle, bigStyle, btnStyle, hotBtnStyle, smallStyle, hugeStyle, subStyle;

    int uiPhase;          // 0 = заставка, 1 = главное меню, 2 = игра
    float splashT;
    bool showHelp;

    string shotPath;
    float shotWarm, shotX = -1f;
    string shotShow;
    bool shotDone;
    float shotClock;

    void Awake()
    {
        Application.targetFrameRate = 60;
        QualitySettings.vSyncCount = 0;

        var args = System.Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (args[i] == "-shot") shotPath = args[i + 1];
            if (args[i] == "-warm") float.TryParse(args[i + 1], out shotWarm);
            if (args[i] == "-atx") float.TryParse(args[i + 1], out shotX);
            if (args[i] == "-show") shotShow = args[i + 1];
        }

        white = new Texture2D(1, 1);
        white.SetPixel(0, 0, Color.white);
        white.Apply();
        square = Sprite.Create(white, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        runFrames = LoadFrames("run", 8);
        jumpFrames = LoadFrames("jump", 6);
        idleFrames = LoadFrames("idle", 4);
        dockSprite = Resources.Load<Sprite>("dock");
        waterSprite = Resources.Load<Sprite>("water");
        lampSprite = Resources.Load<Sprite>("lamp");
        lighthouseSprite = Resources.Load<Sprite>("lighthouse");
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
        BuildEdgeFade();
        BuildPlatforms();
        BuildProps();
        BuildClaws();
        BuildFx();
        BuildPlayer();
        BuildNight();
        BuildBits();

        ResetGame();

        uiPhase = shotPath != null ? 2 : 0;
        if (shotShow == "splash") { uiPhase = 0; splashT = 1.2f; }
        else if (shotShow == "menu") uiPhase = 1;
        else if (shotShow == "help") { uiPhase = 1; showHelp = true; }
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
            for (int x = 0; x < 2; x++) gtex.SetPixel(x, y, new Color(0.01f, 0.018f, 0.033f, a * 0.92f));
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
            // вариант A: один фото-док растянут на весь уровень
            if (dockSprite != null)
            {
                var go = new GameObject("bgDock");
                go.transform.SetParent(root, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = dockSprite;
                sr.sortingOrder = -100;
                sr.color = new Color(1.55f, 1.55f, 1.62f, 1f);
                float sx = WORLD / dockSprite.texture.width;
                float sy = (H / VIEW) / dockSprite.texture.height;
                go.transform.localScale = new Vector3(sx, sy, 1f);
                go.transform.position = new Vector3(WORLD / 2f, 120f, 2f);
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
                float ph = 70f + (i % 2) * 26f;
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
                if (y >= h - 3) c = new Color(0.40f, 0.33f, 0.25f);
                else if (y >= h - 5) c = new Color(0.28f, 0.22f, 0.17f);
                else if (y <= 2) c = new Color(0.09f, 0.07f, 0.065f);
                else c = new Color(0.215f, 0.165f, 0.125f);
                float grain = 0.86f + 0.14f * Mathf.PerlinNoise(x * 0.4f, y * 0.9f + 7f);
                c *= shade * grain;
                if (gap && y > 2) c *= 0.45f;
                if (y > 2 && y < 6 && (x % 54) > 26 && (x % 54) < 29) c *= 0.7f;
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
            sr.sprite = lighthouseSprite;
            sr.sortingOrder = -20;
            lh.transform.position = new Vector3(4246f, H - 300f, 1.4f);

            var beam = new GameObject("lhglow");
            beam.transform.SetParent(lh.transform, false);
            var bsr = beam.AddComponent<SpriteRenderer>();
            bsr.sprite = glowSprite;
            bsr.sortingOrder = 3;
            bsr.color = new Color(1f, 0.74f, 0.42f, 0.18f);
            beam.transform.localPosition = new Vector3(0f, 300f, 0f);
            beam.transform.localScale = new Vector3(1.6f, 1.6f, 1f);
            lhGlow = bsr;
        }

        for (int i = 0; i < lamps.Count; i++)
        {
            var go = new GameObject("lamp" + i);
            go.transform.SetParent(propsRoot, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = lampSprite;
            sr.sortingOrder = 16;
            sr.color = new Color(0.34f, 0.39f, 0.47f, 0.95f);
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
        shadowASR.sprite = idleFrames[0];
        shadowASR.color = new Color(0.02f, 0.03f, 0.06f, 0.92f);
        shadowASR.sortingOrder = 10;

        shadowB = new GameObject("shadowB");
        shadowB.SetActive(false);
        shadowBSR = shadowB.AddComponent<SpriteRenderer>();
        shadowBSR.sprite = idleFrames[0];
        shadowBSR.color = new Color(0.03f, 0.04f, 0.08f, 0.75f);
        shadowBSR.sortingOrder = 8;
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

    const int PLAYABLE_LEVELS = 3;   // остальные 7 — заглушки «в разработке»

    LevelDef[] BuildLevels()
    {
        var arr = new LevelDef[PLAYABLE_LEVELS];
        arr[0] = OriginalLevel();
        for (int i = 1; i < PLAYABLE_LEVELS; i++) arr[i] = GenLevel(i);
        return arr;
    }

    LevelDef OriginalLevel()
    {
        var def = new LevelDef();
        def.plats.Add(new Plat { x = 0f,    y = 430f, w = 620f });
        def.plats.Add(new Plat { x = 690f,  y = 420f, w = 530f });
        def.plats.Add(new Plat { x = 1290f, y = 430f, w = 520f });
        def.plats.Add(new Plat { x = 1880f, y = 390f, w = 280f });
        def.plats.Add(new Plat { x = 2230f, y = 340f, w = 270f });
        def.plats.Add(new Plat { x = 2570f, y = 300f, w = 300f });
        def.plats.Add(new Plat { x = 2940f, y = 330f, w = 280f });
        def.plats.Add(new Plat { x = 3290f, y = 300f, w = 260f });
        def.plats.Add(new Plat { x = 3620f, y = 300f, w = 780f });
        def.lamps.Add(new Lamp { x = 980f,  y = 420f });
        def.lamps.Add(new Lamp { x = 2080f, y = 390f });
        def.lamps.Add(new Lamp { x = 3300f, y = 300f });
        return def;
    }

    LevelDef GenLevel(int idx)
    {
        var def = new LevelDef();
        var rnd = new System.Random(2000 + idx);
        float d = idx / 9f;
        def.plats.Add(new Plat { x = 0f, y = 430f, w = 620f });
        int n = 8;
        float firstX = 780f, lastX = 3450f;
        for (int k = 1; k <= n; k++)
        {
            float cx = firstX + (lastX - firstX) * (k - 1) / (n - 1);
            float dw = 260f - d * 20f + rnd.Next(-10, 11);
            dw = Mathf.Clamp(dw, 230f, 280f);
            float y = 300f + rnd.Next(0, 36);
            if (k == 1) y = 400f + rnd.Next(0, 30);
            def.plats.Add(new Plat { x = cx - dw / 2f, y = y, w = dw });
            if (k == 2 || k == 5) def.lamps.Add(new Lamp { x = cx, y = y });
        }
        def.plats.Add(new Plat { x = 3620f, y = 300f, w = 780f });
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
        dying = 0;
        dyingType = "";
        deaths = 0;
        hintTimer = 0f;
        shake = 0f;
        hitFlash = 0f;
        camX = 0f;
        hudHintT = 0f;
        winAnimT = 0f;
        wonShown = false;
        shadowWasActive = false;
        coyoteT = jumpBufferT = 0f;
        jumpHeld = false;
        wasAirborne = false;
        checkpoint = new Vector2(230f, H - 430f);
        trail.Clear();
        foreach (var l in lamps)
        {
            l.lit = false;
            if (l.sr != null) l.sr.color = new Color(0.34f, 0.39f, 0.47f, 0.95f);
            if (l.glow != null) l.glow.color = new Color(1f, 0.76f, 0.45f, 0f);
        }
        biteTimer = 0f;
        clawTimer = 0f;
        nearLamp = false;
        for (int i = 0; i < 2; i++)
        {
            shPos[i] = new Vector2(pos.x + (i == 0 ? 150f : -170f), pos.y);
            shVel[i] = Vector2.zero;
            shState[i] = 0;
            shT[i] = 0f;
        }
        for (int i = 0; i < claws.Length; i++) if (claws[i] != null) claws[i].gameObject.SetActive(false);
        for (int i = 0; i < bits.Count; i++) bits[i].gameObject.SetActive(false);
        ApplyCamera();

        if (shotX >= 0f)
        {
            pos.x = shotX;
            for (int i = 0; i < plats.Count; i++)
            {
                var p = plats[i];
                if (pos.x >= p.x && pos.x <= p.x + p.w) { pos.y = p.y; onGround = true; break; }
            }
        }
        if (shotWarm > 0f)
        {
            for (int i = 0; i < (int)shotWarm; i++) Step(1f / 60f);
            Animate(0f);
            ApplyCamera();
            UpdateNight();
        }

        if (shotShow == "pause") paused = true;
        else if (shotShow == "win") { won = true; wonShown = true; t = 96f; deaths = 2; oil = 64f; }
        else if (shotShow == "dead") { deadOverlay = true; }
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
            jumpHeld = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow);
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
            shotClock += Time.unscaledDeltaTime;
            if (!shotDone && shotClock > 1.2f)
            {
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
        StartGame(0);
    }

    void StartGame(int idx)
    {
        LoadLevel(idx);
        showHelp = false;
        uiPhase = 2;
    }

    void NextLevel()
    {
        if (levelIndex < levels.Length - 1) LoadLevel(levelIndex + 1);
        else GoMenu();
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

        bool left = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow);
        bool right = Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow);
        raised = Input.GetKey(KeyCode.F) || Input.GetKey(KeyCode.LeftShift);

        if (right && !left) { face = 1; pos.x += SPEED * dt * 60f; runTimer += dt * 11f; }
        else if (left && !right) { face = -1; pos.x -= SPEED * dt * 60f; runTimer += dt * 11f; }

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
        if (!jumpHeld && vel.y > 0f) vel.y *= 0.55f;

        bool wasAir = !onGround;
        float fallSpeed = 0f;
        float prevY = pos.y;
        vel.y -= GRAV * dt * 60f;
        pos.y += vel.y * dt * 60f;

        bool landed = false;
        if (vel.y <= 0f)
        {
            for (int i = 0; i < plats.Count; i++)
            {
                var p = plats[i];
                if (pos.x + 16f < p.x || pos.x - 16f > p.x + p.w) continue;
                if (prevY >= p.y - 1f && pos.y <= p.y)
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
            if (fallSpeed > 14f) shake = Mathf.Max(shake, 4f);
        }
        bool stillOnPlat = false;
        if (onGround)
        {
            for (int i = 0; i < plats.Count; i++)
            {
                var p = plats[i];
                if (pos.x + 16f >= p.x && pos.x - 16f <= p.x + p.w && Mathf.Abs(pos.y - p.y) < 2f)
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

        oil -= (raised ? 4.6f : 1.1f) * dt;

        nearLamp = false;
        for (int i = 0; i < lamps.Count; i++)
        {
            var l = lamps[i];
            if (l.lit) continue;
            bool here = Mathf.Abs(pos.x - l.x) < 54f && Mathf.Abs(pos.y - l.y) < 100f;
            if (here) nearLamp = true;
            if (here && raised)
            {
                l.lit = true;
                checkpoint = new Vector2(l.x, l.y);
                oil = Mathf.Min(100f, oil + 38f);
                hintTimer = 3.5f;
                if (l.sr != null) l.sr.color = Color.white;
                if (l.glow != null) l.glow.color = new Color(1f, 0.76f, 0.45f, 0.8f);
            }
        }

        trail.Add(new Vector3(pos.x, pos.y, face));
        if (trail.Count > 400) trail.RemoveAt(0);

        // затухание частиц пыли после приземления
        for (int i = 0; i < bits.Count; i++)
        {
            var b = bits[i];
            if (!b.gameObject.activeSelf) continue;
            var sr = b.GetComponent<SpriteRenderer>();
            var c = sr.color;
            c.a *= 0.95f;
            sr.color = c;
            b.position += bitVel[i] * dt * 60f;
            var v = bitVel[i]; v.y -= 0.05f; bitVel[i] = v;
            if (c.a < 0.05f) b.gameObject.SetActive(false);
        }

        UpdateShadows(dt);

        if (hintTimer > 0f) hintTimer -= dt;
        if (shake > 0.3f) shake *= 0.92f;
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
            won = true;
            winAnimT = 0f;
        }
    }

    void LandDust(float fallSpeed)
    {
        int n = Mathf.Clamp(Mathf.RoundToInt(fallSpeed / 3f), 3, 8);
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
        // изначальная механика: тени — призраки трейла, повторяют прошлые позиции курьера
        int[] delays = { 95, 165 };
        bool shadowActive = pos.x > 900f && !won;
        shadowWasActive = shadowActive;
        for (int i = 0; i < 2; i++)
        {
            var go = i == 0 ? shadowA : shadowB;
            var sr = i == 0 ? shadowASR : shadowBSR;
            go.SetActive(false);
            if (!shadowActive) continue;

            int idx = trail.Count - delays[i];
            if (idx < 0) continue;
            var t = trail[idx];
            shPos[i] = new Vector2(t.x, t.y);
            go.SetActive(true);

            bool near = Mathf.Abs(pos.x - t.x) < 60f && Mathf.Abs(pos.y - t.y) < 74f;
            if (near)
            {
                oil -= 0.45f * dt * 60f;
                shadowFrame++;
                if (shadowFrame % 40 == 0) Bite(i);
            }

            float sc = t.z < 0f ? -1f : 1f;
            go.transform.position = new Vector3(shPos[i].x, shPos[i].y - 34f, 0.5f);
            go.transform.localScale = new Vector3(ART * sc, ART, 1f);

            Sprite s;
            if (!onGround) s = jumpFrames[Mathf.Clamp(vel.y > 6f ? 0 : vel.y > 1f ? 1 : vel.y > -1.5f ? 2 : vel.y > -6f ? 3 : 4, 0, jumpFrames.Length - 1)];
            else
            {
                bool moving = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow);
                s = moving ? runFrames[Mathf.Abs(Mathf.FloorToInt(runTimer)) % runFrames.Length]
                           : idleFrames[Mathf.FloorToInt(animTimer * 5f) % idleFrames.Length];
            }
            sr.sprite = s;
            sr.flipX = sc < 0f;
            sr.color = i == 0 ? new Color(0.02f, 0.03f, 0.06f, 0.96f) : new Color(0.03f, 0.04f, 0.08f, 0.82f);
        }
    }

    void Bite(int i)
    {
        oil -= 6f;
        TriggerClaws(shPos[i]);
        shake = Mathf.Max(shake, 7f);
        hitFlash = Mathf.Max(hitFlash, 0.6f);
    }

    void TriggerClaws(Vector2 at)
    {
        clawTimer = 9f;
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
            clawTimer -= dt * 60f;
            float a = Mathf.Clamp01(clawTimer / 9f) * 0.9f;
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
            int idx = vel.y > 6f ? 0 : vel.y > 1f ? 1 : vel.y > -1.5f ? 2 : vel.y > -6f ? 3 : vel.y > -10f ? 4 : 5;
            s = jumpFrames[Mathf.Clamp(idx, 0, jumpFrames.Length - 1)];
        }
        else if (dying > 0)
        {
            s = playerSR.sprite;
        }
        else
        {
            bool moving = Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.LeftArrow) || Input.GetKey(KeyCode.RightArrow);
            if (moving) s = runFrames[Mathf.Abs(Mathf.FloorToInt(runTimer)) % runFrames.Length];
            else s = idleFrames[Mathf.FloorToInt(animTimer * 5f) % idleFrames.Length];
        }

        playerSR.sprite = s;
        playerSR.enabled = dying == 0;
        playerSR.flipX = false;
        player.transform.position = new Vector3(pos.x, pos.y, 0f);
        player.transform.localScale = new Vector3(ART * face, ART, 1f);
        shadowASR.flipX = face < 0;
        shadowBSR.flipX = face < 0;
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
        var lv = new Vector4[8];
        int n = 0;
        float r = (raised ? 320f : 185f);
        if (dying > 0) r = Mathf.Max(46f, r * Mathf.Max(0f, 1f - dying / 60f));
        lv[n++] = new Vector4((pos.x - camX) / visW, (pos.y + 46f) / H, r / H, 0f);
        for (int i = 0; i < lamps.Count && n < 8; i++)
        {
            if (!lamps[i].lit) continue;
            float lx = lamps[i].x - camX;
            if (lx < -200f || lx > visW + 200f) continue;
            lv[n++] = new Vector4(lx / visW, (lamps[i].y + 98f) / H, 140f / H, 0f);
        }
        float lhx = 4246f - camX;
        if (lhx > -320f && lhx < visW + 320f && n < 8)
        {
            lv[n++] = new Vector4(lhx / visW, 260f / H, 240f / H, 0f);
        }
        nightMat.SetVectorArray("_Lights", lv);
        nightMat.SetFloat("_LightCount", n);
        nightMat.SetFloat("_Aspect", visW / H);
    }

    // ───────────────────────── смерть

    void StartDeath(string type)
    {
        dying = 1;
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
        dying++;
        for (int i = 0; i < bits.Count; i++)
        {
            var b = bits[i];
            if (!b.gameObject.activeSelf) continue;
            var v = bitVel[i];
            v.y += dyingType == "oil" ? 0.05f : -0.12f;
            b.position += v * dt * 60f;
            var sr = b.GetComponent<SpriteRenderer>();
            var c = sr.color;
            c.a *= 0.975f;
            sr.color = c;
            if (c.a < 0.03f) b.gameObject.SetActive(false);
        }
        shake = Mathf.Max(shake * 0.94f, 0f);
        hitFlash = Mathf.Max(0f, hitFlash - dt * 1.6f);

        if (dyingType == "water")
        {
            if (dying > 50)
            {
                pos = checkpoint;
                vel = Vector2.zero;
                oil = Mathf.Max(12f, oil - 10f);
                trail.Clear();
                deaths++;
                dying = 0;
                dyingType = "";
                for (int i = 0; i < 2; i++)
                {
                    shPos[i] = new Vector2(pos.x + (i == 0 ? 170f : -190f), pos.y);
                    shVel[i] = Vector2.zero;
                    shState[i] = 0;
                    shT[i] = 0f;
                }
                for (int i = 0; i < bits.Count; i++) bits[i].gameObject.SetActive(false);
            }
        }
        else if (dying > 84)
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
        bool menu = paused || wonShown || deadOverlay;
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
            GUI.Label(new Rect(244f, 42f, 80f, 22f), "灯油", labelStyle);
            GUI.Label(new Rect(600f, 42f, 220f, 22f), "第 " + (levelIndex + 1) + " / " + levels.Length + " 关", labelStyle);
            float hintA = hudHintT < 4f ? 1f : Mathf.Clamp01(1f - (hudHintT - 4f) / 2f);
            if (hintA > 0.01f)
            {
                var hst = new GUIStyle(labelStyle);
                hst.normal.textColor = new Color(0.83f, 0.77f, 0.66f, hintA);
                GUI.Label(new Rect(24f, 80f, 700f, 24f), "A / D 移动    SPACE 跳跃    F 举灯（光更亮，耗油更多）    P 暂停    R 重新开始", hst);
            }
            if (hintTimer > 0f) GUI.Label(new Rect(24f, 104f, 400f, 24f), "灯座已点燃：存档点", labelStyle);
            else if (nearLamp) GUI.Label(new Rect(24f, 104f, 520f, 24f), "按住 F 举灯点燃灯座（补灯油 + 存档）", labelStyle);
            if (pos.x < 900f) GUI.Label(new Rect(24f, 128f, 400f, 24f), "→ 把火种送到灯塔", labelStyle);

            if (Btn(new Rect(840f, 22f, 96f, 36f), "暂停", false)) TogglePause();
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
            Panel(new Rect(272f, 96f, 416f, 358f));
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
                if (lastLevel) GoMenu(); else NextLevel();
            }
            if (Btn(new Rect(W / 2f + 6f, 352f, 132f, 46f), "再玩一次", false)) ResetGame();
            GUI.Label(new Rect(0f, 408f, W, 22f), "也可以按 R 重新开始", smallStyle);
        }

        if (hitFlash > 0f)
        {            var c = new Color(0.78f, 0.1f, 0.1f, 0.42f * hitFlash);
            Fill(new Rect(0f, 0f, 24f, H), c);
            Fill(new Rect(W - 24f, 0f, 24f, H), c);
        }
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

    void DrawMenu()
    {
        Fill(new Rect(-400f, -400f, W + 800f, H + 800f), new Color(0.014f, 0.024f, 0.042f, 0.55f));
        Fill(new Rect(0f, 0f, W, 210f), new Color(0.006f, 0.012f, 0.022f, 0.45f));

        var t1 = new GUIStyle(hugeStyle);
        t1.fontSize = 62;
        GUI.Label(new Rect(0f, 66f, W, 84f), "灯使", t1);
        var tSub = new GUIStyle(labelStyle);
        tSub.alignment = TextAnchor.MiddleCenter;
        tSub.fontSize = 18;
        tSub.normal.textColor = new Color(0.88f, 0.84f, 0.76f);
        GUI.Label(new Rect(0f, 160f, W, 22f), "夜港的第一盏灯", tSub);
        ThinLine(W / 2f, 206f, 120f, new Color(0.93f, 0.78f, 0.5f, 0.26f));

        if (Btn(new Rect(W / 2f - 150f, 226f, 300f, 46f), "开始游戏", true)) StartGame(0);

        // сетка уровней: первые PLAYABLE_LEVELS доступны, остальные — заглушки
        const int cols = 5;
        const float sw = 104f, sh = 44f, gap = 12f;
        float totalW = cols * sw + (cols - 1) * gap;
        float sx = W / 2f - totalW / 2f;
        var lockStyle = new GUIStyle(labelStyle);
        lockStyle.alignment = TextAnchor.MiddleCenter;
        lockStyle.fontSize = 11;
        lockStyle.normal.textColor = new Color(0.45f, 0.47f, 0.52f, 0.9f);
        for (int i = 0; i < 10; i++)
        {
            int col = i % cols, row = i / cols;
            Rect r = new Rect(sx + col * (sw + gap), 286f + row * (sh + 10f), sw, sh);
            if (i < PLAYABLE_LEVELS)
            {
                if (Btn(r, (i + 1).ToString(), i == 0)) StartGame(i);
            }
            else
            {
                Fill(r, new Color(0.04f, 0.06f, 0.09f, 0.85f));
                Out(r, new Color(0.2f, 0.23f, 0.28f, 0.5f));
                GUI.Label(r, "开发中", lockStyle);
            }
        }

        if (Btn(new Rect(W / 2f - 138f, 392f, 132f, 40f), "操作说明", false)) showHelp = !showHelp;
        if (Btn(new Rect(W / 2f + 6f, 392f, 132f, 40f), fullscreen ? "窗口化" : "全屏", false)) ToggleFullscreen();

        var cr = new GUIStyle(smallStyle);
        cr.fontSize = 15;
        GUI.Label(new Rect(0f, 448f, W, 24f), "按 Enter 或空格开始 · F11 切换全屏", cr);

        if (showHelp)
        {
            Fill(new Rect(-400f, -400f, W + 800f, H + 800f), new Color(0.01f, 0.018f, 0.03f, 0.92f));
            Panel(new Rect(280f, 108f, 400f, 322f));
            GUI.Label(new Rect(0f, 126f, W, 34f), "操作", bigStyle);
            ThinLine(W / 2f, 172f, 120f, new Color(0.93f, 0.78f, 0.5f, 0.26f));
            HelpRow(188f, "A / D", "左右移动");
            HelpRow(214f, "SPACE", "跳跃");
            HelpRow(240f, "F", "举灯（更亮，耗油更快）");
            HelpRow(266f, "P", "暂停");
            HelpRow(290f, "R", "重新开始");
            CenteredLabel(322f, "目标：按住 F 点亮灯座补油存档，把火种送到灯塔");
            if (Btn(new Rect(W / 2f - 80f, 366f, 160f, 42f), "关闭", true)) showHelp = false;
        }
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
        Fill(r, hot ? new Color(0.94f, 0.75f, 0.44f, 0.95f) : new Color(0.055f, 0.086f, 0.133f, 0.92f));
        Out(r, hot ? new Color(1f, 0.93f, 0.81f, 0.95f) : new Color(0.94f, 0.86f, 0.7f, 0.45f));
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
        levelIndex = 0;
        ResetGame();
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
