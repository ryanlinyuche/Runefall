using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class RuneStone : MonoBehaviour
{
    [System.Serializable]
    public class Wave
    {
        [Min(0)] public int goblins = 3;
        [Min(0)] public int rockDudes;
        [Min(0)] public int mages;
        [Tooltip("The Archmage boss (huge; Resources/MageBoss).")]
        [Min(0)] public int mageBoss;
        [Tooltip("The Frost Elf boss (Resources/ElfBoss).")]
        [Min(0)] public int elfBoss;
        [Tooltip("Goblins that run at you with a lit bomb (Resources/Bomber).")]
        [Min(0)] public int bombers;
        public int Total => goblins + rockDudes + mages + mageBoss + elfBoss + bombers;
    }

    public enum State { Dormant, Waking, Fighting, Lit }

    [SerializeField] private string displayName = "Rune Stone 1";
    [Tooltip("URP 'Particles/Unlit' shader (beacon, sparks).")]
    [SerializeField] private Shader particleShader;

    [Header("Enemies")]
    [SerializeField] private EnemyFollow goblinPrefab;
    [SerializeField] private RangedEnemy rockDudePrefab;
    [SerializeField] private MageEnemy magePrefab;
    [SerializeField] private Wave[] waves =
    {
        new Wave { goblins = 10, rockDudes = 2, mages = 1 },
        new Wave { goblins = 13, rockDudes = 3, mages = 2 },
        new Wave { goblins = 16, rockDudes = 4, mages = 3 },
    };

    public RangedEnemy RockDudePrefab => rockDudePrefab;
    public MageEnemy MagePrefab => magePrefab;

    [Tooltip("Wakes by itself when the player lands in the grass arena (the first stone).")]
    [SerializeField] private bool startsOnLanding;
    [Tooltip("A new wave arrives this many seconds after the last one started (sooner if the field is cleared).")]
    [SerializeField] private float waveInterval = 30f;

    [Header("Boss")]
    [Tooltip("Spawned by waves with Mage Boss set. Leave empty to load Resources/MageBoss.")]
    [SerializeField] private MageBoss bossPrefab;
    [Tooltip("While the boss lives, goblins join every this many seconds if fewer than two enemies are left with it.")]
    [SerializeField] private float reinforceInterval = 15f;
    [SerializeField] private int reinforcements = 2;
    [Tooltip("Height above the ground the boss appears at (it settles into its hover).")]
    [SerializeField] private float bossSpawnHeight = 9f;
    [Tooltip("Spawned by waves with Elf Boss set. Leave empty to load Resources/ElfBoss.")]
    [SerializeField] private ElfBoss elfBossPrefab;
    [Tooltip("Spawned by waves with Bombers set. Leave empty to load Resources/Bomber.")]
    [SerializeField] private Bomber bomberPrefab;

    [Header("Waves")]
    [Tooltip("Wakes when the player (holding the staff) comes this close.")]
    [SerializeField] private float activationRadius = 6f;
    [Tooltip("Pause between waking and the first wave.")]
    [SerializeField] private float startDelay = 2.5f;
    [SerializeField] private float timeBetweenWaves = 3f;
    [Tooltip("Enemies of a wave appear one after another, this far apart.")]
    [SerializeField] private float spawnStagger = 0.2f;
    [Tooltip("A glow marks the spot this long before an enemy appears there.")]
    [SerializeField] private float spawnWarning = 0.7f;
    [Tooltip("Enemies appear this far from the stone (random in the range)...")]
    [SerializeField] private Vector2 spawnDistance = new Vector2(10f, 17f);
    [Tooltip("...but never closer than this to the player.")]
    [SerializeField] private float minPlayerDistance = 7f;
    [Tooltip("Height above the ground for an enemy's pivot.")]
    [SerializeField] private float spawnHeightOffset = 1.1f;
    [Tooltip("Enemies die if they fall this far below the stone.")]
    [SerializeField] private float enemyKillDepth = 30f;

    [Header("Beacon")]
    [ColorUsage(false, true)] [SerializeField] private Color glowColor = new Color(4f, 2.5f, 0.9f, 1f);
    [Tooltip("Rune glow while the waves are being fought (grows with each wave beaten).")]
    [SerializeField] private float fightingGlow = 0.35f;
    [SerializeField] private float lightUpTime = 1.5f;
    [SerializeField] private float beamHeight = 160f;
    [SerializeField] private float beamWidth = 1.6f;

    public State Current { get; private set; } = State.Dormant;
    public bool IsLit => Current == State.Lit;
    public string DisplayName => displayName;
    public int WaveCount => waves.Length;
    public int TotalEnemies { get { int n = 0; foreach (Wave w in waves) n += w.Total; return n; } }
    public bool StartsOnLanding => startsOnLanding;
    public int CurrentWave { get; private set; }

    public event System.Action<RuneStone> LitUp;

    private Transform player;
    private PlayerStaff staff;
    private readonly List<Material> runeMaterials = new List<Material>();
    private readonly List<MonoBehaviour> alive = new List<MonoBehaviour>();
    private int pendingSpawns;
    private float glow;
    private Bounds bounds;
    private Light waitingLight;
    private bool hintShown;

    private void Awake()
    {
        bounds = new Bounds(transform.position + Vector3.up * 3f, Vector3.one);
        bool first = true;
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (first) { bounds = r.bounds; first = false; } else bounds.Encapsulate(r.bounds);
            Material[] mats = r.materials;
            foreach (Material m in mats)
                if (m.name.Contains("Glow")) { m.EnableKeyword("_EMISSION"); runeMaterials.Add(m); }
        }
        if (particleShader == null) particleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        SetRuneGlow(0f);
    }

    private void Start()
    {
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) { player = p.transform; staff = p.GetComponentInChildren<PlayerStaff>(); }
        RuneStoneProgress.Instance.Register(this);
        if (staff != null) staff.Equipped += OnStaffEquipped;
        BuildWaitingLight();
    }

    private void Update()
    {
        switch (Current)
        {
            case State.Dormant:
                bool ready = (staff == null || staff.HasStaff) && !RuneStoneProgress.Instance.AnyStoneActive;
                float beat = 0.5f + 0.5f * Mathf.Sin(Time.time * 2.5f);
                SetRuneGlow(ready ? 0.2f + 0.25f * beat : 0f);
                if (waitingLight != null) waitingLight.intensity = ready ? 1.5f + 2f * beat : 0f;
                if (ready && player != null && FlatDistance(player.position) <= activationRadius)
                    StartCoroutine(RunWaves());
                break;
            case State.Waking:
            case State.Fighting:
                SetRuneGlow(glow * (0.8f + 0.2f * Mathf.Sin(Time.time * 6f)));
                break;
        }
    }

    private float FlatDistance(Vector3 p)
    {
        Vector3 d = p - transform.position;
        d.y = 0f;
        return d.magnitude;
    }

    private void OnStaffEquipped()
    {
        if (Current == State.Dormant && !hintShown && !RuneStoneProgress.Instance.AnyStoneActive)
        {
            hintShown = true;
            RuneStoneProgress.Instance.Banner("Walk up to a glowing rune stone\nto awaken it", 4f);
        }
    }

    private void OnDestroy()
    {
        if (staff != null) staff.Equipped -= OnStaffEquipped;
    }

    private void BuildWaitingLight()
    {
        var go = new GameObject("Waiting Light");
        go.transform.SetParent(transform, false);
        go.transform.position = RuneCentre() + transform.forward * 1.2f;
        waitingLight = go.AddComponent<Light>();
        waitingLight.type = LightType.Point;
        waitingLight.color = glowColor / Mathf.Max(glowColor.maxColorComponent, 1f);
        waitingLight.range = 9f;
        waitingLight.intensity = 0f;
        waitingLight.shadows = LightShadows.None;
    }

    public void Awaken()
    {
        if (Current == State.Dormant) StartCoroutine(RunWaves());
    }

    private readonly List<MonoBehaviour> bosses = new List<MonoBehaviour>();
    private bool BossAlive { get { bosses.RemoveAll(b => b == null); return bosses.Count > 0; } }

    private IEnumerator RunWaves()
    {
        Current = State.Waking;
        if (waitingLight != null) Destroy(waitingLight.gameObject);
        glow = 0.3f;
        RuneStoneProgress.Instance.Banner($"{displayName} awakens...");
        MagicFx.Burst(RuneCentre(), glowColor * 0.8f, 50, 7f, 0.5f, 1f, particleShader);
        yield return new WaitForSeconds(startDelay);

        Current = State.Fighting;
        for (int w = 0; w < waves.Length; w++)
        {
            CurrentWave = w + 1;
            bool last = w == waves.Length - 1;
            RuneStoneProgress.Instance.Banner(waves[w].mageBoss > 0 && waves[w].elfBoss > 0
                ? $"Wave {CurrentWave} / {waves.Length}\nThe Archmage and the Frost Elf!"
                : waves[w].mageBoss > 0
                ? $"Wave {CurrentWave} / {waves.Length}\nThe Archmage descends!"
                : waves[w].elfBoss > 0
                ? $"Wave {CurrentWave} / {waves.Length}\nThe Frost Elf appears!"
                :$"Wave {CurrentWave} / {waves.Length} is starting!", 3.5f);
            float waveStart = Time.time;
            yield return SpawnWave(waves[w]);

            if (!last)
            {
                bool warned = false;
                while (Time.time - waveStart < waveInterval)
                {
                    if (alive.Count == 0 && pendingSpawns == 0)
                    {
                        RuneStoneProgress.Instance.Banner("Wave cleared");
                        yield return new WaitForSeconds(timeBetweenWaves);
                        break;
                    }
                    if (!warned && waveInterval - (Time.time - waveStart) <= 5f)
                    {
                        warned = true;
                        RuneStoneProgress.Instance.Banner($"Wave {CurrentWave + 1} in 5 seconds", 2.5f);
                    }
                    yield return null;
                }
            }
            glow = Mathf.Lerp(0.3f, fightingGlow, (w + 1f) / waves.Length);
        }
        Wave final = waves.Length > 0 ? waves[waves.Length - 1] : null;
        bool bossOnly = final != null && final.mageBoss + final.elfBoss > 0 && final.goblins + final.rockDudes + final.mages + final.bombers == 0;
        float nextReinforce = Time.time + reinforceInterval;
        while (alive.Count > 0 || pendingSpawns > 0)
        {
            if (!bossOnly && BossAlive && Time.time >= nextReinforce)
            {
                nextReinforce = Time.time + reinforceInterval;
                if (alive.Count - bosses.Count + pendingSpawns < 2)
                    for (int i = 0; i < reinforcements; i++) StartCoroutine(SpawnOne(0));
            }
            yield return null;
        }
        yield return LightUp();
    }

    private IEnumerator SpawnWave(Wave wave)
    {
        for (int i = 0; i < wave.mageBoss; i++) StartCoroutine(SpawnOne(3));
        for (int i = 0; i < wave.elfBoss; i++) StartCoroutine(SpawnOne(4));
        var kinds = new List<int>();
        for (int i = 0; i < wave.goblins; i++) kinds.Add(0);
        for (int i = 0; i < wave.rockDudes; i++) kinds.Add(1);
        for (int i = 0; i < wave.mages; i++) kinds.Add(2);
        for (int i = 0; i < wave.bombers; i++) kinds.Add(5);
        for (int i = kinds.Count - 1; i > 0; i--) { int j = Random.Range(0, i + 1); (kinds[i], kinds[j]) = (kinds[j], kinds[i]); }

        foreach (int kind in kinds)
        {
            StartCoroutine(SpawnOne(kind));
            yield return new WaitForSeconds(spawnStagger);
        }
    }

    private IEnumerator SpawnOne(int kind)
    {
        pendingSpawns++;
        bool isBoss = kind == 3 || kind == 4;
        Color bossColor = kind == 4 ? new Color(0.6f, 1.4f, 3.2f, 1f) : new Color(1.6f, 0.4f, 3f, 1f);
        Vector3 pos = isBoss ? FindSpawnPoint(3f, 6f) : FindSpawnPoint();
        Vector3 ground = pos - Vector3.up * spawnHeightOffset;
        if (isBoss) MagicFx.Burst(ground + Vector3.up * 0.3f, bossColor * 0.6f, 80, 4f, 2.5f, 2.2f, particleShader);
        else MagicFx.Burst(ground + Vector3.up * 0.2f, glowColor * 0.5f, 14, 1.5f, 0.35f, spawnWarning + 0.2f, particleShader);
        yield return new WaitForSeconds(isBoss ? 2f : spawnWarning);

        Vector3 look = (player != null ? player.position : transform.position) - pos;
        look.y = 0f;
        Quaternion rot = look.sqrMagnitude > 0.01f ? Quaternion.LookRotation(look) : Quaternion.identity;
        float killY = transform.position.y - enemyKillDepth;
        MonoBehaviour spawned = null;

        if (kind == 0 && goblinPrefab != null)
        {
            EnemyFollow e = Instantiate(goblinPrefab, pos, rot);
            e.KillHeight = killY;
            e.Died += x => alive.Remove(x);
            spawned = e;
        }
        else if (kind == 1 && rockDudePrefab != null)
        {
            RangedEnemy e = Instantiate(rockDudePrefab, pos, rot);
            e.KillHeight = killY;
            e.Died += x => alive.Remove(x);
            spawned = e;
        }
        else if (kind == 2 && magePrefab != null)
        {
            MageEnemy e = Instantiate(magePrefab, pos + Vector3.up * 0.6f, rot);
            e.KillHeight = killY;
            e.Died += x => alive.Remove(x);
            spawned = e;
        }
        else if (kind == 5)
        {
            if (bomberPrefab == null) bomberPrefab = Resources.Load<Bomber>("Bomber");
            if (bomberPrefab != null)
            {
                Bomber e = Instantiate(bomberPrefab, pos, rot);
                e.KillHeight = killY;
                e.Died += x => alive.Remove(x);
                spawned = e;
            }
            else Debug.LogWarning("RuneStone: no Bomber prefab (Resources/Bomber).");
        }
        else if (kind == 4)
        {
            ElfBoss prefab = elfBossPrefab != null ? elfBossPrefab : Resources.Load<ElfBoss>("ElfBoss");
            if (prefab != null)
            {
                ElfBoss e = Instantiate(prefab, ground + Vector3.up * 1.5f, rot);
                e.KillHeight = killY;
                e.Died += x => alive.Remove(x);
                bosses.Add(e);
                spawned = e;
                MagicFx.Burst(ground + Vector3.up * 2.5f, bossColor, 120, 10f, 1.5f, 1.2f, particleShader);
                SnowPile.Melt(SnowPile.Make(ground, 1.6f, new Color(0.9f, 0.95f, 1f, 1f)), 1.2f);
            }
            else Debug.LogWarning("RuneStone: no ElfBoss prefab (Resources/ElfBoss).");
        }
        else if (kind == 3)
        {
            MageBoss prefab = bossPrefab != null ? bossPrefab : Resources.Load<MageBoss>("MageBoss");
            if (prefab != null)
            {
                MageBoss e = Instantiate(prefab, ground + Vector3.up * bossSpawnHeight, rot);
                e.KillHeight = killY;
                e.Died += x => alive.Remove(x);
                bosses.Add(e);
                spawned = e;
                MagicFx.Burst(ground + Vector3.up * 6f, bossColor, 120, 14f, 3f, 1.2f, particleShader);
            }
            else Debug.LogWarning("RuneStone: no MageBoss prefab (Resources/MageBoss).");
        }

        if (spawned != null)
        {
            alive.Add(spawned);
            MagicFx.Burst(pos, glowColor * 0.7f, 22, 4f, 0.4f, 0.5f, particleShader);
        }
        pendingSpawns--;
    }
    private Vector3 FindSpawnPoint(float clearance = 0.6f, float extraDistance = 0f)
    {
        Vector3 centre = transform.position;
        for (int attempt = 0; attempt < 24; attempt++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float r = Random.Range(spawnDistance.x, spawnDistance.y) + extraDistance;
            Vector3 p = centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * r;
            if (player != null && Vector3.Distance(new Vector3(p.x, 0f, p.z), new Vector3(player.position.x, 0f, player.position.z)) < minPlayerDistance)
                continue;
            if (!Physics.Raycast(new Vector3(p.x, centre.y + 20f, p.z), Vector3.down, out RaycastHit hit, 40f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                continue;
            if (hit.collider.GetComponentInParent<RuneStone>() != null) continue;
            p.y = hit.point.y + spawnHeightOffset;
            float lift = clearance - 0.6f;
            if (Physics.CheckCapsule(p + Vector3.up * (lift - 0.4f), p + Vector3.up * (0.4f + lift * 3f), clearance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                continue;
            return p;
        }
        Vector3 away = player != null ? centre - player.position : transform.forward;
        away.y = 0f;
        return centre + away.normalized * 4f + Vector3.up * spawnHeightOffset;
    }

    private IEnumerator LightUp()
    {
        Current = State.Lit;
        MagicFx.Burst(RuneCentre(), glowColor, 60, 9f, 0.6f, 1.2f, particleShader);
        Vector3 top = new Vector3(transform.position.x, bounds.max.y, transform.position.z);
        LineRenderer[] beam = BuildBeacon(top);
        Light lamp = BuildLight(top);
        BuildMotes();

        LitUp?.Invoke(this);

        float start = glow;
        for (float t = 0f; t < lightUpTime; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / lightUpTime);
            SetRuneGlow(Mathf.Lerp(start, 1f, k) * (1f + 0.6f * Mathf.Sin(k * Mathf.PI)));
            beam[0].widthMultiplier = beamWidth * k;
            beam[1].widthMultiplier = beamWidth * 0.3f * k;
            lamp.intensity = 6f * k;
            yield return null;
        }
        while (true)
        {
            float pulse = 1f + 0.08f * Mathf.Sin(Time.time * 1.7f);
            SetRuneGlow(pulse);
            beam[0].widthMultiplier = beamWidth * pulse;
            lamp.intensity = 6f * pulse;
            yield return null;
        }
    }

    private Vector3 RuneCentre() => new Vector3(transform.position.x, bounds.center.y, transform.position.z) + transform.forward * bounds.extents.z;

    private void SetRuneGlow(float amount)
    {
        Color c = glowColor * Mathf.Max(0f, amount);
        foreach (Material m in runeMaterials) m.SetColor("_EmissionColor", c);
    }

    private LineRenderer[] BuildBeacon(Vector3 bottom)
    {
        var root = new GameObject("Beacon");
        root.transform.SetParent(transform, true);
        Material mat = MagicFx.BeamMaterial(particleShader);
        var lines = new LineRenderer[2];
        for (int i = 0; i < 2; i++)
        {
            var go = new GameObject(i == 0 ? "Glow" : "Core");
            go.transform.SetParent(root.transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.useWorldSpace = true;
            lr.alignment = LineAlignment.View;
            lr.textureMode = LineTextureMode.Stretch;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.positionCount = 2;
            lr.SetPosition(0, bottom - Vector3.up * 0.5f);
            lr.SetPosition(1, bottom + Vector3.up * beamHeight);
            Color c = i == 0 ? glowColor * 0.6f : Color.Lerp(glowColor, Color.white * glowColor.maxColorComponent, 0.7f);
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(c, 0f), new GradientColorKey(c, 1f) },
                      new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.3f), new GradientAlphaKey(0f, 1f) });
            lr.colorGradient = g;
            lr.widthMultiplier = 0f;
            lines[i] = lr;
        }
        return lines;
    }

    private Light BuildLight(Vector3 top)
    {
        var go = new GameObject("Beacon Light");
        go.transform.SetParent(transform, true);
        go.transform.position = top - Vector3.up * 1.5f;
        var l = go.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = glowColor / Mathf.Max(glowColor.maxColorComponent, 1f);
        l.range = 20f;
        l.intensity = 0f;
        l.shadows = LightShadows.None;
        return l;
    }

    private void BuildMotes()
    {
        Material mat = MagicFx.GlowMaterial(particleShader);
        if (mat == null) return;
        var go = new GameObject("Beacon Motes");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(transform.position.x, bounds.min.y + 0.3f, transform.position.z);
        go.transform.rotation = Quaternion.Euler(-90f, 0f, 0f);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.loop = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4.5f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.08f, 0.22f);
        main.startColor = glowColor * 0.7f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 200;
        var em = ps.emission;
        em.rateOverTime = 18f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Circle;
        shape.radius = Mathf.Max(bounds.extents.x, bounds.extents.z) + 1.2f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.4f;
        noise.frequency = 0.5f;
        var pr = go.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = mat;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;
        ps.Play();
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.8f, 0.3f);
        Gizmos.DrawWireSphere(transform.position, activationRadius);
        Gizmos.color = new Color(1f, 0.4f, 0.2f);
        Gizmos.DrawWireSphere(transform.position, spawnDistance.x);
        Gizmos.DrawWireSphere(transform.position, spawnDistance.y);
    }
}
