using System.Collections.Generic;
using UnityEngine;

public static class Sfx
{
    private static readonly Dictionary<string, (string[] prefixes, float volume)> Table = new Dictionary<string, (string[], float)>
    {
        { "step_grass",     (new[] { "footstep_grass_", "footstep0" }, 0.45f) },
        { "step_stone",     (new[] { "footstep_concrete_", "footstep0" }, 0.45f) },
        { "jump",           (new[] { "cloth" }, 0.5f) },
        { "land",           (new[] { "impactSoft_heavy_", "impactSoft_medium_" }, 0.55f) },
        { "dash",           (new[] { "thrusterFire_", "swish" }, 0.55f) },
        { "swing",          (new[] { "swish" }, 0.7f) },
        { "sword_hit",      (new[] { "knifeSlice", "impactPunch_heavy_" }, 0.8f) },
        { "chop_hit",       (new[] { "impactPunch_heavy_" }, 0.8f) },
        { "staff_hit",      (new[] { "impactWood_heavy_", "impactPunch_medium_" }, 0.8f) },
        { "draw_sword",     (new[] { "drawKnife" }, 0.6f) },
        { "draw_staff",     (new[] { "beltHandle", "cloth" }, 0.6f) },
        { "draw_hands",     (new[] { "cloth" }, 0.5f) },
        { "beam_start",     (new[] { "laserLarge_" }, 0.6f) },
        { "beam_loop",      (new[] { "spaceEngineLow_", "forceField_" }, 0.35f) },
        { "shield_up",      (new[] { "forceField_" }, 0.6f) },
        { "shield_break",   (new[] { "impactGlass_heavy_", "impactGlass_light_" }, 0.8f) },
        { "purple_gather",  (new[] { "forceField_" }, 0.7f) },
        { "purple_merge",   (new[] { "explosionCrunch_" }, 0.7f) },
        { "purple_fire",    (new[] { "laserLarge_" }, 0.9f) },
        { "purple_blast",   (new[] { "lowFrequency_explosion_", "explosionCrunch_" }, 1f) },
        { "enemy_swing",    (new[] { "swish" }, 0.6f) },
        { "enemy_hit",      (new[] { "impactPunch_medium_", "impactPunch_heavy_" }, 0.7f) },
        { "enemy_die",      (new[] { "impactSoft_heavy_" }, 0.8f) },
        { "orb_cast",       (new[] { "laserSmall_", "laserRetro_" }, 0.6f) },
        { "orb_burst",      (new[] { "explosionCrunch_" }, 0.6f) },
        { "bomb_blast",     (new[] { "lowFrequency_explosion_", "explosionCrunch_" }, 1f) },
        { "boulder_hit",    (new[] { "impactMining_", "impactWood_heavy_" }, 0.8f) },
        { "floor_collapse", (new[] { "impactMining_", "lowFrequency_explosion_" }, 0.9f) },
        { "player_hurt",    (new[] { "impactPunch_heavy_" }, 0.9f) },
        { "heart_pickup",   (new[] { "impactBell_heavy_", "handleCoins" }, 0.5f) },
        { "book_open",      (new[] { "bookOpen" }, 0.8f) },
        { "book_close",     (new[] { "bookClose" }, 0.8f) },
        { "book_flip",      (new[] { "bookFlip" }, 0.8f) },
        { "ui_click",       (new[] { "metalClick" }, 0.7f) },
        { "ui_confirm",     (new[] { "metalLatch" }, 0.8f) },
        { "heal",           (new[] { "forceField_", "impactBell_heavy_" }, 0.8f) },
        { "sword_block",    (new[] { "impactBell_heavy_", "impactPunch_heavy_" }, 0.9f) },
        { "dial_clang",     (new[] { "impactBell_heavy_" }, 0.8f) },
        { "slam",           (new[] { "lowFrequency_explosion_" }, 1f) },
        { "slam_hit",       (new[] { "impactPunch_heavy_" }, 1f) },
        { "dial_crack",     (new[] { "impactGlass_heavy_" }, 0.9f) },
        { "tutorial_step",  (new[] { "impactBell_heavy_" }, 0.45f) },
    };

