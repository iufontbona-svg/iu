// PaperEscape.cs  ·  Unity 6 (6000.x) con URP (plantilla "Universal 3D")  ·  v2.4 (Taula de Classificació i Rànquing de Millors Temps)
// Controles: WASD/flechas = mover · ratón = cámara · Espacio = saltar
//            Shift o F = plegarse en hoja · G = avión de papel (¡despegue directo desde el suelo!) · Esc = pausa · R = reintentar

using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using UnityEngine;
using UnityEngine.Networking;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif
#if UNITY_EDITOR
using UnityEditor;
#endif

public static class PEPal
{
    static Color H(string hex) { ColorUtility.TryParseHtmlString("#" + hex, out var c); return c; }
    public static readonly Color Floor = H("8A6A4A");
    public static readonly Color Wall = H("CFC6B4");
    public static readonly Color Door = H("5A3A24");
    public static readonly Color Paper = H("F2EFE6");
    public static readonly Color Uniform = H("2E3646");
    public static readonly Color Shadow = H("1B2230");
    public static readonly Color Accent = H("FFB04A");
    public static readonly Color Skin = H("D9A98A");
    public static readonly Color Hair = H("2B1E16");
    public static readonly Color HeroShirt = H("C96F4A");
    public static readonly Color HeroPants = H("3B4256");
    public static readonly Color Metal = H("9AA1AB");
    public static readonly Color Crate = H("8C6A3F");
    public static readonly Color Exit = H("7CFFB0");
    public static readonly Color Danger = H("FF3B2F");
    public static readonly Color Water = H("1E5B88");
    public static readonly Color BoatWood = H("6E472B");
    public static readonly Color Grass = H("2F5233");
    public static readonly Color NightSky = H("0D1526");
    public static readonly Color CollectableGold = H("FFD700");
}

static class PESfx
{
    const int SR = 44100;
    public static AudioClip Click, Step, Rustle, Unrustle, Jump, Land, Alarm, Zap, Burn, Win, Lose, Ambient, FanLoop, HumLoop, FlameLoop, Collect;
    static bool built;

    static float N() { return Random.value * 2f - 1f; }

    static AudioClip Make(string name, float dur, System.Func<float, float, float> f, bool loop = false)
    {
        int n = (int)(dur * SR);
        var data = new float[n];
        int fade = (int)(0.005f * SR);
        for (int i = 0; i < n; i++)
        {
            float v = f(i / (float)SR, dur);
            if (!loop) v *= Mathf.Clamp01(Mathf.Min(i, n - 1 - i) / (float)fade);
            data[i] = Mathf.Clamp(v, -1f, 1f);
        }
        var c = AudioClip.Create(name, n, 1, SR, false);
        c.SetData(data, 0);
        return c;
    }

    static AudioClip MakeRustle(string name, float modFreq, float dur)
    {
        float prev = 0f;
        return Make(name, dur, (t, d) =>
        {
            float x = N(), hp = x - prev; prev = x;
            float mod = 0.5f + 0.5f * Mathf.Sin(t * 2f * Mathf.PI * modFreq);
            return hp * 0.45f * mod * Mathf.Sin(Mathf.PI * t / d);
        });
    }

    static AudioClip Notes(string name, float[] freqs, float step, float tail, float harmonic)
    {
        float dur = step * (freqs.Length - 1) + tail;
        return Make(name, dur, (t, d) =>
        {
            float sum = 0f;
            for (int i = 0; i < freqs.Length; i++)
            {
                float tt = t - i * step;
                if (tt < 0f) continue;
                float w = 2f * Mathf.PI * freqs[i] * tt;
                sum += (Mathf.Sin(w) + harmonic * Mathf.Sin(2f * w)) * Mathf.Exp(-tt * 5f) * 0.3f;
            }
            return sum;
        });
    }

    public static void Build()
    {
        if (built) return;
        built = true;

        { float lp = 0f; Click = Make("click", 0.03f, (t, d) => { lp += (N() - lp) * 0.5f; return lp * Mathf.Exp(-t * 120f) * 1.2f; }); }
        { float lp = 0f; Step = Make("step", 0.1f, (t, d) => { lp += (N() - lp) * 0.12f; return lp * Mathf.Exp(-t * 40f) * 1.6f + Mathf.Sin(t * 2f * Mathf.PI * 70f) * Mathf.Exp(-t * 50f) * 0.4f; }); }
        Rustle = MakeRustle("rustle", 38f, 0.25f);
        Unrustle = MakeRustle("unrustle", 58f, 0.22f);
        { float ph = 0f; Jump = Make("jump", 0.16f, (t, d) => { ph += 2f * Mathf.PI * Mathf.Lerp(200f, 520f, t / d) / SR; return Mathf.Sin(ph) * Mathf.Exp(-t * 14f) * 0.5f; }); }
        { float lp = 0f; Land = Make("land", 0.15f, (t, d) => { lp += (N() - lp) * 0.15f; return Mathf.Sin(t * 2f * Mathf.PI * 80f) * Mathf.Exp(-t * 30f) * 0.9f + lp * Mathf.Exp(-t * 40f) * 0.5f; }); }
        { float ph = 0f; Alarm = Make("alarm", 0.8f, (t, d) => { ph += 2f * Mathf.PI * (((int)(t / 0.1f) % 2 == 0) ? 660f : 880f) / SR; return Mathf.Sign(Mathf.Sin(ph)) * 0.22f; }); }
        { float ph = 0f; Zap = Make("zap", 0.35f, (t, d) => { ph += 2f * Mathf.PI * Mathf.Lerp(900f, 80f, t / d) / SR; float saw = (ph / (2f * Mathf.PI)) % 1f * 2f - 1f; return saw * Mathf.Exp(-t * 6f) * 0.5f; }); }
        { float lp = 0f; Burn = Make("burn", 0.7f, (t, d) => { lp += (N() - lp) * 0.2f; return lp * Mathf.Sin(Mathf.PI * t / d) * 1.4f; }); }
        Win = Notes("win", new[] { 523f, 659f, 784f, 1047f }, 0.14f, 0.5f, 0.2f);
        Lose = Notes("lose", new[] { 392f, 330f, 262f }, 0.2f, 0.5f, 0.5f);
        Collect = Notes("collect", new[] { 587.33f, 880f, 1174.66f }, 0.08f, 0.3f, 0.1f);
        { float b = 0f; Ambient = Make("ambient", 6f, (t, d) => { b = (b + 0.02f * N()) / 1.02f; return b * 3.2f * (0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t / d)); }, true); }
        { float lp = 0f; FanLoop = Make("fan", 1f, (t, d) => { lp += (N() - lp) * 0.08f; return lp * (0.7f + 0.3f * Mathf.Sin(2f * Mathf.PI * 18f * t)) * 1.5f; }, true); }
        HumLoop = Make("hum", 1f, (t, d) => Mathf.Sin(2f * Mathf.PI * 120f * t) * 0.3f + Mathf.Sin(2f * Mathf.PI * 240f * t) * 0.15f + Mathf.Sin(2f * Mathf.PI * 360f * t) * 0.05f, true);
        { float lp = 0f; FlameLoop = Make("flame", 1f, (t, d) => { lp += (N() - lp) * 0.25f; return lp * (0.8f + 0.2f * Mathf.Sin(2f * Mathf.PI * 9f * t)) * 1.2f; }, true); }
    }
}

