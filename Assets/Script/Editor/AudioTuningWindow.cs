using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 每个音效单独调音量与延迟触发。数据写入 Resources/Audio/audio_tuning.json。
/// 菜单：Tools/音频/音效调参
/// </summary>
public sealed class AudioTuningWindow : EditorWindow
{
    private const string JsonPath = "Assets/Resources/Audio/audio_tuning.json";

    private AudioTuningData _data;
    private Vector2 _scroll;

    [MenuItem("Tools/音频/音效调参", false, 200)]
    public static void Open()
    {
        var window = GetWindow<AudioTuningWindow>("音效调参");
        window.minSize = new Vector2(460f, 520f);
        window.Reload();
        window.Show();
    }

    private void OnEnable()
    {
        Reload();
    }

    private void Reload()
    {
        AudioTuning.ClearRuntime();
        _data = AudioTuning.LoadData();
        Repaint();
    }

    private void OnGUI()
    {
        EditorGUILayout.Space(4);

        EditorGUILayout.HelpBox(
            "单个音频文件没有独立音量，这里控制播放时的 AudioSource.volume。\n"
            + "Delay = 延后多少秒触发；战斗音效可以靠它微调“提前/延后”。\n"
            + "BGM 只有主城 GameScenes 播放；延迟对 BGM 无效。",
            MessageType.Info);

        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("重新读取")) Reload();

            if (GUILayout.Button("恢复默认值"))
            {
                _data = new AudioTuningData();

                foreach (var key in AudioTuning.Keys)
                {
                    _data.entries.Add(new AudioTuningEntry
                    {
                        key = key,
                        volume = DefaultVolume(key),
                        delay = 0f,
                    });
                }

                Save();
            }

            GUILayout.FlexibleSpace();
        }

        _scroll = EditorGUILayout.BeginScrollView(_scroll);

        foreach (var key in AudioTuning.Keys)
        {
            var entry = Find(key);

            if (entry == null)
            {
                entry = new AudioTuningEntry { key = key, volume = DefaultVolume(key) };
                _data.entries.Add(entry);
            }

            EditorGUILayout.BeginVertical("box");

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.LabelField(Label(key), GUILayout.Width(220f));
                GUILayout.FlexibleSpace();
                EditorGUILayout.LabelField(key, EditorStyles.miniLabel, GUILayout.Width(80f));
            }

            entry.volume = EditorGUILayout.Slider("音量", entry.volume, 0f, 1.5f);
            entry.delay = EditorGUILayout.Slider("延迟（秒）", entry.delay, 0f, 0.5f);

            // 不按保存也立即生效：BGM/奔跑会实时变化，下一次音效使用新值
            AudioTuning.SetRuntime(entry.key, entry.volume, entry.delay);

            EditorGUILayout.EndVertical();
        }

        EditorGUILayout.EndScrollView();

        EditorGUILayout.Space(4);

        if (GUILayout.Button("保存到 Resources/Audio/audio_tuning.json", GUILayout.Height(30f)))
        {
            Save();
        }
    }

    private void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(JsonPath) ?? "Assets/Resources/Audio");

        File.WriteAllText(JsonPath, JsonUtility.ToJson(_data, true), new UTF8Encoding(false));
        AssetDatabase.Refresh();

        AudioTuning.Reload();

        Debug.Log($"[AUDIO] 已保存音效调参：{JsonPath}");
    }

    private AudioTuningEntry Find(string key)
    {
        foreach (var entry in _data.entries)
        {
            if (entry != null && entry.key == key) return entry;
        }

        return null;
    }

    private static float DefaultVolume(string key)
    {
        switch (key)
        {
            case "bgm": return 0.8f;
            case "swing": return 0.8f;
            case "hit": return 0.9f;
            case "skill1": return 0.8f;
            case "exertion": return 0.7f;
            case "hurt": return 0.8f;
            case "death": return 0.9f;
            case "run": return 0.45f;
            case "ui": return 0.55f;
            case "chest": return 0.7f;
            case "gather": return 0.6f;
            default: return 1f;
        }
    }

    private static string Label(string key)
    {
        switch (key)
        {
            case "bgm": return "主城 BGM";
            case "swing": return "挥砍风声";
            case "hit": return "命中";
            case "skill1": return "技能 1";
            case "exertion": return "通用发力（技能2/冲刺/上挑）";
            case "hurt": return "玩家受击";
            case "death": return "死亡";
            case "run": return "奔跑";
            case "ui": return "UI 点击";
            case "chest": return "开宝箱";
            case "gather": return "采集/播种/收获";
            default: return key;
        }
    }
}