    private static Dictionary<string, List<AudioClip>> byKey;
    private static readonly Dictionary<string, AudioClip> lastPlayed = new Dictionary<string, AudioClip>();
    private static GameObject host;
    private static readonly List<AudioSource> pool = new List<AudioSource>();

    public static float Volume = 1f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        UnityEngine.SceneManagement.SceneManager.sceneLoaded += (s, m) => AddFootsteps();
        AddFootsteps();
    }

    private static void AddFootsteps()
    {
        var player = Object.FindAnyObjectByType<FirstPersonController>();
        if (player != null && player.GetComponent<PlayerFootsteps>() == null) player.gameObject.AddComponent<PlayerFootsteps>();
    }

    private static void Load()
    {
        byKey = new Dictionary<string, List<AudioClip>>();
        AudioClip[] all = Resources.LoadAll<AudioClip>("Sfx");
        foreach (var kv in Table)
        {
            var list = new List<AudioClip>();
            foreach (string prefix in kv.Value.prefixes)
            {
                foreach (AudioClip c in all)
                    if (c != null && c.name.StartsWith(prefix, System.StringComparison.OrdinalIgnoreCase)) list.Add(c);
                if (list.Count > 0) break;
            }
            byKey[kv.Key] = list;
        }
    }

    private static AudioClip Pick(string key, out float baseVolume)
    {
        baseVolume = 1f;
        if (byKey == null) Load();
        if (!byKey.TryGetValue(key, out List<AudioClip> list) || list.Count == 0) return null;
        baseVolume = Table[key].volume;
        lastPlayed.TryGetValue(key, out AudioClip last);
        AudioClip clip = list[Random.Range(0, list.Count)];
        if (clip == last && list.Count > 1) clip = list[(list.IndexOf(clip) + 1 + Random.Range(0, list.Count - 1)) % list.Count];
        lastPlayed[key] = clip;
        return clip;
    }

    private static AudioSource Source()
    {
        if (host == null)
        {
            host = new GameObject("Sfx");
            Object.DontDestroyOnLoad(host);
            pool.Clear();
        }
        foreach (AudioSource s in pool)
            if (s != null && !s.isPlaying && !s.loop) return s;
        var go = new GameObject("Sfx Voice");
        go.transform.SetParent(host.transform, false);
        var src = go.AddComponent<AudioSource>();
        src.playOnAwake = false;
        pool.Add(src);
        return src;
    }

    public static AudioSource Play(string key, float volume = 1f, float pitch = 1f, float pitchJitter = 0.08f)
    {
        AudioClip clip = Pick(key, out float baseVol);
        if (clip == null) return null;
        AudioSource s = Source();
        s.transform.position = Vector3.zero;
        s.spatialBlend = 0f;
        return Fire(s, clip, baseVol * volume, pitch, pitchJitter);
    }

    public static AudioSource PlayAt(string key, Vector3 position, float volume = 1f, float pitch = 1f, float pitchJitter = 0.08f, float range = 45f)
    {
        AudioClip clip = Pick(key, out float baseVol);
        if (clip == null) return null;
        AudioSource s = Source();
        s.transform.position = position;
        s.spatialBlend = 1f;
        s.rolloffMode = AudioRolloffMode.Linear;
        s.minDistance = 3f;
        s.maxDistance = range;
        s.dopplerLevel = 0f;
        return Fire(s, clip, baseVol * volume, pitch, pitchJitter);
    }

    private static AudioSource Fire(AudioSource s, AudioClip clip, float volume, float pitch, float jitter)
    {
        s.loop = false;
        s.clip = clip;
        s.volume = Mathf.Clamp01(volume * Volume);
        s.pitch = pitch * (1f + Random.Range(-jitter, jitter));
        s.Play();
        return s;
    }

    public static AudioSource Loop(string key, float volume = 1f, float pitch = 1f)
    {
        AudioClip clip = Pick(key, out float baseVol);
        if (clip == null) return null;
        AudioSource s = Source();
        s.spatialBlend = 0f;
        s.clip = clip;
        s.loop = true;
        s.volume = Mathf.Clamp01(baseVol * volume * Volume);
        s.pitch = pitch;
        s.Play();
        return s;
    }

    public static void StopLoop(AudioSource s)
    {
        if (s == null) return;
        s.Stop();
        s.loop = false;
    }
}