public class PaperEscape : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindFirstObjectByType<PaperEscape>() == null)
            new GameObject("PaperEscape").AddComponent<PaperEscape>();
    }

    const float Width = 4.4f, Height = 3.4f, WallT = 0.3f;
    const float DoorW = 1.3f, DoorH = 2.3f, Gap = 0.15f;
    const float HumanSpeed = 4.2f, PaperSpeed = 1.8f, PlaneSpeed = 3.6f, JumpSpeed = 5.5f;
    const float PlaneMaxEnergy = 3.0f;
    const float PaperW = 0.55f, PaperLen = 1.1f;
    const int TutorialCount = 12;
    const int TotalLevelsCount = 150;
    const bool UnlockAll = false;

    public const string GAME_VERSION = "2.4";
    const string GITHUB_OWNER = "iufontbona-svg";
    const string GITHUB_REPO = "iu";
    const string GITHUB_BRANCH = "main";

    public enum Lang { Ca, Es, En }
    public static Lang currentLang = Lang.Ca;

    public static string T(string key)
    {
        switch (currentLang)
        {
            case Lang.Ca:
                switch (key)
                {
                    case "title": return "PAPER ESCAPE";
                    case "choose_level": return "Tria un nivell (150 nivells)";
                    case "leaderboard": return "Classificació";
                    case "touch": return "Controls tàctils";
                    case "resume": return "Reprendre";
                    case "restart": return "Reiniciar nivell";
                    case "menu": return "Menú de nivells";
                    case "music": return "Música";
                    case "sfx": return "Efectes";
                    case "pause": return "PAUSA";
                    case "next": return "Següent nivell";
                    case "retry": return "Reintentar (R)";
                    case "goal": return "Objectiu: arriba a la llum verda del final";
                    case "alert": return "ALERTA";
                    case "form_human": return "PERSONA";
                    case "form_paper": return "FULL DE PAPER";
                    case "form_plane": return "AVIÓ DE PAPER";
                    case "time": return "Temps";
                    case "watch_ending": return "Veure final";
                    case "collection": return "Col·lecció";
                    case "check_update": return "Actualitzar GitHub";
                    case "mode_normal": return "Mode: Normal";
                    case "mode_time": return "Mode: Contrarellotge";
                    case "mode_hardcore": return "Mode: 1 Toc (Extrem)";
                    case "mode_endless": return "Mode: Infinit";
                    case "plane_energy": return "Energia Vol";
                    case "total_time": return "Temps total jugat";
                    case "back": return "Tornar";
                    case "level_col": return "Nivell";
                    case "best_time_col": return "Millor Temps";
                    case "stars_col": return "Estrelles";
                    case "status_col": return "Estat";
                    case "completed": return "Completat";
                    case "pending": return "Bloquejat";
                    case "ending_sub1": return "Per fi a casa... després d'escapar de l'oficina i creuar el jardí.";
                    case "ending_sub2": return "Hora de relaxar-se i jugar una partida a Paper Escape...";
                    case "controls_pc": return "WASD moure · Ratolí càmera · Espai saltar · Shift/F full · G avió (enlairament directe!) · Esc pausa";
                    case "controls_touch": return "Joystick: moure · Arrossega dreta: càmera · Botons: Saltar / Full / Avió";
                }
                break;
            case Lang.En:
                switch (key)
                {
                    case "title": return "PAPER ESCAPE";
                    case "choose_level": return "Choose a level (150 levels)";
                    case "leaderboard": return "Leaderboard";
                    case "touch": return "Touch controls";
                    case "resume": return "Resume";
                    case "restart": return "Restart level";
                    case "menu": return "Level menu";
                    case "music": return "Music";
                    case "sfx": return "SFX";
                    case "pause": return "PAUSE";
                    case "next": return "Next level";
                    case "retry": return "Retry (R)";
                    case "goal": return "Objective: reach the green light at the end";
                    case "alert": return "ALERT";
                    case "form_human": return "HUMAN";
                    case "form_paper": return "PAPER SHEET";
                    case "form_plane": return "PAPER AIRPLANE";
                    case "time": return "Time";
                    case "watch_ending": return "Watch Ending";
                    case "collection": return "Collection";
                    case "check_update": return "Update GitHub";
                    case "mode_normal": return "Mode: Normal";
                    case "mode_time": return "Mode: Time Attack";
                    case "mode_hardcore": return "Mode: One-Hit";
                    case "mode_endless": return "Mode: Endless";
                    case "plane_energy": return "Flight Energy";
                    case "total_time": return "Total playtime";
                    case "back": return "Back";
                    case "level_col": return "Level";
                    case "best_time_col": return "Best Time";
                    case "stars_col": return "Stars";
                    case "status_col": return "Status";
                    case "completed": return "Cleared";
                    case "pending": return "Locked";
                    case "ending_sub1": return "Home at last... after escaping the office and crossing the yard.";
                    case "ending_sub2": return "Time to sit down and play some Paper Escape...";
                    case "controls_pc": return "WASD move · Mouse look · Space jump · Shift/F sheet · G airplane (instant takeoff!) · Esc pause";
                    case "controls_touch": return "Joystick: move · Drag right: look · Buttons: Jump / Sheet / Airplane";
                }
                break;
            default: // Español
                switch (key)
                {
                    case "title": return "ESCAPE DE PAPEL";
                    case "choose_level": return "Elige un nivel (150 niveles)";
                    case "leaderboard": return "Clasificación";
                    case "touch": return "Controles táctiles";
                    case "resume": return "Reanudar";
                    case "restart": return "Reiniciar nivel";
                    case "menu": return "Menú de niveles";
                    case "music": return "Música";
                    case "sfx": return "Efectos";
                    case "pause": return "PAUSA";
                    case "next": return "Siguiente nivel";
                    case "retry": return "Reintentar (R)";
                    case "goal": return "Objetivo: llega a la luz verde del final";
                    case "alert": return "ALERTA";
                    case "form_human": return "PERSONA";
                    case "form_paper": return "HOJA DE PAPEL";
                    case "form_plane": return "AVIÓN DE PAPEL";
                    case "time": return "Tiempo";
                    case "watch_ending": return "Ver final";
                    case "collection": return "Colección";
                    case "check_update": return "Actualizar GitHub";
                    case "mode_normal": return "Modo: Normal";
                    case "mode_time": return "Modo: Contrarreloj";
                    case "mode_hardcore": return "Modo: 1 Toque (Extremo)";
                    case "mode_endless": return "Modo: Infinito";
                    case "plane_energy": return "Energía Vuelo";
                    case "total_time": return "Tiempo total jugado";
                    case "back": return "Volver";
                    case "level_col": return "Nivel";
                    case "best_time_col": return "Mejor Tiempo";
                    case "stars_col": return "Estrellas";
                    case "status_col": return "Estado";
                    case "completed": return "Superado";
                    case "pending": return "Bloqueado";
                    case "ending_sub1": return "Por fin en casa... tras escapar de la oficina y cruzar el exterior.";
                    case "ending_sub2": return "Hora de sentarse a jugar a este mismo juego...";
                    case "controls_pc": return "WASD mover · Ratón cámara · Espacio saltar · Shift/F hoja · G avión (¡despegue directo!) · Esc pausa";
                    case "controls_touch": return "Joystick: mover · Arrastra derecha: cámara · Botons: Saltar / Hoja / Avión";
                }
                break;
        }
        return key;
    }

    enum Mode { Title, Playing, Paused, Ended, Cutscene, Leaderboard }
    enum GameMode { Normal, TimeAttack, Hardcore, Endless }
    enum Form { Human, Sheet, Plane }
    enum Theme { Office, Exterior }
    enum K { Door, Crate, Guard, Laser, LowLaser, Fan, Flame, Plate, Switch, Boat, Pit, Puddle, Shredder, Updraft }

    struct Item { public K k; public float x, a, b, c; }
    static Item It(K k, float x, float a = 0f, float b = 0f, float c = 0f) { return new Item { k = k, x = x, a = a, b = b, c = c }; }

    class LevelDef
    {
        public string nameCa, nameEs, nameEn;
        public Theme theme = Theme.Office;
        public float len, time;
        public List<Item> items = new List<Item>();
        public List<(float x, string ca, string es, string en)> hints = new List<(float, string, string, string)>();

        public string GetName()
        {
            return currentLang == Lang.Ca ? nameCa : (currentLang == Lang.En ? nameEn : nameEs);
        }
    }

    class Guard
    {
        public Transform root;
        public Mannequin body;
        public float cx, range = 2.6f, speed = 1.15f, dir = 1f, pause;
    }

    class BoatObj
    {
        public Transform root;
        public float startX, startZ, rangeZ, speed, t;
        public Vector3 lastPos;
    }

    class CollectableItem
    {
        public Transform root;
        public int id;
        public bool collected;
    }

    class Hazard
    {
        public K k;
        public float x, a, b, c, t, loopVol;
        public bool active, warn, triggered;
        public Transform root, blades;
        public GameObject[] beams, flames;
        public Light light;
        public AudioSource src;
        public ParticleSystem wind;
        public Material mat;
    }

    Mode mode = Mode.Title;
    GameMode gameMode = GameMode.Normal;
    Form playerForm = Form.Human;
    List<LevelDef> levels;
    LevelDef def;
    int cur, unlockedMax, stars, pendingLevel = -2;
    int levelPage = 0;
    int leaderboardPage = 0;
    int totalCollectablesFound = 0;
    int endlessStreak = 0;
    float totalTimePlayed = 0f;
    bool won;
    string endMessage = "", tempMsg = "";
    float tempTimer;

    string updaterStatus = "";
    bool isUpdating = false;

    float cutsceneTime;
    Transform cutsceneHeroRoot;
    Mannequin cutsceneHero;

    Camera cam;
    Transform levelRoot, playerT, visual;
    Rigidbody rb;
    CapsuleCollider humanCol;
    BoxCollider paperCol;
    Mannequin hero;
    GameObject paperObj, planeObj;
    Mesh paperMesh;
    Vector3[] paperBase, paperVerts;

    readonly List<Guard> guards = new List<Guard>();
    readonly List<Hazard> hazards = new List<Hazard>();
    readonly List<BoatObj> boats = new List<BoatObj>();
    readonly List<CollectableItem> collectables = new List<CollectableItem>();
    readonly List<(float xStart, float xEnd)> pits = new List<(float, float)>();
    readonly List<(Light light, float baseIntensity, float seed)> flickers = new List<(Light, float, float)>();

    bool jumpReq, foldReq, planeReq, wasGrounded = true;
    Vector2 moveIn;
    Vector3 facing = Vector3.right, windApplied, camBase, camVel;
    float yaw = 90f, pitch = 16f, camDist = 3.2f, pulse, squash, speedN, alert, timeLeft;
    float planeEnergy = PlaneMaxEnergy;
    float fadeA = 1f, flashA, shake;
    Color flashColor = Color.white;

    AudioSource sfx, ambient;
    float musicVol = 0.6f, sfxVol = 0.8f;
    ParticleSystem fx, confetti;

    static Texture2D woodTex, plasterTex, grassTex, paperTexture, circleTex;

    TouchHud touch;
    static TouchHud TH;
    static bool Mobile { get { return Application.isMobilePlatform; } }

    void Start()
    {
        foreach (var oldName in new[] { "PaperGame3D", "PaperGame" })
        {
            var old = GameObject.Find(oldName);
            if (old != null) Destroy(old);
        }
        touch = new TouchHud();
        TH = touch;
        if (Mobile)
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Screen.orientation = ScreenOrientation.AutoRotation;
        }
        foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None)) l.enabled = false;
        levels = MakeLevels();
        LoadLocalProgress();
        musicVol = PlayerPrefs.GetFloat("pe_music", 0.6f);
        sfxVol = PlayerPrefs.GetFloat("pe_sfx", 0.8f);
        SetupEnvironment();
        SetupCamera();
        SetupPostFX();
        SetupAudio();
        SetupFx();
        EnterTitle();

        StartCoroutine(CheckGitHubUpdates(false));
    }

    IEnumerator CheckGitHubUpdates(bool manualTrigger)
    {
        if (isUpdating) yield break;
        isUpdating = true;
        updaterStatus = "GitHub: cercant el joc a la branca main...";

        string cacheBust = System.DateTime.UtcNow.Ticks.ToString();
        string treeUrl = $"https://api.github.com/repos/{GITHUB_OWNER}/{GITHUB_REPO}/git/trees/{GITHUB_BRANCH}?recursive=1&t={cacheBust}";

        List<string> candidatePaths = new List<string>();

        using (UnityWebRequest treeReq = UnityWebRequest.Get(treeUrl))
        {
            treeReq.SetRequestHeader("User-Agent", "PaperEscape-UnityUpdater");
            treeReq.timeout = 8;
            yield return treeReq.SendWebRequest();

            if (treeReq.result == UnityWebRequest.Result.Success)
            {
                string json = treeReq.downloadHandler.text;
                foreach (Match m in Regex.Matches(json, "\"path\"\\s*:\\s*\"([^\"]+\\.cs)\""))
                {
                    string p = m.Groups[1].Value;
                    if (p.EndsWith("PaperEscape.cs")) candidatePaths.Insert(0, p);
                    else candidatePaths.Add(p);
                }
            }
            else
            {
                candidatePaths.Add("PaperEscape.cs");
                candidatePaths.Add("Assets/PaperEscape.cs");
                candidatePaths.Add("Assets/Scripts/PaperEscape.cs");
                candidatePaths.Add("Scripts/PaperEscape.cs");
            }
        }

        if (candidatePaths.Count == 0)
        {
            updaterStatus = manualTrigger ? "GitHub: no s'ha trobat cap arxiu .cs a main" : "";
            isUpdating = false;
            yield break;
        }

        bool foundGame = false;
        foreach (string relPath in candidatePaths)
        {
            string encodedPath = System.Uri.EscapeUriString(relPath);
            string rawUrl = $"https://raw.githubusercontent.com/{GITHUB_OWNER}/{GITHUB_REPO}/{GITHUB_BRANCH}/{encodedPath}?t={cacheBust}";

            using (UnityWebRequest fileReq = UnityWebRequest.Get(rawUrl))
            {
                fileReq.timeout = 8;
                yield return fileReq.SendWebRequest();

                if (fileReq.result == UnityWebRequest.Result.Success)
                {
                    string downloadedCode = fileReq.downloadHandler.text;
                    if (!string.IsNullOrEmpty(downloadedCode) && downloadedCode.Contains("class PaperEscape"))
                    {
                        foundGame = true;
                        string remoteVer = ExtractVersion(downloadedCode) ?? "?";
                        if (remoteVer != GAME_VERSION)
                        {
                            updaterStatus = $"GitHub ({relPath}): ¡Nova versió v{remoteVer} descarregada!";
                            ApplyDownloadedUpdate(downloadedCode, remoteVer);
                            PlaySfx(PESfx.Win, 0.8f);
                        }
                        else
                        {
                            updaterStatus = $"GitHub ({relPath}): al dia (v{GAME_VERSION})";
                        }
                        break;
                    }
                }
            }
        }

        if (!foundGame && manualTrigger)
        {
            updaterStatus = $"GitHub: revisats {candidatePaths.Count} arxius .cs a main, cap és PaperEscape";
        }

        isUpdating = false;
    }

    static string ExtractVersion(string code)
    {
        const string marker = "GAME_VERSION = \"";
        int idx = code.IndexOf(marker);
        if (idx < 0) return null;
        idx += marker.Length;
        int end = code.IndexOf("\"", idx);
        return end > idx ? code.Substring(idx, end - idx) : null;
    }

    void ApplyDownloadedUpdate(string code, string ver)
    {
        try
        {
            string localCache = Path.Combine(Application.persistentDataPath, "PaperEscape_latest.cs");
            File.WriteAllText(localCache, code);
            PlayerPrefs.SetString("pe_downloaded_ver", ver);
            PlayerPrefs.Save();

#if UNITY_EDITOR
            string[] guids = AssetDatabase.FindAssets("PaperEscape t:Script");
            if (guids.Length > 0)
            {
                string assetPath = AssetDatabase.GUIDToAssetPath(guids[0]);
                File.WriteAllText(assetPath, code);
                AssetDatabase.Refresh();
            }
            else
            {
                string editorPath = Path.Combine(Application.dataPath, "PaperEscape.cs");
                if (File.Exists(editorPath))
                {
                    File.WriteAllText(editorPath, code);
                    AssetDatabase.Refresh();
                }
            }
#endif
        }
        catch (System.Exception e)
        {
            Debug.LogWarning("Error guardant actualització de GitHub: " + e.Message);
        }
    }

    void LoadLocalProgress()
    {
        unlockedMax = Mathf.Clamp(PlayerPrefs.GetInt("pe_unlocked", 0), 0, levels.Count - 1);
        totalCollectablesFound = PlayerPrefs.GetInt("pe_collectables_total", 0);
        totalTimePlayed = PlayerPrefs.GetFloat("pe_total_time", 0f);
        if (PlayerPrefs.HasKey("pe_lang"))
            currentLang = (Lang)PlayerPrefs.GetInt("pe_lang", 0);
    }

    void SaveLocalProgress()
    {
        PlayerPrefs.SetInt("pe_unlocked", unlockedMax);
        PlayerPrefs.SetInt("pe_collectables_total", totalCollectablesFound);
        PlayerPrefs.SetFloat("pe_total_time", totalTimePlayed);
        PlayerPrefs.SetFloat("pe_music", musicVol);
        PlayerPrefs.SetFloat("pe_sfx", sfxVol);
        PlayerPrefs.SetInt("pe_lang", (int)currentLang);
        PlayerPrefs.Save();
    }

    void OnApplicationPause(bool pause) { if (pause) SaveLocalProgress(); }
    void OnApplicationQuit() { SaveLocalProgress(); }

    static List<LevelDef> MakeLevels()
    {
        var ls = new List<LevelDef>();
        ls.Add(new LevelDef
        {
            nameCa = "Moure's i saltar", nameEs = "Moverse y saltar", nameEn = "Move & Jump", len = 28, time = 90,
            items = { It(K.Crate, 11), It(K.Crate, 19) },
            hints = { (1.5f, "{MOVE}", "{MOVE}", "{MOVE}"), (7f, "Usa {JUMP} per saltar la caixa", "Usa {JUMP} para saltar la caja", "Use {JUMP} to jump over the crate") }
        });
        ls.Add(new LevelDef
        {
            nameCa = "Full de paper", nameEs = "Hoja de papel", nameEn = "Paper Sheet", len = 32, time = 90,
            items = { It(K.Door, 12), It(K.Crate, 24) },
            hints = { (6f, "Prem {FOLD} per fer-te un full pla i passar per sota", "Pulsa {FOLD} para hacerte una hoja y pasar por debajo", "Press {FOLD} to become a flat sheet and slide under") }
        });
        ls.Add(new LevelDef
        {
            nameCa = "Avió de paper", nameEs = "Avión de papel", nameEn = "Paper Airplane", len = 36, time = 100,
            items = { It(K.Pit, 14, 5.2f) },
            hints = { (5f, "Prem {PLANE} per volar al moment (enlairament directe des del terra!)", "¡Pulsa {PLANE} para volar al instante (despegue directo desde el suelo)!", "Press {PLANE} to fly instantly (direct takeoff from the ground!)") }
        });
        ls.Add(new LevelDef
        {
            nameCa = "El Barco", nameEs = "El Barco", nameEn = "The Boat", len = 42, time = 110,
            items = { It(K.Pit, 12, 14f), It(K.Boat, 15, 1.5f, 1.3f), It(K.Boat, 22, -1.5f, 1.3f) },
            hints = { (4f, "Puja als barcos de fusta que van de cantó a cantó!", "¡Sube a los barcos de madera que van de lado a lado!", "Hop onto the wooden boats moving side-to-side!") }
        });
        ls.Add(new LevelDef
        {
            nameCa = "Trituradora", nameEs = "Trituradora de papel", nameEn = "Paper Shredder", len = 36, time = 100,
            items = { It(K.Shredder, 14), It(K.Door, 25) },
            hints = { (5f, "COMPTE! La trituradora destrueix el paper. Salta-la en forma de PERSONA!", "¡CUIDADO! La trituradora destruye el papel. ¡Sáltala en forma de PERSONA!", "WATCH OUT! The shredder destroys paper. Jump over it as a HUMAN!") }
        });
        ls.Add(new LevelDef
        {
            nameCa = "Corrent d'aire", nameEs = "Corriente ascendente", nameEn = "Updraft", len = 42, time = 110,
            items = { It(K.Updraft, 12), It(K.Pit, 15, 9.5f) },
            hints = { (5f, "Entra al corrent vertical en AVIÓ ({PLANE}) per recarregar energia i pujar!", "¡Entra en la corriente vertical en AVIÓN ({PLANE}) para recargar energía y subir!", "Enter the vertical draft as an AIRPLANE ({PLANE}) to recharge and soar!") }
        });
        ls.Add(new LevelDef
        {
            nameCa = "Sortida a l'exterior", nameEs = "Salida al exterior", nameEn = "Outdoors Escape", theme = Theme.Exterior, len = 46, time = 120,
            items = { It(K.Puddle, 12), It(K.Guard, 22, 3f), It(K.Puddle, 32), It(K.Shredder, 39) },
            hints =
            {
                (2f, "Has sortit al pati exterior! El cel nocturn i la gespa t'envolten.", "¡Has salido al patio exterior! El cielo nocturno y el césped te rodean.", "You made it outside! Night sky and grass surround you."),
                (7f, "A l'exterior hi ha bassals d'aigua: si els trepitges en PAPER et desfàs!", "En el exterior hay charcos: ¡si los pisas en PAPEL te deshaces!", "Outdoors there are water puddles: touching them as PAPER dissolves you!")
            }
        });
        ls.Add(new LevelDef
        {
            nameCa = "Jardí vigilat", nameEs = "Jardín vigilado", nameEn = "Guarded Garden", theme = Theme.Exterior, len = 50, time = 125,
            items = { It(K.Guard, 12, 3.2f), It(K.Puddle, 19), It(K.Updraft, 26), It(K.Pit, 29, 9f), It(K.Shredder, 43) },
            hints = { (6f, "Combina full per amagar-te i persona per creuar bassals!", "¡Combina hoja para esconderte y persona para cruzar charcos!", "Combine sheet to hide and human to cross puddles!") }
        });
        ls.Add(new LevelDef
        {
            nameCa = "Guàrdies", nameEs = "Guardias", nameEn = "Guards", len = 36, time = 100,
            items = { It(K.Guard, 14, 3f), It(K.Door, 28) },
            hints = { (5f, "Plega't en full ({FOLD}) perquè els guàrdies no et vegin", "Pliégate en hoja ({FOLD}) para que los guardias no te vean", "Fold into a sheet ({FOLD}) so guards don't spot you") }
        });
        ls.Add(new LevelDef
        {
            nameCa = "Làsers alts", nameEs = "Láseres altos", nameEn = "High Lasers", len = 30, time = 90,
            items = { It(K.Laser, 14) },
            hints = { (6f, "Passa per sota plegat en full ({FOLD})", "Pasa por debajo plegado en hoja ({FOLD})", "Pass underneath folded as a sheet ({FOLD})") }
        });
        ls.Add(new LevelDef
        {
            nameCa = "Ventilador", nameEs = "Ventilador", nameEn = "Fan", len = 34, time = 100,
            items = { It(K.Fan, 14, 5f, 2.6f), It(K.Door, 26) },
            hints = { (6f, "El ventilador empeny el paper!", "¡El ventilador empuja el papel!", "The fan pushes paper!") }
        });
        ls.Add(new LevelDef
        {
            nameCa = "Interruptor", nameEs = "Interruptor", nameEn = "Switch", len = 38, time = 105,
            items = { It(K.Switch, 12), It(K.Laser, 24) },
            hints = { (5f, "Toca l'interruptor groc per desactivar el làser", "Toca el interruptor amarillo para desactivar el láser", "Touch the yellow switch to disable the laser") }
        });

        for (int idx = ls.Count; idx < TotalLevelsCount; idx++)
        {
            int num = idx + 1;
            var rng = new System.Random(num * 4813 + 77);
            Theme th = (num >= 75 || (num % 3 == 0)) ? Theme.Exterior : Theme.Office;
            float length = Mathf.Clamp(44f + (num - 12) * 0.55f, 44f, 125f);
            float time = Mathf.Clamp(105f + (num - 12) * 0.9f, 105f, 250f);

            var lv = new LevelDef
            {
                nameCa = num == TotalLevelsCount ? "Camí a casa (FINAL)" : (th == Theme.Exterior ? $"Exterior {num}" : $"Sector {num}"),
                nameEs = num == TotalLevelsCount ? "Camino a casa (FINAL)" : (th == Theme.Exterior ? $"Exterior {num}" : $"Sector {num}"),
                nameEn = num == TotalLevelsCount ? "Way Home (FINAL)" : (th == Theme.Exterior ? $"Outdoors {num}" : $"Sector {num}"),
                theme = th,
                len = length,
                time = time
            };

            float x = 8f;
            while (x < length - 7f)
            {
                int roll = rng.Next(100);
                if (roll < 15 && x + 13f < length - 6f)
                {
                    float pitLen = 10f;
                    lv.items.Add(It(K.Pit, x, pitLen));
                    lv.items.Add(It(K.Boat, x + 2.5f, 1.4f, 1.25f));
                    lv.items.Add(It(K.Boat, x + 7.5f, -1.4f, 1.25f));
                    x += pitLen + 3.5f;
                }
                else if (roll < 28 && x + 11f < length - 6f)
                {
                    lv.items.Add(It(K.Updraft, x));
                    lv.items.Add(It(K.Pit, x + 2.5f, 7.5f));
                    x += 12f;
                }
                else if (roll < 42) { lv.items.Add(It(K.Puddle, x)); x += 5.5f; }
                else if (roll < 55) { lv.items.Add(It(K.Shredder, x)); x += 5.5f; }
                else if (roll < 68 && th == Theme.Office) { lv.items.Add(It(K.Door, x)); x += 6.5f; }
                else if (roll < 82) { lv.items.Add(It(K.Guard, x, 2.5f + (float)rng.NextDouble() * 1.1f)); x += 7.5f; }
                else if (roll < 92) { lv.items.Add(It(K.Laser, x, 2.6f, 1.3f)); x += 6f; }
                else { lv.items.Add(It(K.Flame, x, 3.2f, 1.2f, (float)rng.NextDouble())); x += 6f; }
            }
            ls.Add(lv);
        }

        return ls;
    }

    static Shader litShader;
    static Shader LitShader()
    {
        if (litShader == null)
        {
            var rp = GraphicsSettings.currentRenderPipeline;
            if (rp != null && rp.defaultMaterial != null) litShader = rp.defaultMaterial.shader;
            if (litShader == null) litShader = Shader.Find("Universal Render Pipeline/Lit");
            if (litShader == null) litShader = Shader.Find("Standard");
        }
        return litShader;
    }

    static Material Mat(Color c, float smooth = 0.3f, float metal = 0f, Texture2D tex = null, Vector2? tiling = null, Color? emission = null)
    {
        var m = new Material(LitShader());
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", metal);
        if (tex != null)
        {
            m.SetTexture("_BaseMap", tex);
            m.SetTextureScale("_BaseMap", tiling ?? Vector2.one);
        }
        if (emission.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission.Value);
        }
        return m;
    }

    static Texture2D MakeTex(int w, int h, System.Func<int, int, Color> f)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, true);
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) px[y * w + x] = f(x, y);
        t.SetPixels32(px);
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Bilinear;
        t.Apply(true);
        return t;
    }

    static Texture2D WoodTex()
    {
        const int S = 256, planks = 5;
        return MakeTex(S, S, (x, y) =>
        {
            int plank = y / (S / planks), local = y % (S / planks);
            float shade = 0.78f + 0.22f * Mathf.PerlinNoise(plank * 13.7f, 0.5f);
            float grain = Mathf.PerlinNoise(x * 0.012f + plank * 7.3f, local * 0.35f);
            float v = Mathf.Lerp(0.55f, 1f, grain) * shade;
            if (local < 2 || ((x + plank * 83) % S) < 2) v *= 0.35f;
            return new Color(v, v * 0.97f, v * 0.94f, 1f);
        });
    }

    static Texture2D GrassTex()
    {
        return MakeTex(128, 128, (x, y) =>
        {
            float n = Mathf.PerlinNoise(x * 0.15f, y * 0.15f);
            float blade = Mathf.PerlinNoise(x * 0.6f, y * 0.2f) * 0.25f;
            float g = Mathf.Lerp(0.65f, 1.05f, n) + blade;
            return new Color(0.75f * g, g, 0.7f * g, 1f);
        });
    }

    static Texture2D PlasterTex()
    {
        return MakeTex(128, 128, (x, y) =>
        {
            float n = Mathf.PerlinNoise(x * 0.05f, y * 0.05f) * 0.12f;
            float v = 0.93f - n;
            return new Color(v, v, v, 1f);
        });
    }

    static Texture2D PaperTex()
    {
        const int W = 128, H = 256;
        return MakeTex(W, H, (x, y) =>
        {
            bool head = (x - 64) * (x - 64) + (y - 222) * (y - 222) < 24 * 24;
            bool torso = x > 46 && x < 82 && y > 100 && y < 196;
            bool arms = x > 14 && x < 114 && y > 160 && y < 184;
            bool legs = y > 8 && y < 100 && ((x > 46 && x < 62) || (x > 66 && x < 82));
            if (!(head || torso || arms || legs)) return new Color(1, 1, 1, 0);
            return new Color(0.96f, 0.95f, 0.92f, 1f);
        });
    }

    void SetupEnvironment()
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.24f, 0.30f, 0.44f);
        RenderSettings.ambientEquatorColor = new Color(0.16f, 0.19f, 0.27f);
        RenderSettings.ambientGroundColor = new Color(0.10f, 0.08f, 0.06f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.018f;
        RenderSettings.fogColor = PEPal.Shadow;

        var fill = new GameObject("MoonFill").AddComponent<Light>();
        fill.transform.SetParent(transform, false);
        fill.type = LightType.Directional;
        fill.color = new Color(0.65f, 0.78f, 1f);
        fill.intensity = 0.35f;
        fill.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
    }

    void SetupCamera()
    {
        cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = PEPal.Shadow;
        cam.fieldOfView = 58f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 100f;
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
    }

    void SetupPostFX()
    {
        var go = new GameObject("PostFX");
        go.transform.SetParent(transform, false);
        var vol = go.AddComponent<Volume>();
        vol.isGlobal = true;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        vol.sharedProfile = profile;
        profile.Add<Tonemapping>(true).mode.Override(TonemappingMode.ACES);
        var bloom = profile.Add<Bloom>(true);
        bloom.intensity.Override(0.32f);
        bloom.threshold.Override(1.1f);
    }

    void SetupAudio()
    {
        PESfx.Build();
        sfx = gameObject.AddComponent<AudioSource>();
        ambient = gameObject.AddComponent<AudioSource>();
        ambient.clip = PESfx.Ambient;
        ambient.loop = true;
        ambient.Play();
    }

    void PlaySfx(AudioClip clip, float vol = 1f, float pitchVar = 0.08f)
    {
        if (clip == null || sfx == null) return;
        sfx.pitch = 1f + Random.Range(-pitchVar, pitchVar);
        sfx.PlayOneShot(clip, vol * sfxVol);
    }

    void UpdateAudioGain() { ambient.volume = 0.12f * musicVol * (mode == Mode.Paused ? 0.5f : 1f); }

    ParticleSystem MakePS(string n, Transform parent, Vector3 pos, float life, float speed, float size, float gravity, ParticleSystemShapeType shape)
    {
        var go = new GameObject(n);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var ps = go.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.loop = true; main.playOnAwake = true;
        main.startLifetime = life; main.startSpeed = speed; main.startSize = size;
        main.gravityModifier = gravity;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission; em.enabled = true; em.rateOverTime = 0f;
        var sh = ps.shape; sh.shapeType = shape;
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        return ps;
    }

    void SetupFx()
    {
        fx = MakePS("FxBurst", transform, Vector3.zero, 0.6f, 2.2f, 0.07f, 0.5f, ParticleSystemShapeType.Sphere);
        confetti = MakePS("FxConfetti", transform, Vector3.zero, 1.4f, 6f, 0.09f, 1.2f, ParticleSystemShapeType.Cone);
        confetti.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
    }

    void Burst(Vector3 pos, Color c, int n)
    {
        var ep = new ParticleSystem.EmitParams { position = pos, startColor = c, applyShapeToPosition = true };
        fx.Emit(ep, n);
    }

    void Confetti(Vector3 pos)
    {
        Color[] cols = { PEPal.Accent, PEPal.Exit, PEPal.Paper };
        foreach (var c in cols)
            confetti.Emit(new ParticleSystem.EmitParams { position = pos, startColor = c, applyShapeToPosition = true }, 14);
    }

    void Flash(Color c, float a) { flashColor = c; flashA = a; }
    void Say(string msg, float seconds) { tempMsg = msg; tempTimer = seconds; }

    GameObject Cube(string n, Vector3 center, Vector3 size, Material m, bool collide = true, Transform parent = null)
    {
        var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = n;
        g.transform.SetParent(parent != null ? parent : levelRoot, false);
        g.transform.position = center;
        g.transform.localScale = size;
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
        if (!collide) DestroyImmediate(g.GetComponent<Collider>());
        return g;
    }

    Light NewLight(Transform parent, Vector3 worldPos, Color color, float intensity, float range)
    {
        var l = new GameObject("Light").AddComponent<Light>();
        l.transform.SetParent(parent, false);
        l.transform.position = worldPos;
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        return l;
    }

    AudioSource AddLoop(Transform parent, AudioClip clip)
    {
        var s = parent.gameObject.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = true;
        s.spatialBlend = 1f;
        s.minDistance = 1.5f;
        s.maxDistance = 14f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.volume = 0f;
        s.Play();
        return s;
    }

    void BuildScene(int index)
    {
        if (levelRoot != null) DestroyImmediate(levelRoot.gameObject);
        if (playerT != null) DestroyImmediate(playerT.gameObject);
        guards.Clear();
        hazards.Clear();
        boats.Clear();
        collectables.Clear();
        pits.Clear();
        flickers.Clear();

        cur = index;
        def = levels[index];
        levelRoot = new GameObject("Level").transform;
        BuildLevel(def);
        BuildPlayer();

        SetForm(Form.Human, false);
        planeEnergy = PlaneMaxEnergy;
        alert = 0f;
        timeLeft = gameMode == GameMode.TimeAttack ? def.time * 0.5f : def.time;
        yaw = 90f; pitch = 16f; camDist = 3.2f;
        windApplied = Vector3.zero; wasGrounded = true;
        facing = Vector3.right; tempTimer = 0f;
        camBase = playerT.position + new Vector3(-3f, 2f, 0f);
        fadeA = 1f;
    }

    void BuildLevel(LevelDef d)
    {
        float L = d.len;
        float outer = Width + 2f * WallT;
        bool isExt = (d.theme == Theme.Exterior);

        if (woodTex == null) woodTex = WoodTex();
        if (plasterTex == null) plasterTex = PlasterTex();
        if (grassTex == null) grassTex = GrassTex();

        cam.backgroundColor = isExt ? PEPal.NightSky : PEPal.Shadow;
        RenderSettings.fogColor = isExt ? PEPal.NightSky : PEPal.Shadow;

        var floorM = isExt
            ? Mat(PEPal.Grass, 0.15f, 0f, grassTex, new Vector2(2f, outer / 2f))
            : Mat(Color.white * 0.85f + PEPal.Floor * 0.15f, 0.5f, 0f, woodTex, new Vector2(2f, outer / 2f));
        var wallM = Mat(PEPal.Wall, 0.12f, 0f, plasterTex, new Vector2(L / 3f, 1.2f));
        var divM = Mat(PEPal.Wall, 0.12f, 0f, plasterTex, new Vector2(1.5f, 1.2f));
        var ceilM = Mat(PEPal.Wall * 0.8f, 0.05f, 0f, plasterTex, new Vector2(L / 3f, 1.5f));
        var doorM = Mat(Color.white * 0.6f + PEPal.Door * 0.4f, 0.4f, 0f, woodTex, new Vector2(0.6f, 1.2f));
        var fenceM = Mat(PEPal.BoatWood, 0.3f, 0f, woodTex, new Vector2(1f, 0.5f));
        var metalM = Mat(PEPal.Metal, 0.7f, 0.8f);
        var crateM = Mat(PEPal.Crate, 0.25f, 0f, woodTex, new Vector2(1, 1));
        var waterM = Mat(PEPal.Water, 0.85f, 0.1f, null, null, PEPal.Water * 0.6f);

        foreach (var it in d.items)
            if (it.k == K.Pit) pits.Add((it.x, it.x + it.a));
        pits.Sort((a, b) => a.xStart.CompareTo(b.xStart));

        float cursor = -WallT;
        foreach (var pit in pits)
        {
            if (pit.xStart > cursor)
            {
                float segLen = pit.xStart - cursor;
                Cube("FloorSeg", new Vector3(cursor + segLen / 2f, -0.25f, 0), new Vector3(segLen, 0.5f, outer), floorM);
            }
            float pitW = pit.xEnd - pit.xStart;
            Cube("Water", new Vector3(pit.xStart + pitW / 2f, -0.45f, 0), new Vector3(pitW, 0.15f, Width), waterM, false);
            cursor = pit.xEnd;
        }
        if (cursor < L + WallT)
        {
            float segLen = (L + WallT) - cursor;
            Cube("FloorSegEnd", new Vector3(cursor + segLen / 2f, -0.25f, 0), new Vector3(segLen, 0.5f, outer), floorM);
        }

        if (!isExt)
        {
            Cube("Ceiling", new Vector3(L / 2f, Height + 0.25f, 0), new Vector3(L + 2 * WallT, 0.5f, outer), ceilM);
            Cube("WallN", new Vector3(L / 2f, Height / 2f, Width / 2f + WallT / 2f), new Vector3(L + 2 * WallT, Height, WallT), wallM);
            Cube("WallS", new Vector3(L / 2f, Height / 2f, -Width / 2f - WallT / 2f), new Vector3(L + 2 * WallT, Height, WallT), wallM);

            var lampM = Mat(Color.white, 0.2f, 0f, null, null, new Color(1f, 0.8f, 0.5f) * 3f);
            int lamps = Mathf.Max(1, Mathf.FloorToInt(L / 9f));
            for (int r = 0; r < lamps; r++)
            {
                float cx = (r + 0.5f) * L / lamps;
                Cube("Lamp" + r, new Vector3(cx, Height - 0.04f, 0), new Vector3(1.3f, 0.06f, 0.3f), lampM, false);
                NewLight(levelRoot, new Vector3(cx, Height - 0.3f, 0), new Color(1f, 0.84f, 0.62f), 3.2f, 9.5f);
            }
        }
        else
        {
            Cube("FenceN", new Vector3(L / 2f, 0.45f, Width / 2f + WallT / 2f), new Vector3(L + 2 * WallT, 0.9f, 0.15f), fenceM);
            Cube("FenceS", new Vector3(L / 2f, 0.45f, -Width / 2f - WallT / 2f), new Vector3(L + 2 * WallT, 0.9f, 0.15f), fenceM);

            var bulbM = Mat(Color.white, 0.2f, 0f, null, null, new Color(0.85f, 0.92f, 1f) * 3f);
            int posts = Mathf.Max(1, Mathf.FloorToInt(L / 10f));
            for (int r = 0; r < posts; r++)
            {
                float cx = (r + 0.5f) * L / posts;
                float zSide = (r % 2 == 0) ? (Width / 2f - 0.15f) : (-Width / 2f + 0.15f);
                Cube("Pole" + r, new Vector3(cx, 1.4f, zSide), new Vector3(0.12f, 2.8f, 0.12f), metalM, false);
                Cube("Lantern" + r, new Vector3(cx, 2.85f, zSide), new Vector3(0.32f, 0.22f, 0.32f), bulbM, false);
                NewLight(levelRoot, new Vector3(cx, 2.65f, zSide * 0.7f), new Color(0.8f, 0.9f, 1f), 3.6f, 11f);
            }
        }

        Cube("EndStart", new Vector3(-WallT / 2f, Height / 2f, 0), new Vector3(WallT, Height, Width), isExt ? fenceM : wallM);
        Cube("EndExit", new Vector3(L + WallT / 2f, Height / 2f, 0), new Vector3(WallT, Height, Width), isExt ? fenceM : wallM);

        foreach (var it in d.items)
        {
            switch (it.k)
            {
                case K.Door: BuildDoor(it.x, divM, doorM, metalM); break;
                case K.Crate:
                    for (int i = 0; i < 4; i++)
                        Cube("Caja", new Vector3(it.x, 0.45f, -1.5f + i), new Vector3(1f, 0.9f, 0.98f), crateM);
                    break;
                case K.Guard: AddGuard(it.x, it.a > 0f ? it.a : 2.6f); break;
                case K.Laser: BuildLaser(it, false); break;
                case K.LowLaser: BuildLaser(it, true); break;
                case K.Fan: BuildFan(it); break;
                case K.Flame: BuildFlame(it); break;
                case K.Plate: BuildPlate(it); break;
                case K.Switch: BuildSwitch(it); break;
                case K.Boat: BuildBoat(it); break;
                case K.Puddle: BuildPuddle(it); break;
                case K.Shredder: BuildShredder(it); break;
                case K.Updraft: BuildUpdraft(it); break;
            }
        }

        BuildCollectables(d);

        var exitM = Mat(PEPal.Exit, 0.2f, 0f, null, null, PEPal.Exit * 2.2f);
        Cube("ExitPanel", new Vector3(L - 0.05f, 1.15f, 0), new Vector3(0.05f, 2.3f, 1.3f), exitM, false);
        NewLight(levelRoot, new Vector3(L - 0.8f, 1.4f, 0), PEPal.Exit, 2.5f, 6f);
    }

    void BuildCollectables(LevelDef d)
    {
        float[] sampleXs = { d.len * 0.35f, d.len * 0.75f };
        float[] sampleZs = { -1.2f, 1.2f };
        float[] sampleYs = { 0.5f, 1.8f };

        for (int i = 0; i < 2; i++)
        {
            string key = $"pe_col_{cur}_{i}";
            bool alreadyCollected = PlayerPrefs.GetInt(key, 0) == 1;
            if (alreadyCollected) continue;

            var colObj = new GameObject($"Collectable_{i}");
            colObj.transform.SetParent(levelRoot, false);
            colObj.transform.position = new Vector3(sampleXs[i], sampleYs[i], sampleZs[i]);

            var colMat = Mat(PEPal.CollectableGold, 0.1f, 0.2f, null, null, PEPal.CollectableGold * 2.5f);
            Cube("StarCube", Vector3.zero, new Vector3(0.35f, 0.35f, 0.35f), colMat, false, colObj.transform);
            NewLight(colObj.transform, Vector3.zero, PEPal.CollectableGold, 1.2f, 2.5f);

            collectables.Add(new CollectableItem { root = colObj.transform, id = i, collected = false });
        }
    }

    void BuildPuddle(Item it)
    {
        var h = NewHazard(it);
        h.mat = Mat(PEPal.Water, 0.92f, 0.1f, null, null, PEPal.Water * 0.8f);
        Cube("WaterPuddle", new Vector3(it.x, 0.012f, 0f), new Vector3(1.8f, 0.024f, Width - 0.5f), h.mat, false, h.root);
        h.light = NewLight(h.root, new Vector3(it.x, 0.35f, 0f), new Color(0.3f, 0.7f, 1f), 0.9f, 2.6f);
    }

    void BuildShredder(Item it)
    {
        var h = NewHazard(it);
        var bodyM = Mat(PEPal.Metal * 0.45f, 0.6f, 0.8f);
        var slotM = Mat(PEPal.Danger, 0.2f, 0f, null, null, PEPal.Danger * 2.2f);
        Cube("ShredderBox", new Vector3(it.x, 0.22f, 0f), new Vector3(0.75f, 0.44f, Width - 0.4f), bodyM, true, h.root);
        var blade = Cube("ShredderTeeth", new Vector3(it.x, 0.46f, 0f), new Vector3(0.22f, 0.08f, Width - 0.5f), slotM, false, h.root);
        h.blades = blade.transform;
        h.light = NewLight(h.root, new Vector3(it.x, 0.75f, 0f), PEPal.Danger, 1.1f, 2.5f);
    }

    void BuildUpdraft(Item it)
    {
        var h = NewHazard(it);
        var grateM = Mat(PEPal.Exit * 0.7f, 0.5f, 0.6f, null, null, PEPal.Exit * 0.9f);
        Cube("UpdraftGrate", new Vector3(it.x, 0.015f, 0f), new Vector3(1.6f, 0.03f, Width - 0.6f), grateM, false, h.root);
        h.wind = MakePS("UpdraftWind", h.root, new Vector3(it.x, 0.2f, 0f), 1.1f, 0f, 0.03f, 0f, ParticleSystemShapeType.Box);
        var sh = h.wind.shape; sh.scale = new Vector3(1.4f, 0.2f, Width - 0.8f);
        var vel = h.wind.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.y = new ParticleSystem.MinMaxCurve(3.4f);
        var em = h.wind.emission; em.rateOverTime = 45f;
        h.light = NewLight(h.root, new Vector3(it.x, 0.8f, 0f), PEPal.Exit, 1.2f, 3f);
    }

    void BuildBoat(Item it)
    {
        var b = new BoatObj
        {
            startX = it.x, startZ = 0f,
            rangeZ = it.a != 0f ? it.a : 1.4f,
            speed = it.b > 0f ? it.b : 1.3f,
            t = it.a < 0f ? Mathf.PI : 0f
        };
        var go = new GameObject("Boat");
        go.transform.SetParent(levelRoot, false);
        go.transform.position = new Vector3(it.x, -0.05f, 0f);
        b.root = go.transform;
        b.lastPos = go.transform.position;

        var boatM = Mat(PEPal.BoatWood, 0.35f, 0f, woodTex, new Vector2(1.5f, 1f));
        var deck = Cube("BoatDeck", Vector3.zero, new Vector3(2.2f, 0.22f, 1.3f), boatM, true, b.root);
        deck.transform.localPosition = Vector3.zero;
        boats.Add(b);
    }

    void BuildDoor(float x, Material divM, Material doorM, Material metalM)
    {
        float sideZ = DoorW / 2f + (Width - DoorW) / 4f;
        float sideW = (Width - DoorW) / 2f;
        Cube("DivL", new Vector3(x, Height / 2f, sideZ), new Vector3(WallT, Height, sideW), divM);
        Cube("DivR", new Vector3(x, Height / 2f, -sideZ), new Vector3(WallT, Height, sideW), divM);
        Cube("Lintel", new Vector3(x, DoorH + (Height - DoorH) / 2f, 0), new Vector3(WallT, Height - DoorH, DoorW), divM);
        Cube("Door", new Vector3(x, Gap + (DoorH - Gap) / 2f, 0), new Vector3(0.08f, DoorH - Gap, DoorW - 0.04f), doorM);
        NewLight(levelRoot, new Vector3(x + 0.35f, 0.07f, 0f), PEPal.Accent, 1.6f, 2.6f);
    }

    Hazard NewHazard(Item it)
    {
        var h = new Hazard { k = it.k, x = it.x, a = it.a, b = it.b, c = it.c };
        h.root = new GameObject(it.k.ToString()).transform;
        h.root.SetParent(levelRoot, false);
        h.root.position = new Vector3(it.x, 0f, 0f);
        hazards.Add(h);
        return h;
    }

    void BuildSwitch(Item it)
    {
        var h = NewHazard(it);
        h.mat = Mat(PEPal.Accent, 0.3f, 0.2f, null, null, PEPal.Accent * 1.5f);
        Cube("SwitchPedestal", new Vector3(it.x, 0.06f, 0f), new Vector3(0.8f, 0.12f, 0.8f), h.mat, false, h.root);
        h.light = NewLight(h.root, new Vector3(it.x, 0.5f, 0f), PEPal.Accent, 1.4f, 3f);
    }

    void BuildLaser(Item it, bool low)
    {
        var h = NewHazard(it);
        var glow = Mat(PEPal.Danger, 0.2f, 0f, null, null, new Color(1f, 0.1f, 0.08f) * 3f);
        float[] ys = low ? new[] { 0.12f } : new[] { 1.1f, 1.5f };
        var beams = new List<GameObject>();
        foreach (float y in ys)
            beams.Add(Cube("Beam", new Vector3(it.x, y, 0), new Vector3(0.03f, 0.03f, Width - 0.1f), glow, false, h.root));
        h.beams = beams.ToArray();
        h.light = NewLight(h.root, new Vector3(it.x, low ? 0.3f : 1.3f, 0f), PEPal.Danger, 1.2f, 3f);
        h.src = AddLoop(h.root, PESfx.HumLoop);
        h.loopVol = 0.25f;
        h.active = true;
    }

    void BuildFan(Item it)
    {
        var h = NewHazard(it);
        if (h.a <= 0f) { h.a = 5f; h.b = 2.6f; }
        var dark = Mat(PEPal.Metal * 0.45f, 0.5f, 0.8f);
        Cube("FanHousing", new Vector3(it.x, 1.0f, Width / 2f - 0.12f), new Vector3(0.95f, 0.95f, 0.2f), dark, false, h.root);
        h.blades = new GameObject("Blades").transform;
        h.blades.SetParent(h.root, false);
        h.blades.position = new Vector3(it.x, 1.0f, Width / 2f - 0.26f);
        for (int i = 0; i < 3; i++)
        {
            var b = Cube("Blade", h.blades.position, new Vector3(0.8f, 0.12f, 0.03f), dark, false, h.blades);
            b.transform.localRotation = Quaternion.Euler(0f, 0f, i * 60f);
        }
        h.wind = MakePS("Wind", h.root, new Vector3(it.x, 1f, 0f), 1.0f, 0f, 0.02f, 0f, ParticleSystemShapeType.Box);
        var sh = h.wind.shape; sh.scale = new Vector3(3.2f, 1.6f, 3.4f);
        var vel = h.wind.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-3f);
        h.src = AddLoop(h.root, PESfx.FanLoop);
        h.loopVol = 0.5f;
    }

    void BuildFlame(Item it)
    {
        var h = NewHazard(it);
        if (h.a <= 0f) { h.a = 3.4f; h.b = 1.2f; }
        var fire = Mat(new Color(1f, 0.5f, 0.1f), 0.1f, 0f, null, null, new Color(1f, 0.45f, 0.08f) * 3.5f);
        var fl = new List<GameObject>();
        for (int i = 0; i < 7; i++)
        {
            var f = Cube("Flame", new Vector3(it.x, 0.3f, -1.5f + i * 0.5f), new Vector3(0.3f, 0.6f, 0.3f), fire, false, h.root);
            f.SetActive(false);
            fl.Add(f);
        }
        h.flames = fl.ToArray();
        h.light = NewLight(h.root, new Vector3(it.x, 0.6f, 0f), new Color(1f, 0.5f, 0.15f), 0f, 4f);
        h.src = AddLoop(h.root, PESfx.FlameLoop);
        h.loopVol = 0.5f;
    }

    void BuildPlate(Item it)
    {
        var h = NewHazard(it);
        h.mat = Mat(PEPal.Danger * 0.6f, 0.3f, 0f, null, null, PEPal.Danger * 1.2f);
        Cube("Plate", new Vector3(it.x, 0.0125f, 0f), new Vector3(1.6f, 0.025f, Width - 0.3f), h.mat, false, h.root);
        h.light = NewLight(h.root, new Vector3(it.x, 0.4f, 0f), PEPal.Danger, 0.8f, 2.5f);
    }

    void AddGuard(float cx, float range)
    {
        var g = new Guard { cx = cx, range = range };
        g.root = new GameObject("Guard").transform;
        g.root.SetParent(levelRoot, false);
        g.root.position = new Vector3(cx, 0f, 0.3f);
        g.body = Mannequin.Build("Body", g.root, PEPal.Uniform, PEPal.Uniform * 0.8f, PEPal.Skin, PEPal.Hair);

        var beam = new GameObject("Flashlight").AddComponent<Light>();
        beam.transform.SetParent(g.body.root, false);
        beam.transform.localPosition = new Vector3(0.18f, 1.45f, 0.3f);
        beam.transform.localRotation = Quaternion.Euler(8f, 0f, 0f);
        beam.type = LightType.Spot;
        beam.spotAngle = 48f;
        beam.range = 8f;
        beam.intensity = 14f;
        beam.color = new Color(1f, 0.95f, 0.8f);
        guards.Add(g);
    }

    void BuildPlayer()
    {
        var go = new GameObject("Player");
        playerT = go.transform;
        playerT.position = new Vector3(2f, 0.05f, 0f);

        rb = go.AddComponent<Rigidbody>();
        rb.mass = 70f;
        rb.constraints = RigidbodyConstraints.FreezeRotation;
        rb.interpolation = RigidbodyInterpolation.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        var slick = new PhysicsMaterial("Slick")
        {
            dynamicFriction = 0f, staticFriction = 0f, bounciness = 0f,
            frictionCombine = PhysicsMaterialCombine.Minimum
        };

        humanCol = go.AddComponent<CapsuleCollider>();
        humanCol.center = new Vector3(0, 0.9f, 0);
        humanCol.height = 1.8f;
        humanCol.radius = 0.3f;
        humanCol.sharedMaterial = slick;

        paperCol = go.AddComponent<BoxCollider>();
        paperCol.center = new Vector3(0, 0.05f, 0);
        paperCol.size = new Vector3(PaperW, 0.1f, PaperW);
        paperCol.sharedMaterial = slick;
        paperCol.enabled = false;

        visual = new GameObject("Visual").transform;
        visual.SetParent(playerT, false);
        hero = Mannequin.Build("Hero", visual, PEPal.HeroShirt, PEPal.HeroPants, PEPal.Skin, PEPal.Hair);
        BuildPaperForm(visual);
        BuildAirplaneForm(visual);
    }

    void BuildPaperForm(Transform parent)
    {
        paperObj = new GameObject("PaperForm");
        paperObj.transform.SetParent(parent, false);

        const int cols = 8, rows = 16;
        paperBase = new Vector3[(cols + 1) * (rows + 1)];
        paperVerts = new Vector3[paperBase.Length];
        var uv = new Vector2[paperBase.Length];
        for (int r = 0; r <= rows; r++)
            for (int c = 0; c <= cols; c++)
            {
                int i = r * (cols + 1) + c;
                paperBase[i] = new Vector3((c / (float)cols - 0.5f) * PaperW, 0f, (r / (float)rows - 0.5f) * PaperLen);
                uv[i] = new Vector2(c / (float)cols, r / (float)rows);
            }
        var tris = new List<int>();
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
            {
                int i = r * (cols + 1) + c;
                tris.AddRange(new[] { i, i + cols + 1, i + 1, i + 1, i + cols + 1, i + cols + 2 });
            }

        paperMesh = new Mesh { name = "PaperPerson" };
        paperMesh.MarkDynamic();
        paperMesh.vertices = paperBase;
        paperMesh.uv = uv;
        paperMesh.triangles = tris.ToArray();
        paperMesh.RecalculateNormals();

        paperObj.AddComponent<MeshFilter>().sharedMesh = paperMesh;
        var mr = paperObj.AddComponent<MeshRenderer>();
        if (paperTexture == null) paperTexture = PaperTex();
        var m = Mat(Color.white, 0.15f, 0f, paperTexture);
        m.SetFloat("_AlphaClip", 1f);
        m.SetFloat("_Cutoff", 0.5f);
        m.SetFloat("_Cull", 0f);
        m.EnableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)RenderQueue.AlphaTest;
        mr.sharedMaterial = m;
    }

    void BuildAirplaneForm(Transform parent)
    {
        planeObj = new GameObject("PaperAirplane");
        planeObj.transform.SetParent(parent, false);
        planeObj.transform.localPosition = new Vector3(0f, 0.25f, 0f);

        var mesh = new Mesh { name = "PaperPlaneMesh" };
        mesh.vertices = new Vector3[]
        {
            new Vector3(0f, 0.05f, 0.55f),
            new Vector3(0f, 0.05f, -0.45f),
            new Vector3(-0.48f, 0.09f, -0.45f),
            new Vector3(0.48f, 0.09f, -0.45f),
            new Vector3(0f, -0.12f, -0.45f)
        };
        mesh.triangles = new int[] { 0, 2, 1, 0, 1, 2, 0, 1, 3, 0, 3, 1, 0, 1, 4, 0, 4, 1 };
        mesh.RecalculateNormals();

        planeObj.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = planeObj.AddComponent<MeshRenderer>();
        var mat = Mat(PEPal.Paper, 0.2f, 0f, null, null, PEPal.Paper * 0.15f);
        mat.SetFloat("_Cull", 0f);
        mr.sharedMaterial = mat;
        planeObj.SetActive(false);
    }

    void SetForm(Form nextForm, bool playFx = true)
    {
        playerForm = nextForm;
        bool isHuman = (nextForm == Form.Human);
        humanCol.enabled = isHuman;
        paperCol.enabled = !isHuman;

        hero.root.gameObject.SetActive(nextForm == Form.Human);
        paperObj.SetActive(nextForm == Form.Sheet);
        planeObj.SetActive(nextForm == Form.Plane);
        pulse = 1f;

        if (playFx)
        {
            PlaySfx(nextForm == Form.Human ? PESfx.Unrustle : PESfx.Rustle, 0.75f);
            Burst(playerT.position + Vector3.up * 0.5f, PEPal.Paper, 14);
        }
    }

    bool CanStand()
    {
        var p = playerT.position;
        var hits = Physics.OverlapCapsule(p + Vector3.up * 0.34f, p + Vector3.up * 1.46f, 0.27f, ~0, QueryTriggerInteraction.Ignore);
        foreach (var h in hits) if (h.attachedRigidbody != rb) return false;
        return true;
    }

    bool Grounded()
    {
        return Physics.Raycast(playerT.position + Vector3.up * 0.12f, Vector3.down, 0.26f, ~0, QueryTriggerInteraction.Ignore);
    }

    void StartEndingCutscene()
    {
        if (levelRoot != null) DestroyImmediate(levelRoot.gameObject);
        if (playerT != null) DestroyImmediate(playerT.gameObject);
        guards.Clear();
        hazards.Clear();
        boats.Clear();
        collectables.Clear();
        pits.Clear();

        mode = Mode.Cutscene;
        cutsceneTime = 0f;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        levelRoot = new GameObject("EndingRoom").transform;
        cam.backgroundColor = PEPal.Shadow;
        RenderSettings.fogColor = PEPal.Shadow;

        var floorM = Mat(PEPal.Floor, 0.45f, 0f, woodTex, new Vector2(4f, 4f));
        var wallM = Mat(PEPal.Wall, 0.15f, 0f, plasterTex, new Vector2(3f, 2f));
        var deskM = Mat(PEPal.Door, 0.35f, 0f, woodTex, new Vector2(1.5f, 1f));
        var metalM = Mat(PEPal.Metal * 0.35f, 0.6f, 0.8f);
        var screenM = Mat(PEPal.Exit, 0.1f, 0f, null, null, PEPal.Accent * 1.8f);

        Cube("RoomFloor", new Vector3(0, -0.25f, 0), new Vector3(8f, 0.5f, 8f), floorM);
        Cube("RoomWallFront", new Vector3(0, 1.75f, 3.5f), new Vector3(8f, 3.5f, 0.3f), wallM);
        Cube("RoomWallLeft", new Vector3(-3.8f, 1.75f, 0), new Vector3(0.3f, 3.5f, 8f), wallM);
        Cube("RoomWallRight", new Vector3(3.8f, 1.75f, 0), new Vector3(0.3f, 3.5f, 8f), wallM);

        Cube("DeskTop", new Vector3(0f, 0.78f, 2.5f), new Vector3(2.2f, 0.08f, 1.0f), deskM);
        Cube("DeskLegL", new Vector3(-0.95f, 0.39f, 2.5f), new Vector3(0.1f, 0.78f, 0.85f), deskM);
        Cube("DeskLegR", new Vector3(0.95f, 0.39f, 2.5f), new Vector3(0.1f, 0.78f, 0.85f), deskM);

        Cube("MonitorStand", new Vector3(0f, 0.88f, 2.75f), new Vector3(0.25f, 0.14f, 0.2f), metalM);
        Cube("MonitorFrame", new Vector3(0f, 1.25f, 2.75f), new Vector3(1.15f, 0.68f, 0.07f), metalM);
        Cube("MonitorScreen", new Vector3(0f, 1.25f, 2.70f), new Vector3(1.04f, 0.58f, 0.02f), screenM, false);
        Cube("Keyboard", new Vector3(0f, 0.83f, 2.32f), new Vector3(0.48f, 0.03f, 0.18f), metalM);

        Cube("ChairSeat", new Vector3(0f, 0.48f, 1.55f), new Vector3(0.55f, 0.08f, 0.55f), metalM);
        Cube("ChairBack", new Vector3(0f, 0.85f, 1.30f), new Vector3(0.52f, 0.65f, 0.08f), metalM);

        NewLight(levelRoot, new Vector3(-1.5f, 2.6f, 1.2f), new Color(1f, 0.85f, 0.6f), 3.2f, 9f);
        NewLight(levelRoot, new Vector3(0f, 1.3f, 2.3f), PEPal.Accent, 1.6f, 3.5f);

        var hGo = new GameObject("CutsceneHero");
        hGo.transform.SetParent(levelRoot, false);
        hGo.transform.position = new Vector3(-2.2f, 0f, -1.2f);
        cutsceneHeroRoot = hGo.transform;
        cutsceneHero = Mannequin.Build("HeroHome", cutsceneHeroRoot, PEPal.HeroShirt, PEPal.HeroPants, PEPal.Skin, PEPal.Hair);

        PlaySfx(PESfx.Win, 1f, 0f);
        Confetti(new Vector3(0f, 1.5f, 2.2f));
    }

    void UpdateCutscene(float dt)
    {
        cutsceneTime += dt;
        Vector3 seatPos = new Vector3(0f, 0f, 1.62f);
        if (cutsceneTime < 4.0f)
        {
            Vector3 toSeat = seatPos - cutsceneHeroRoot.position;
            toSeat.y = 0f;
            if (toSeat.magnitude > 0.1f)
            {
                cutsceneHeroRoot.position += toSeat.normalized * 1.4f * dt;
                cutsceneHeroRoot.rotation = Quaternion.Slerp(cutsceneHeroRoot.rotation, Quaternion.LookRotation(toSeat.normalized), dt * 6f);
                cutsceneHero.Animate(0.7f, Time.time, 5f);
            }
            else cutsceneHero.Animate(0f, Time.time, 0f);

            cam.transform.position = Vector3.Lerp(cam.transform.position, new Vector3(-1.8f, 1.8f, -1.6f), dt * 3f);
            cam.transform.LookAt(new Vector3(0f, 1.1f, 2.4f));
        }
        else if (cutsceneTime < 11.5f)
        {
            cutsceneHeroRoot.position = Vector3.Lerp(cutsceneHeroRoot.position, new Vector3(0f, -0.15f, 1.68f), dt * 5f);
            cutsceneHeroRoot.rotation = Quaternion.Slerp(cutsceneHeroRoot.rotation, Quaternion.identity, dt * 6f);
            cutsceneHero.Animate(0f, Time.time, 0f);
            cutsceneHero.armL.localRotation = Quaternion.Euler(-55f, 10f, 0f);
            cutsceneHero.armR.localRotation = Quaternion.Euler(-55f, -10f, 0f);

            float p = Mathf.Clamp01((cutsceneTime - 4.0f) / 7.0f);
            cam.transform.position = Vector3.Lerp(new Vector3(0.95f, 1.45f, 1.15f), new Vector3(0f, 1.25f, 2.02f), p);
            cam.transform.LookAt(new Vector3(0f, 1.25f, 2.70f));
        }
        else EnterTitle();
    }

    void EnterTitle()
    {
        BuildScene(0);
        mode = Mode.Title;
        endlessStreak = 0;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void BeginLevel(int index)
    {
        BuildScene(index);
        mode = Mode.Playing;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Pause()
    {
        mode = Mode.Paused;
        Time.timeScale = 0f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        SaveLocalProgress();
    }

    void Resume()
    {
        mode = Mode.Playing;
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    void Die(string why, bool burn)
    {
        if (mode != Mode.Playing) return;
        mode = Mode.Ended;
        won = false;
        endMessage = gameMode == GameMode.Endless ? $"{why} (Racha: {endlessStreak})" : why;
        endlessStreak = 0;
        Burst(playerT.position + Vector3.up * 0.5f, burn ? PEPal.Accent : PEPal.Danger, 30);
        PlaySfx(burn ? PESfx.Burn : PESfx.Zap, 1f);
        PlaySfx(PESfx.Lose, 0.8f, 0f);
        shake = 0.5f;
        Flash(PEPal.Danger, 0.5f);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Win()
    {
        if (gameMode == GameMode.Endless)
        {
            endlessStreak++;
            PlaySfx(PESfx.Win, 0.9f, 0.05f);
            int nextRand = Random.Range(0, levels.Count);
            pendingLevel = nextRand;
            Say($"¡Nivel infinito #{endlessStreak} completado!", 2f);
            return;
        }

        float timeSpent = (gameMode == GameMode.TimeAttack ? def.time * 0.5f : def.time) - timeLeft;
        float prevBest = PlayerPrefs.GetFloat($"pe_best_time_{cur}", 99999f);
        if (timeSpent < prevBest)
        {
            PlayerPrefs.SetFloat($"pe_best_time_{cur}", timeSpent);
        }

        if (cur == levels.Count - 1)
        {
            PlayerPrefs.SetInt("pe_stars_" + cur, 3);
            SaveLocalProgress();
            StartEndingCutscene();
            return;
        }

        mode = Mode.Ended;
        won = true;
        float ratio = timeLeft / def.time;
        stars = ratio > 0.5f ? 3 : (ratio > 0.25f ? 2 : 1);
        endMessage = currentLang == Lang.Ca ? "Nivell superat!" : (currentLang == Lang.En ? "Level Cleared!" : "¡Nivel superado!");
        if (stars > PlayerPrefs.GetInt("pe_stars_" + cur, 0)) PlayerPrefs.SetInt("pe_stars_" + cur, stars);
        unlockedMax = Mathf.Max(unlockedMax, Mathf.Min(cur + 1, levels.Count - 1));
        SaveLocalProgress();
        PlaySfx(PESfx.Win, 1f, 0f);
        Confetti(playerT.position + Vector3.up * 0.5f);
        Flash(PEPal.Exit, 0.45f);
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Update()
    {
        float dt = Time.deltaTime, udt = Time.unscaledDeltaTime;
        touch.Poll(mode == Mode.Playing);

        if (mode == Mode.Playing)
        {
            totalTimePlayed += dt;
        }

        if (pendingLevel != -2)
        {
            int p = pendingLevel;
            pendingLevel = -2;
            if (p == -3) StartEndingCutscene();
            else if (p < 0) EnterTitle();
            else BeginLevel(p);
        }

        fadeA = Mathf.MoveTowards(fadeA, 0f, udt * 2.5f);
        flashA = Mathf.MoveTowards(flashA, 0f, udt * 2.5f);
        shake = Mathf.MoveTowards(shake, 0f, udt * 1.5f);
        if (tempTimer > 0f) tempTimer -= udt;
        UpdateAudioGain();

        if (mode == Mode.Cutscene) { UpdateCutscene(dt); return; }
        if (mode == Mode.Paused) { if (PausePressed()) Resume(); return; }

        UpdateGuards(dt);
        UpdateBoats(dt);
        foreach (var h in hazards) TickHazard(h, dt);
        CheckCollectables();

        if (mode == Mode.Title || mode == Mode.Leaderboard) { hero.Animate(0f, Time.time, 0f); return; }
        if (mode == Mode.Ended)
        {
            if (RestartPressed()) pendingLevel = cur;
            return;
        }

        if (PausePressed() || touch.pause) { Pause(); return; }
        if (RestartPressed()) { pendingLevel = cur; return; }

        var look = (touch.MouseSim ? Vector2.zero : LookDelta()) + touch.look;
        yaw += look.x;
        pitch = Mathf.Clamp(pitch - look.y, -5f, 55f);

        timeLeft -= dt;
        if (timeLeft <= 0f) { Die("¡Se acabó el tiempo!", false); return; }

        if (playerT.position.y < -0.25f)
        {
            Die("¡Has caído al agua!", false);
            return;
        }

        moveIn = touch.move.sqrMagnitude > 0.0001f ? touch.move : MoveInput();
        if (JumpPressed() || touch.jump) jumpReq = true;
        if (FoldPressed() || touch.fold) foldReq = true;
        if (PlanePressed() || touch.plane) planeReq = true;

        if (foldReq)
        {
            foldReq = false;
            if (playerForm != Form.Sheet) SetForm(Form.Sheet);
            else if (CanStand()) SetForm(Form.Human);
            else Say("No hay espacio para desplegarte", 1.5f);
        }

        if (planeReq)
        {
            planeReq = false;
            if (playerForm != Form.Plane)
            {
                if (planeEnergy > 0.35f)
                {
                    SetForm(Form.Plane);
                    if (Grounded())
                    {
                        rb.linearVelocity = new Vector3(rb.linearVelocity.x, 3.8f, rb.linearVelocity.z);
                    }
                }
                else Say("¡Sin energía de vuelo! Toca el suelo para recargar.", 1.4f);
            }
            else if (CanStand()) SetForm(Form.Human);
            else SetForm(Form.Sheet);
        }

        bool grounded = Grounded();
        if (playerForm == Form.Plane)
        {
            if (IsInUpdraft())
                planeEnergy = Mathf.Min(PlaneMaxEnergy, planeEnergy + dt * 1.8f);
            else
                planeEnergy -= dt;

            if (planeEnergy <= 0f || (grounded && rb.linearVelocity.y <= 0.05f))
            {
                planeEnergy = Mathf.Max(0f, planeEnergy);
                SetForm(Form.Sheet);
            }
        }
        else if (grounded)
        {
            planeEnergy = Mathf.Min(PlaneMaxEnergy, planeEnergy + dt * 2.5f);
        }

        visual.rotation = Quaternion.Slerp(visual.rotation, Quaternion.LookRotation(facing), 1f - Mathf.Exp(-14f * dt));
        pulse = Mathf.MoveTowards(pulse, 0f, dt * 5f);
        squash = Mathf.MoveTowards(squash, 0f, dt * 8f);
        visual.localScale = new Vector3(1f + pulse * 0.18f + squash * 0.1f, 1f + pulse * 0.18f - squash * 0.15f, 1f + pulse * 0.18f + squash * 0.1f);

        if (playerForm == Form.Sheet) UpdatePaperMesh(Time.time);
        else if (playerForm == Form.Plane)
        {
            float bank = Mathf.Sin(Time.time * 4f) * 8f;
            planeObj.transform.localRotation = Quaternion.Euler(18f, 0f, bank);
        }
        else hero.Animate(speedN, Time.time, 8f);

        if (!wasGrounded && grounded && playerForm == Form.Human)
        {
            squash = 1f;
            PlaySfx(PESfx.Land, 0.7f);
            Burst(playerT.position + Vector3.up * 0.05f, PEPal.Floor, 5);
        }
        wasGrounded = grounded;

        UpdateAlert(dt);
        if (mode != Mode.Playing) return;
        CheckHazards();
        if (mode != Mode.Playing) return;
        if (playerT.position.x > def.len - 1.8f) Win();
    }

    void CheckCollectables()
    {
        if (playerT == null) return;
        foreach (var col in collectables)
        {
            if (col.collected) continue;
            if (col.root != null)
            {
                col.root.Rotate(0f, 60f * Time.deltaTime, 0f);
                if ((playerT.position - col.root.position).magnitude < 0.95f)
                {
                    col.collected = true;
                    totalCollectablesFound++;
                    PlayerPrefs.SetInt($"pe_col_{cur}_{col.id}", 1);
                    PlayerPrefs.SetInt("pe_collectables_total", totalCollectablesFound);
                    PlayerPrefs.Save();

                    PlaySfx(PESfx.Collect, 1f);
                    Burst(col.root.position, PEPal.CollectableGold, 12);
                    Destroy(col.root.gameObject);
                    Say("¡Coleccionable encontrado!", 1.5f);
                }
            }
        }
    }

    void FixedUpdate()
    {
        if (rb == null || mode == Mode.Cutscene) return;
        if (mode != Mode.Playing)
        {
            rb.linearVelocity = new Vector3(0f, rb.linearVelocity.y, 0f);
            windApplied = Vector3.zero;
            return;
        }

        Vector3 fwd = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
        Vector3 right = Quaternion.Euler(0f, yaw, 0f) * Vector3.right;
        Vector3 wish = fwd * moveIn.y + right * moveIn.x;
        if (wish.sqrMagnitude > 1f) wish.Normalize();

        float max = playerForm == Form.Human ? HumanSpeed : (playerForm == Form.Plane ? PlaneSpeed : PaperSpeed);
        var vel = rb.linearVelocity;
        var own = new Vector3(vel.x, 0f, vel.z) - windApplied;

        if (playerForm == Form.Plane)
        {
            Vector3 glideDir = wish.sqrMagnitude > 0.05f ? wish : facing;
            own = Vector3.MoveTowards(own, glideDir.normalized * PlaneSpeed, 10f * Time.fixedDeltaTime);
        }
        else
        {
            own = Vector3.MoveTowards(own, wish * max, (playerForm == Form.Sheet ? 12f : 30f) * Time.fixedDeltaTime);
        }

        var wind = new Vector3(WindX(), 0f, 0f);
        windApplied = wind;

        float vy = vel.y;
        if (jumpReq && playerForm == Form.Human && Grounded())
        {
            vy = JumpSpeed;
            PlaySfx(PESfx.Jump, 0.6f);
        }
        else if (playerForm == Form.Plane)
        {
            bool inUpdraft = IsInUpdraft();
            float targetSink = inUpdraft ? 2.6f : -1.55f;
            vy = Mathf.MoveTowards(vy, targetSink, 18f * Time.fixedDeltaTime);
        }
        else if (vy < 0f) vy += Physics.gravity.y * Time.fixedDeltaTime;
        jumpReq = false;

        Vector3 boatDelta = Vector3.zero;
        if (Grounded())
        {
            foreach (var b in boats)
            {
                if (Mathf.Abs(playerT.position.x - b.root.position.x) < 1.25f &&
                    Mathf.Abs(playerT.position.z - b.root.position.z) < 0.8f &&
                    playerT.position.y >= 0f && playerT.position.y < 0.5f)
                {
                    boatDelta = (b.root.position - b.lastPos) / Time.fixedDeltaTime;
                    break;
                }
            }
        }

        var total = own + wind + new Vector3(boatDelta.x, 0f, boatDelta.z);
        rb.linearVelocity = new Vector3(total.x, vy, total.z);
        if (wish.sqrMagnitude > 0.01f) facing = wish.normalized;
        speedN = own.magnitude / HumanSpeed;
    }

    bool IsInUpdraft()
    {
        foreach (var h in hazards)
            if (h.k == K.Updraft && Mathf.Abs(playerT.position.x - h.x) < 1.1f)
                return true;
        return false;
    }

    void UpdateBoats(float dt)
    {
        foreach (var b in boats)
        {
            b.lastPos = b.root.position;
            b.t += dt * b.speed;
            float z = Mathf.Sin(b.t) * b.rangeZ;
            b.root.position = new Vector3(b.startX, -0.05f, z);
        }
    }

    float WindX()
    {
        float w = 0f;
        foreach (var h in hazards)
            if (h.k == K.Fan && h.active && Mathf.Abs(playerT.position.x - h.x) < 1.8f)
                w -= (playerForm == Form.Human) ? 0.5f : 3.6f;
        return w;
    }

    void UpdatePaperMesh(float t)
    {
        float s = Mathf.Clamp01(new Vector2(rb.linearVelocity.x, rb.linearVelocity.z).magnitude / PaperSpeed);
        for (int i = 0; i < paperBase.Length; i++)
        {
            var b = paperBase[i];
            float wave = Mathf.Sin(b.z * 10f - t * 9f) * 0.012f * (0.3f + s);
            paperVerts[i] = new Vector3(b.x, 0.02f + wave, b.z);
        }
        paperMesh.vertices = paperVerts;
        paperMesh.RecalculateNormals();
    }

    void UpdateGuards(float dt)
    {
        foreach (var g in guards)
        {
            if (g.pause > 0f) g.pause -= dt;
            else
            {
                var p = g.root.position;
                p.x += g.dir * g.speed * dt;
                if (p.x > g.cx + g.range) { p.x = g.cx + g.range; g.dir = -1f; g.pause = 0.9f; }
                if (p.x < g.cx - g.range) { p.x = g.cx - g.range; g.dir = 1f; g.pause = 0.9f; }
                g.root.position = p;
            }
            var target = Quaternion.Euler(0f, g.dir > 0 ? 90f : -90f, 0f);
            g.root.rotation = Quaternion.Slerp(g.root.rotation, target, 1f - Mathf.Exp(-6f * dt));
            g.body.Animate(g.pause > 0f ? 0f : 0.55f, Time.time + g.cx, 4f);
        }
    }

    void TickHazard(Hazard h, float dt)
    {
        h.t += dt;
        float target = 0f;
        switch (h.k)
        {
            case K.Shredder:
                if (h.blades != null) h.blades.Rotate(360f * dt, 0f, 0f);
                break;
            case K.Laser:
            case K.LowLaser:
            {
                if (h.triggered)
                {
                    if (h.active)
                    {
                        h.active = false;
                        foreach (var b in h.beams) b.SetActive(false);
                        h.light.enabled = false;
                    }
                    break;
                }
                bool on = h.a <= 0f || ((h.t + h.c) % h.a) < h.b;
                if (on != h.active)
                {
                    h.active = on;
                    foreach (var b in h.beams) b.SetActive(on);
                    h.light.enabled = on;
                }
                target = on ? h.loopVol : 0f;
                break;
            }
            case K.Fan:
            {
                bool on = ((h.t + h.c) % h.a) < h.b;
                h.active = on;
                h.blades.Rotate(0f, 0f, (on ? 720f : 90f) * dt);
                var em = h.wind.emission;
                em.rateOverTime = on ? 60f : 0f;
                target = on ? h.loopVol : 0f;
                break;
            }
            case K.Flame:
            {
                float p = (h.t + h.c) % h.a;
                bool on = p >= h.a - h.b;
                h.active = on;
                for (int i = 0; i < h.flames.Length; i++)
                {
                    if (h.flames[i].activeSelf != on) h.flames[i].SetActive(on);
                    if (on)
                    {
                        float sy = 0.45f + 0.4f * Mathf.PerlinNoise(h.t * 8f + i * 3.1f, 0.5f);
                        h.flames[i].transform.localScale = new Vector3(0.3f, sy, 0.3f);
                        h.flames[i].transform.position = new Vector3(h.x, sy / 2f, -1.5f + i * 0.5f);
                    }
                }
                h.light.intensity = on ? 3.5f : 0f;
                target = on ? h.loopVol : 0f;
                break;
            }
        }
        if (h.src != null) h.src.volume = Mathf.MoveTowards(h.src.volume, target * sfxVol, dt * 3f);
    }

    void CheckHazards()
    {
        var p = playerT.position;
        float foot = p.y;
        bool isLowPaper = (playerForm == Form.Sheet);

        foreach (var h in hazards)
        {
            float dx = Mathf.Abs(p.x - h.x);
            switch (h.k)
            {
                case K.Puddle:
                    if (playerForm != Form.Human && dx < 0.85f && foot < 0.14f)
                        Die("¡El agua del charco ha empapado el papel!", false);
                    break;
                case K.Shredder:
                    if (playerForm != Form.Human && dx < 0.55f && foot < 0.65f)
                        Die("¡La trituradora ha hecho trizas el papel!", false);
                    break;
                case K.Switch:
                    if (!h.triggered && dx < 0.7f)
                    {
                        h.triggered = true;
                        PlaySfx(PESfx.Click, 1f);
                        h.mat.SetColor("_BaseColor", PEPal.Exit);
                        h.mat.SetColor("_EmissionColor", PEPal.Exit * 2f);
                        Say("¡Interruptor activado! Láseres desactivados.", 2f);
                        foreach (var other in hazards)
                            if (other.k == K.Laser || other.k == K.LowLaser) other.triggered = true;
                    }
                    break;
                case K.Laser:
                    if (h.active && !isLowPaper && dx < 0.33f) Die("El láser te ha detectado", false);
                    break;
                case K.LowLaser:
                    if (h.active && dx < 0.3f && foot < 0.16f) Die("Te ha tocado el láser bajo", playerForm != Form.Human);
                    break;
                case K.Flame:
                    if (h.active && dx < 0.7f && foot < 0.55f) Die("Las llamas te han alcanzado", true);
                    break;
                case K.Plate:
                    if (playerForm == Form.Human && dx < 0.8f && foot < 0.25f)
                    {
                        PlaySfx(PESfx.Alarm, 1f, 0f);
                        Die("¡Alarma activada!", false);
                    }
                    break;
            }
            if (mode != Mode.Playing) return;
        }
    }

    void UpdateAlert(float dt)
    {
        bool seen = false;
        if (playerForm == Form.Human)
        {
            Vector3 chest = playerT.position + Vector3.up * 1.2f;
            foreach (var g in guards)
            {
                Vector3 head = g.root.position + Vector3.up * 1.6f;
                Vector3 to = chest - head;
                float dist = to.magnitude;
                Vector3 gForward = g.root.rotation * Vector3.forward;
                if (dist < 7.5f && Vector3.Angle(gForward, to) < 25f &&
                    !Physics.Raycast(head, to / dist, Mathf.Max(0.1f, dist - 0.4f), ~0, QueryTriggerInteraction.Ignore))
                { seen = true; break; }
            }
        }
        float rate = gameMode == GameMode.Hardcore ? 99f : 1.4f;
        alert = Mathf.Clamp01(alert + (seen ? rate : -0.7f) * dt);
        if (alert >= 1f)
        {
            PlaySfx(PESfx.Alarm, 1f, 0f);
            Die("¡Un guardia te ha visto!", false);
        }
    }

    void LateUpdate()
    {
        if (cam == null || mode == Mode.Paused || mode == Mode.Cutscene) return;
        if (playerT == null) return;
        float dt = Time.deltaTime;

        if (mode == Mode.Title || mode == Mode.Leaderboard)
        {
            float t = Time.unscaledTime;
            Vector3 pos = new Vector3(0.2f + Mathf.Sin(t * 0.2f) * 0.3f, 1.7f, 0.9f + Mathf.Sin(t * 0.15f) * 0.5f);
            camBase = Vector3.Lerp(camBase, pos, 1f - Mathf.Exp(-3f * Time.unscaledDeltaTime));
            cam.transform.position = camBase;
            cam.transform.rotation = Quaternion.LookRotation(new Vector3(14f, 1.2f, 0f) - camBase);
            return;
        }

        var rot = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 focus = playerT.position + Vector3.up * (playerForm == Form.Human ? 1.45f : 0.6f);
        Vector3 origin = focus + rot * Vector3.right * 0.45f;
        Vector3 back = -(rot * Vector3.forward);

        camDist = Mathf.Lerp(camDist, playerForm == Form.Plane ? 3.8f : (playerForm == Form.Sheet ? 2.4f : 3.2f), 1f - Mathf.Exp(-6f * dt));
        float d = camDist;
        if (Physics.SphereCast(origin, 0.2f, back, out var hit, camDist, ~0, QueryTriggerInteraction.Ignore))
            d = Mathf.Max(0.6f, hit.distance - 0.05f);

        camBase = Vector3.SmoothDamp(camBase, origin + back * d, ref camVel, 0.06f);
        cam.transform.position = camBase + Random.insideUnitSphere * (shake * 0.12f);
        cam.transform.rotation = rot;
    }

    void Fill(Rect r, Color c)
    {
        var old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
        GUI.color = old;
    }

    string StarsText(int i)
    {
        int st = PlayerPrefs.GetInt("pe_stars_" + i, 0);
        float bestT = PlayerPrefs.GetFloat($"pe_best_time_{i}", 99999f);
        string timeStr = bestT < 9999f ? $"{bestT:F1}s" : "--";
        return new string('*', st) + new string('-', 3 - st) + $" ({timeStr})";
    }

    string LevelLabel(int i)
    {
        string tag = i < TutorialCount ? "Tut " + (i + 1) : "Niv " + (i + 1);
        return tag + " · " + levels[i].GetName() + "\n" + StarsText(i);
    }

    string ModeLabel()
    {
        switch (gameMode)
        {
            case GameMode.TimeAttack: return T("mode_time");
            case GameMode.Hardcore: return T("mode_hardcore");
            case GameMode.Endless: return T("mode_endless");
            default: return T("mode_normal");
        }
    }

    void OnGUI()
    {
        float s = Screen.height / 720f;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1f));
        float W = Screen.width / s, H = 720f;

        var big = new GUIStyle(GUI.skin.label) { fontSize = 22, fontStyle = FontStyle.Bold };
        big.normal.textColor = Color.white;
        var small = new GUIStyle(GUI.skin.label) { fontSize = 15 };
        small.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
        var title = new GUIStyle(big) { fontSize = 62, alignment = TextAnchor.MiddleCenter };
        title.normal.textColor = PEPal.Accent;
        var center = new GUIStyle(big) { alignment = TextAnchor.MiddleCenter, fontSize = 36 };
        var centerSmall = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = 19 };
        var hintStyle = new GUIStyle(small) { alignment = TextAnchor.MiddleCenter, fontSize = 20, wordWrap = true };
        var btn = new GUIStyle(GUI.skin.button) { fontSize = 14, wordWrap = true };
        var dim = new Color(PEPal.Shadow.r, PEPal.Shadow.g, PEPal.Shadow.b, 0.6f);

        if (mode == Mode.Cutscene)
        {
            Fill(new Rect(0, 0, W, 65f), Color.black);
            Fill(new Rect(0, H - 95f, W, 95f), Color.black);
            string sub = cutsceneTime < 4.5f ? T("ending_sub1") : T("ending_sub2");
            GUI.Label(new Rect(40, H - 85f, W - 80f, 75f), sub, hintStyle);
            if (cutsceneTime > 6.5f)
            {
                float alpha = Mathf.Clamp01((cutsceneTime - 6.5f) / 2f);
                var oldC = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUI.Label(new Rect(0, H / 2f - 40f, W, 80f), T("title"), title);
                GUI.color = oldC;
            }
            return;
        }

        if (mode == Mode.Leaderboard)
        {
            Fill(new Rect(0, 0, W, H), new Color(dim.r, dim.g, dim.b, 0.85f));
            GUI.Label(new Rect(0, 20, W, 60), T("leaderboard"), title);

            if (GUI.Button(new Rect(20, 20, 110, 36), T("back"), btn))
            {
                PlaySfx(PESfx.Click);
                mode = Mode.Title;
            }

            int perPage = 12;
            int totalPages = Mathf.CeilToInt(levels.Count / (float)perPage);
            float tabW = 100f, tabGap = 6f;
            float tabsStartX = (W - (totalPages * tabW + (totalPages - 1) * tabGap)) / 2f;
            for (int p = 0; p < totalPages; p++)
            {
                int from = p * perPage + 1;
                int to = Mathf.Min((p + 1) * perPage, levels.Count);
                GUI.backgroundColor = (leaderboardPage == p) ? PEPal.Accent : Color.white;
                if (GUI.Button(new Rect(tabsStartX + p * (tabW + tabGap), 84f, tabW, 28f), $"{from}-{to}", btn))
                {
                    PlaySfx(PESfx.Click);
                    leaderboardPage = p;
                }
            }
            GUI.backgroundColor = Color.white;

            float tableX = 80f, tableY = 128f, tableW = W - 160f;
            GUI.Box(new Rect(tableX, tableY, tableW, 36f), $"{T("level_col")}                                     {T("stars_col")}                      {T("best_time_col")}                      {T("status_col")}");

            int startIdx = leaderboardPage * perPage;
            int endIdx = Mathf.Min(startIdx + perPage, levels.Count);
            float rowY = tableY + 42f;

            for (int i = startIdx; i < endIdx; i++)
            {
                bool unlocked = UnlockAll || i <= unlockedMax;
                int st = PlayerPrefs.GetInt("pe_stars_" + i, 0);
                float bestT = PlayerPrefs.GetFloat($"pe_best_time_{i}", 99999f);
                string timeStr = bestT < 9999f ? $"{bestT:F1} s" : "--";
                string statusStr = unlocked ? (st > 0 ? T("completed") : "-") : T("pending");

                string rowText = $"  Nivell {i + 1}: {levels[i].GetName()}        [{new string('*', st)}{new string('-', 3 - st)}]        {timeStr}        {statusStr}";
                GUI.Box(new Rect(tableX, rowY, tableW, 36f), rowText);
                rowY += 42f;
            }
            return;
        }

        if (mode == Mode.Title)
        {
            Fill(new Rect(0, 0, W, H), new Color(dim.r, dim.g, dim.b, 0.48f));
            GUI.Label(new Rect(0, 18, W, 74), T("title"), title);
            GUI.Label(new Rect(0, 92, W, 26), T("choose_level") + " · v" + GAME_VERSION, centerSmall);

            int maxCol = levels.Count * 2;
            int mins = Mathf.FloorToInt(totalTimePlayed / 60f);
            int secs = Mathf.FloorToInt(totalTimePlayed % 60f);
            GUI.Label(new Rect(20, 52, 380, 26), $"{T("collection")}: {totalCollectablesFound} / {maxCol} 🌟", big);
            GUI.Label(new Rect(20, 78, 380, 26), $"{T("total_time")}: {mins:D2}:{secs:D2}", small);
            if (!string.IsNullOrEmpty(updaterStatus))
                GUI.Label(new Rect(20, 102, 480, 24), updaterStatus, small);

            GUI.backgroundColor = gameMode != GameMode.Normal ? PEPal.Exit : Color.white;
            if (GUI.Button(new Rect(20, 134, 180, 32), ModeLabel(), btn))
            {
                PlaySfx(PESfx.Click);
                gameMode = (GameMode)(((int)gameMode + 1) % 4);
                if (gameMode == GameMode.Endless)
                {
                    endlessStreak = 0;
                    pendingLevel = Random.Range(0, levels.Count);
                }
            }
            GUI.backgroundColor = Color.white;

            if (GUI.Button(new Rect(210, 134, 150, 32), T("leaderboard"), btn))
            {
                PlaySfx(PESfx.Click);
                mode = Mode.Leaderboard;
            }

            if (GUI.Button(new Rect(370, 134, 140, 32), T("check_update"), btn))
            {
                PlaySfx(PESfx.Click);
                StartCoroutine(CheckGitHubUpdates(true));
            }

            if (GUI.Button(new Rect(W - 430, 20, 110, 34), T("watch_ending"), btn)) { PlaySfx(PESfx.Click); pendingLevel = -3; }
            if (GUI.Button(new Rect(W - 310, 20, 90, 34), "Català", btn)) { currentLang = Lang.Ca; SaveLocalProgress(); }
            if (GUI.Button(new Rect(W - 210, 20, 90, 34), "Español", btn)) { currentLang = Lang.Es; SaveLocalProgress(); }
            if (GUI.Button(new Rect(W - 110, 20, 90, 34), "English", btn)) { currentLang = Lang.En; SaveLocalProgress(); }

            int perPage = 25;
            int totalPages = Mathf.CeilToInt(levels.Count / (float)perPage);
            float tabW = 115f, tabGap = 8f;
            float tabsStartX = (W - (totalPages * tabW + (totalPages - 1) * tabGap)) / 2f;
            for (int p = 0; p < totalPages; p++)
            {
                int from = p * perPage + 1;
                int to = Mathf.Min((p + 1) * perPage, levels.Count);
                GUI.backgroundColor = (levelPage == p) ? PEPal.Accent : Color.white;
                if (GUI.Button(new Rect(tabsStartX + p * (tabW + tabGap), 174f, tabW, 30f), $"{from} - {to}", btn))
                {
                    PlaySfx(PESfx.Click);
                    levelPage = p;
                }
            }
            GUI.backgroundColor = Color.white;

            const int cols = 5;
            float bw = 224f, bh = 64f, gap = 8f;
            float x0 = (W - (cols * bw + (cols - 1) * gap)) / 2f;
            float y0 = 212f;
            int startIdx = levelPage * perPage;
            int endIdx = Mathf.Min(startIdx + perPage, levels.Count);

            for (int i = startIdx; i < endIdx; i++)
            {
                int localIdx = i - startIdx;
                var r = new Rect(x0 + (localIdx % cols) * (bw + gap), y0 + (localIdx / cols) * (bh + gap), bw, bh);
                GUI.enabled = UnlockAll || i <= unlockedMax;
                if (GUI.Button(r, LevelLabel(i), btn)) { PlaySfx(PESfx.Click); pendingLevel = i; }
                GUI.enabled = true;
            }

            if (GUI.Button(new Rect(20, 20, 220, 34), T("touch") + ": " + (touch.active ? "ON" : "OFF"), btn))
            {
                PlaySfx(PESfx.Click);
                touch.manual = true;
                touch.active = !touch.active;
            }

            GUI.Label(new Rect(0, H - 55, W, 30), touch.active ? T("controls_touch") : T("controls_pc"), centerSmall);
        }
        else
        {
            if (alert > 0.01f) Fill(new Rect(0, 0, W, H), new Color(1f, 0.1f, 0.05f, alert * 0.35f));
            string formStr = playerForm == Form.Plane ? T("form_plane") : (playerForm == Form.Sheet ? T("form_paper") : T("form_human"));
            string streakStr = gameMode == GameMode.Endless ? $" · Racha: {endlessStreak}" : "";
            GUI.Label(new Rect(16, 10, 1100, 34), $"{LevelLabel(cur).Split('\n')[0]}   ·   {T("time")} {Mathf.CeilToInt(Mathf.Max(0f, timeLeft))}   ·   {formStr}{streakStr}", big);
            GUI.Label(new Rect(16, 44, 1200, 26), T("goal"), small);

            int levelColsFound = 0;
            foreach (var c in collectables) if (c.collected) levelColsFound++;
            GUI.Label(new Rect(W - 220, 14, 200, 30), $"🌟 {T("collection")}: {levelColsFound}/2", new GUIStyle(big) { alignment = TextAnchor.UpperRight });

            if (playerForm == Form.Plane || planeEnergy < PlaneMaxEnergy - 0.05f)
            {
                float ew = 200f, ex = W - 220f, ey = 54f;
                Fill(new Rect(ex, ey, ew, 10f), new Color(0, 0, 0, 0.5f));
                Fill(new Rect(ex, ey, ew * (planeEnergy / PlaneMaxEnergy), 10f), PEPal.Exit);
                GUI.Label(new Rect(ex, ey + 11f, ew, 18f), T("plane_energy"), new GUIStyle(small) { fontSize = 12, alignment = TextAnchor.UpperRight });
            }

            if (tempTimer > 0f) GUI.Label(new Rect(16, 70, 1200, 26), tempMsg, small);

            float bw = 260f, bx = (W - bw) / 2f, by = H - 36f;
            Fill(new Rect(bx, by, bw, 12), new Color(0, 0, 0, 0.5f));
            Fill(new Rect(bx, by, bw * alert, 12), Color.Lerp(PEPal.Accent, PEPal.Danger, alert));
            GUI.Label(new Rect(bx, by - 22, bw, 20), T("alert"), new GUIStyle(small) { alignment = TextAnchor.MiddleCenter });

            if (mode == Mode.Playing && playerT != null)
            {
                string hintText = null;
                float px = playerT.position.x;
                foreach (var h in def.hints)
                {
                    if (px >= h.x && px < h.x + 8f)
                        hintText = currentLang == Lang.Ca ? h.ca : (currentLang == Lang.En ? h.en : h.es);
                }
                if (hintText != null)
                {
                    Fill(new Rect(W / 2f - 460f, (touch.active ? 100f : H - 150f), 920f, 76f), new Color(dim.r, dim.g, dim.b, 0.75f));
                    GUI.Label(new Rect(W / 2f - 440f, (touch.active ? 100f : H - 150f), 880f, 76f), Tx(hintText), hintStyle);
                }
            }
        }

        if (mode == Mode.Paused)
        {
            Fill(new Rect(0, 0, W, H), dim);
            GUI.Label(new Rect(0, 100, W, 50), T("pause"), center);
            float cx = W / 2f;
            if (GUI.Button(new Rect(cx - 130, 160, 260, 40), T("resume"), btn)) { PlaySfx(PESfx.Click); Resume(); }
            if (GUI.Button(new Rect(cx - 130, 206, 260, 40), T("restart"), btn)) { PlaySfx(PESfx.Click); Time.timeScale = 1f; pendingLevel = cur; }
            if (GUI.Button(new Rect(cx - 130, 252, 260, 40), T("menu"), btn)) { PlaySfx(PESfx.Click); Time.timeScale = 1f; pendingLevel = -1; }
            GUI.Label(new Rect(cx - 130, 304, 260, 22), T("music"), small);
            musicVol = GUI.HorizontalSlider(new Rect(cx - 130, 326, 260, 18), musicVol, 0f, 1f);
            GUI.Label(new Rect(cx - 130, 348, 260, 22), T("sfx"), small);
            sfxVol = GUI.HorizontalSlider(new Rect(cx - 130, 370, 260, 18), sfxVol, 0f, 1f);
        }

        if (mode == Mode.Ended)
        {
            Fill(new Rect(0, 0, W, H), new Color(dim.r, dim.g, dim.b, 0.5f));
            GUI.Label(new Rect(0, 150, W, 60), endMessage, center);
            if (won)
                GUI.Label(new Rect(0, 215, W, 34), $"{T("time")}: {Mathf.CeilToInt(timeLeft)} s   ·   {new string('*', stars)}{new string('-', 3 - stars)}", centerSmall);
            float cx = W / 2f, y = 280f;
            if (won && cur + 1 < levels.Count)
            {
                if (GUI.Button(new Rect(cx - 130, y, 260, 44), T("next"), btn)) { PlaySfx(PESfx.Click); pendingLevel = cur + 1; }
                y += 52f;
            }
            if (GUI.Button(new Rect(cx - 130, y, 260, 44), T("retry"), btn)) { PlaySfx(PESfx.Click); pendingLevel = cur; }
            if (GUI.Button(new Rect(cx - 130, y + 52f, 260, 44), T("menu"), btn)) { PlaySfx(PESfx.Click); pendingLevel = -1; }
        }

        if (touch.active && mode == Mode.Playing) DrawTouch(s);
        if (flashA > 0.01f) Fill(new Rect(0, 0, W, H), new Color(flashColor.r, flashColor.g, flashColor.b, flashA));
        if (fadeA > 0.01f) Fill(new Rect(0, 0, W, H), new Color(PEPal.Shadow.r * 0.3f, PEPal.Shadow.g * 0.3f, PEPal.Shadow.b * 0.3f, fadeA));
    }

    static Vector2 MoveInput()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        if (k == null) return Vector2.zero;
        float x = ((k.dKey.isPressed || k.rightArrowKey.isPressed) ? 1f : 0f) - ((k.aKey.isPressed || k.leftArrowKey.isPressed) ? 1f : 0f);
        float y = ((k.wKey.isPressed || k.upArrowKey.isPressed) ? 1f : 0f) - ((k.sKey.isPressed || k.downArrowKey.isPressed) ? 1f : 0f);
        return new Vector2(x, y);
#else
        return new Vector2(Input.GetAxisRaw("Horizontal"), Input.GetAxisRaw("Vertical"));
#endif
    }

    static Vector2 LookDelta()
    {
#if ENABLE_INPUT_SYSTEM
        var m = Mouse.current;
        return m == null ? Vector2.zero : m.delta.ReadValue() * 0.1f;
#else
        return new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y")) * 2f;
#endif
    }

    static bool JumpPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && k.spaceKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Space);
