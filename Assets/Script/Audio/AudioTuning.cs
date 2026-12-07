using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public sealed class AudioTuningEntry
{
    public string key;
    public float volume = 1f;
    public float delay;
}

[Serializable]
public sealed class AudioTuningData
{
    public List<AudioTuningEntry> entries = new List<AudioTuningEntry>();
}

/// <summary>
/// 音频调参：每个音效一个 key，控制播放音量与延后触发时间。
/// 数据在 Resources/Audio/audio_tuning.json，用 Tools/音频/音效调参 编辑。
/// </summary>
public static class AudioTuning
{
    public const string ResourcePath = "Audio/audio_tuning";

    public static readonly string[] Keys =
    {
        "bgm", "swing", "hit", "skill1", "exertion",
        "hurt", "death", "run", "ui", "chest", "gather",
    };

    private static readonly Dictionary<string, AudioTuningEntry> Defaults = new Dictionary<string, AudioTuningEntry>
    {
        { "bgm", new AudioTuningEntry { key = "bgm", volume = 0.8f } },
        { "swing", new AudioTuningEntry { key = "swing", volume = 0.80f } },
        { "hit", new AudioTuningEntry { key = "hit", volume = 0.90f } },
        { "skill1", new AudioTuningEntry { key = "skill1", volume = 0.80f } },
        { "exertion", new AudioTuningEntry { key = "exertion", volume = 0.70f } },
        { "hurt", new AudioTuningEntry { key = "hurt", volume = 0.80f } },
        { "death", new AudioTuningEntry { key = "death", volume = 0.90f } },
        { "run", new AudioTuningEntry { key = "run", volume = 0.45f } },
        { "ui", new AudioTuningEntry { key = "ui", volume = 0.55f } },
        { "chest", new AudioTuningEntry { key = "chest", volume = 0.70f } },
        { "gather", new AudioTuningEntry { key = "gather", volume = 0.60f } },
    };

    private static Dictionary<string, AudioTuningEntry> _map;
    private static readonly Dictionary<string, AudioTuningEntry> Runtime = new Dictionary<string, AudioTuningEntry>();

    public static float Volume(string key, float fallback)
    {
        if (Runtime.TryGetValue(key, out var live)) return live.volume;

        var entry = Get(key);
        return entry != null ? entry.volume : fallback;
    }

    public static float Delay(string key)
    {
        if (Runtime.TryGetValue(key, out var live)) return Mathf.Max(0f, live.delay);

        var entry = Get(key);
        return entry != null ? Mathf.Max(0f, entry.delay) : 0f;
    }

    /// <summary>调参窗口实时覆盖：不写盘也能立刻影响 BGM/跑步与下一次音效。</summary>
    public static void SetRuntime(string key, float volume, float delay)
    {
        if (string.IsNullOrEmpty(key)) return;

        Runtime[key] = new AudioTuningEntry
        {
            key = key,
            volume = volume,
            delay = delay,
        };
    }

    public static void ClearRuntime()
    {
        Runtime.Clear();
    }

    /// <summary>窗口/重载用：读当前 json，缺失项补默认值。</summary>
    public static AudioTuningData LoadData()
    {
        var data = LoadRaw();

        if (data == null) data = new AudioTuningData();

        if (data.entries == null) data.entries = new List<AudioTuningEntry>();

        foreach (var key in Keys)
        {
            if (Find(data, key) == null)
            {
                data.entries.Add(new AudioTuningEntry
                {
                    key = key,
                    volume = Defaults[key].volume,
                    delay = Defaults[key].delay,
                });
            }
        }

        return data;
    }

    public static void Reload()
    {
        _map = null;
    }

    private static AudioTuningEntry Get(string key)
    {
        EnsureMap();
        return _map.TryGetValue(key, out var entry) ? entry : null;
    }

    private static void EnsureMap()
    {
        if (_map != null) return;

        _map = new Dictionary<string, AudioTuningEntry>();

        foreach (var pair in Defaults)
        {
            _map[pair.Key] = new AudioTuningEntry
            {
                key = pair.Value.key,
                volume = pair.Value.volume,
                delay = pair.Value.delay,
            };
        }

        var data = LoadRaw();

        if (data?.entries == null) return;

        foreach (var entry in data.entries)
        {
            if (entry == null || string.IsNullOrEmpty(entry.key)) continue;
            _map[entry.key] = entry;
        }
    }

    private static AudioTuningData LoadRaw()
    {
        var asset = Resources.Load<TextAsset>(ResourcePath);

        if (asset == null || string.IsNullOrEmpty(asset.text)) return null;

        try
        {
            return JsonUtility.FromJson<AudioTuningData>(asset.text);
        }
        catch (Exception exception)
        {
            Debug.LogWarning($"[AUDIO] 读取 {ResourcePath} 失败：{exception.Message}");
            return null;
        }
    }

    private static AudioTuningEntry Find(AudioTuningData data, string key)
    {
        foreach (var entry in data.entries)
        {
            if (entry != null && entry.key == key) return entry;
        }

        return null;
    }
}