#endif
    }

    static bool FoldPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && (k.leftShiftKey.wasPressedThisFrame || k.rightShiftKey.wasPressedThisFrame || k.fKey.wasPressedThisFrame);
#else
        return Input.GetKeyDown(KeyCode.LeftShift) || Input.GetKeyDown(KeyCode.RightShift) || Input.GetKeyDown(KeyCode.F);
#endif
    }

    static bool PlanePressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && k.gKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.G);
#endif
    }

    static bool RestartPressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && k.rKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.R);
#endif
    }

    static bool PausePressed()
    {
#if ENABLE_INPUT_SYSTEM
        var k = Keyboard.current;
        return k != null && k.escapeKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.Escape);
#endif
    }

    static string Tx(string s)
    {
        bool t = TH != null && TH.active;
        return s.Replace("{MOVE}", t ? "Joystick: mover · Arrastra derecha: mirar" : "WASD mover · Ratón cámara")
                .Replace("{JUMP}", t ? "SALTAR" : "Espacio")
                .Replace("{FOLD}", t ? "HOJA" : "Shift/F")
                .Replace("{PLANE}", t ? "AVIÓN" : "G");
    }

    void DrawTouch(float s)
    {
        if (circleTex == null)
            circleTex = MakeTex(64, 64, (x, y) =>
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(31.5f, 31.5f));
                float a = d < 30f ? (d > 27f ? 0.9f : 0.3f) : 0f;
                return new Color(1f, 1f, 1f, a);
            });

        float u = touch.U, h = Screen.height;
        var label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 14, fontStyle = FontStyle.Bold };
        label.normal.textColor = Color.white;
        var old = GUI.color;

        Vector2 origin = touch.stickDown ? touch.stickOrigin : new Vector2(170f * u, 170f * u);
        Vector2 knob = touch.stickDown ? origin + Vector2.ClampMagnitude(touch.stickPos - touch.stickOrigin, 80f * u) : origin;
        GUI.color = new Color(1f, 1f, 1f, touch.stickDown ? 0.6f : 0.3f);
        DrawCircle(origin, 80f * u, s, h);
        GUI.color = new Color(PEPal.Accent.r, PEPal.Accent.g, PEPal.Accent.b, 0.8f);
        DrawCircle(knob, 34f * u, s, h);

        GUI.color = new Color(1f, 1f, 1f, playerForm == Form.Human ? 0.65f : 0.25f);
        DrawCircle(touch.JumpC, touch.JumpR, s, h);
        DrawLabel(touch.JumpC, touch.JumpR, "SALTAR", label, s, h);

        GUI.color = new Color(1f, 1f, 1f, 0.65f);
        DrawCircle(touch.FoldC, touch.FoldR, s, h);
        DrawLabel(touch.FoldC, touch.FoldR, playerForm == Form.Sheet ? "PERSONA" : "HOJA", label, s, h);

        GUI.color = new Color(PEPal.Exit.r, PEPal.Exit.g, PEPal.Exit.b, 0.7f);
        DrawCircle(touch.PlaneC, touch.PlaneR, s, h);
        DrawLabel(touch.PlaneC, touch.PlaneR, "AVIÓN", label, s, h);

        GUI.color = new Color(1f, 1f, 1f, 0.5f);
        DrawCircle(touch.PauseC, touch.PauseR, s, h);
        DrawLabel(touch.PauseC, touch.PauseR, "II", label, s, h);

        GUI.color = old;
    }

    void DrawCircle(Vector2 centerPx, float radiusPx, float s, float screenH)
    {
        float cx = centerPx.x / s, cy = (screenH - centerPx.y) / s, r = radiusPx / s;
        GUI.DrawTexture(new Rect(cx - r, cy - r, 2f * r, 2f * r), circleTex);
    }

    void DrawLabel(Vector2 centerPx, float radiusPx, string text, GUIStyle style, float s, float screenH)
    {
        float cx = centerPx.x / s, cy = (screenH - centerPx.y) / s, r = radiusPx / s;
        GUI.Label(new Rect(cx - r, cy - r, 2f * r, 2f * r), text, style);
    }

    class TouchHud
    {
        public bool active, stickDown;
        public Vector2 move, look, stickOrigin, stickPos;
        public bool jump, fold, plane, pause;

        struct F { public int id; public Vector2 pos; public bool began; }
        readonly List<F> frame = new List<F>();
        int stickId = -1, lookId = -1;
        Vector2 lookLast;

        public float U { get { return Screen.height / 720f; } }
        public Vector2 JumpC { get { return new Vector2(Screen.width - 140f * U, 170f * U); } }
        public Vector2 FoldC { get { return new Vector2(Screen.width - 300f * U, 120f * U); } }
        public Vector2 PlaneC { get { return new Vector2(Screen.width - 230f * U, 280f * U); } }
        public Vector2 PauseC { get { return new Vector2(Screen.width - 50f * U, Screen.height - 50f * U); } }
        public float JumpR { get { return 64f * U; } }
        public float FoldR { get { return 58f * U; } }
        public float PlaneR { get { return 58f * U; } }
        public float PauseR { get { return 34f * U; } }
        public bool manual;

        public TouchHud() { active = true; }

        public bool MouseSim
        {
            get
            {
#if ENABLE_INPUT_SYSTEM
                return active && !Application.isMobilePlatform && Touchscreen.current == null;
#else
                return active && !Application.isMobilePlatform && !Input.touchSupported;
#endif
            }
        }

        void ReadMouse()
        {
            if (!MouseSim) return;
#if ENABLE_INPUT_SYSTEM
            var ms = Mouse.current;
            if (ms != null && ms.leftButton.isPressed)
                frame.Add(new F { id = 999, pos = ms.position.ReadValue(), began = ms.leftButton.wasPressedThisFrame });
#else
            if (Input.GetMouseButton(0))
                frame.Add(new F { id = 999, pos = Input.mousePosition, began = Input.GetMouseButtonDown(0) });
#endif
        }

        int Hit(Vector2 p)
        {
            if ((p - JumpC).magnitude < JumpR * 1.15f) return 1;
            if ((p - FoldC).magnitude < FoldR * 1.15f) return 2;
            if ((p - PauseC).magnitude < PauseR * 1.6f) return 3;
            if ((p - PlaneC).magnitude < PlaneR * 1.15f) return 4;
            return 0;
        }

        void Read()
        {
            frame.Clear();
#if ENABLE_INPUT_SYSTEM
            var ts = Touchscreen.current;
            if (ts == null) return;
            foreach (var tc in ts.touches)
            {
                if (!tc.press.isPressed) continue;
                frame.Add(new F { id = tc.touchId.ReadValue(), pos = tc.position.ReadValue(), began = tc.press.wasPressedThisFrame });
            }
#else
            foreach (var t in Input.touches)
            {
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) continue;
                frame.Add(new F { id = t.fingerId, pos = t.position, began = t.phase == TouchPhase.Began });
            }
#endif
        }

        public void Poll(bool playing)
        {
            move = Vector2.zero;
            look = Vector2.zero;
            jump = fold = plane = pause = false;
            Read();
            if (frame.Count == 0) ReadMouse();
            if (frame.Count > 0 && !manual) active = true;
#if ENABLE_INPUT_SYSTEM
            var kb = Keyboard.current;
            if (!manual && !Application.isMobilePlatform && kb != null && kb.anyKey.wasPressedThisFrame) active = false;
#else
            if (!manual && !Application.isMobilePlatform && Input.anyKeyDown && !Input.GetMouseButtonDown(0)) active = false;
#endif

            bool hasStick = false, hasLook = false;
            foreach (var f in frame)
            {
                if (f.id == stickId) hasStick = true;
                if (f.id == lookId) hasLook = true;
            }
            if (!hasStick) { stickId = -1; stickDown = false; }
            if (!hasLook) lookId = -1;
            if (!playing) { stickId = -1; lookId = -1; stickDown = false; return; }

            foreach (var f in frame)
            {
                if (f.began)
                {
                    int hit = Hit(f.pos);
                    if (hit == 1) jump = true;
                    else if (hit == 2) fold = true;
                    else if (hit == 3) pause = true;
                    else if (hit == 4) plane = true;
                    else if (f.pos.x < Screen.width * 0.45f && stickId < 0)
                    {
                        stickId = f.id; stickOrigin = f.pos; stickPos = f.pos; stickDown = true;
                    }
                    else if (f.pos.x >= Screen.width * 0.45f && lookId < 0)
                    {
                        lookId = f.id; lookLast = f.pos;
                    }
                }
                else if (f.id == stickId) stickPos = f.pos;
                else if (f.id == lookId)
                {
                    look += (f.pos - lookLast) / U * 0.2f;
                    lookLast = f.pos;
                }
            }

            if (stickId >= 0)
            {
                Vector2 d = (stickPos - stickOrigin) / (80f * U);
                if (d.magnitude > 1f) d.Normalize();
                if (d.magnitude > 0.15f) move = d;
            }
        }
    }

    class Mannequin
    {
        public Transform root, rig, legL, legR, armL, armR, torso;
        Vector3 torsoBase;

        static Transform Pivot(string n, Transform parent, Vector3 pos)
        {
            var t = new GameObject(n).transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            return t;
        }

        static Transform Prim(PrimitiveType type, string n, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var g = GameObject.CreatePrimitive(type);
            g.name = n;
            DestroyImmediate(g.GetComponent<Collider>());
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.transform.localScale = scale;
            g.GetComponent<MeshRenderer>().sharedMaterial = m;
            return g.transform;
        }

        public static Mannequin Build(string name, Transform parent, Color shirt, Color pants, Color skin, Color hair)
        {
            var m = new Mannequin();
            m.root = new GameObject(name).transform;
            m.root.SetParent(parent, false);
            m.rig = new GameObject("Rig").transform;
            m.rig.SetParent(m.root, false);

            var shirtM = Mat(shirt, 0.25f);
            var pantsM = Mat(pants, 0.2f);
            var skinM = Mat(skin, 0.35f);
            var hairM = Mat(hair, 0.4f);
            var shoeM = Mat(PEPal.Shadow, 0.5f);

            m.torsoBase = new Vector3(0.36f, 0.33f, 0.22f);
            m.torso = Prim(PrimitiveType.Capsule, "Torso", m.rig, new Vector3(0, 1.22f, 0), m.torsoBase, shirtM);
            Prim(PrimitiveType.Sphere, "Head", m.rig, new Vector3(0, 1.66f, 0.01f), new Vector3(0.23f, 0.25f, 0.25f), skinM);
            Prim(PrimitiveType.Sphere, "Hair", m.rig, new Vector3(0, 1.72f, -0.02f), new Vector3(0.245f, 0.2f, 0.26f), hairM);

            m.legL = Pivot("LegL", m.rig, new Vector3(-0.1f, 0.92f, 0));
            m.legR = Pivot("LegR", m.rig, new Vector3(0.1f, 0.92f, 0));
            foreach (var leg in new[] { m.legL, m.legR })
            {
                Prim(PrimitiveType.Capsule, "Leg", leg, new Vector3(0, -0.43f, 0), new Vector3(0.15f, 0.44f, 0.15f), pantsM);
                Prim(PrimitiveType.Sphere, "Shoe", leg, new Vector3(0, -0.88f, 0.05f), new Vector3(0.16f, 0.1f, 0.27f), shoeM);
            }

            m.armL = Pivot("ArmL", m.rig, new Vector3(-0.25f, 1.46f, 0));
            m.armR = Pivot("ArmR", m.rig, new Vector3(0.25f, 1.46f, 0));
            foreach (var arm in new[] { m.armL, m.armR })
            {
                Prim(PrimitiveType.Capsule, "Arm", arm, new Vector3(0, -0.28f, 0), new Vector3(0.1f, 0.29f, 0.1f), shirtM);
                Prim(PrimitiveType.Sphere, "Hand", arm, new Vector3(0, -0.6f, 0), Vector3.one * 0.1f, skinM);
            }
            return m;
        }

        public void Animate(float speedN, float t, float leanDeg)
        {
            float phase = t * 2f * Mathf.PI * 2.2f;
            float swing = Mathf.Sin(phase) * 48f * speedN;
            legL.localRotation = Quaternion.Euler(swing, 0, 0);
            legR.localRotation = Quaternion.Euler(-swing, 0, 0);
            armL.localRotation = Quaternion.Euler(-swing * 0.8f, 0, 0);
            armR.localRotation = Quaternion.Euler(swing * 0.8f, 0, 0);
            rig.localPosition = new Vector3(0, Mathf.Abs(Mathf.Sin(phase)) * 0.04f * speedN, 0);
            rig.localRotation = Quaternion.Euler(leanDeg * speedN, 0, 0);
            torso.localScale = torsoBase * (1f + 0.012f * Mathf.Sin(t * 2f));
        }
    }
}