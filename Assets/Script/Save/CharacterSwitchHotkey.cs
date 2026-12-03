using UnityEngine;

/// <summary>
/// 数字键 1~9 切换角色（只切已拥有的）。
/// 调试：按 0 解锁全部角色；按 Tab 打印当前拥有/出战状态。
/// </summary>
public sealed class CharacterSwitchHotkey : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Bootstrap()
    {
        if (FindObjectOfType<CharacterSwitchHotkey>() != null) return;

        var go = new GameObject("[CharacterSwitchHotkey]");
        DontDestroyOnLoad(go);
        go.AddComponent<CharacterSwitchHotkey>();
    }

    private void Update()
    {
        if (DialogueUI.IsOpen) return;

        // 调试：0 = 解锁全部角色
        if (Input.GetKeyDown(KeyCode.Alpha0))
        {
            foreach (var character in CharacterRoster.All)
            {
                CharacterRoster.Grant(character.CharacterId);
            }

            FloatingToast.Show("已解锁全部角色");
            return;
        }

        if (Input.GetKeyDown(KeyCode.Tab))
        {
            string owned = string.Join("，", CharacterRoster.SnapshotOwned());
            FloatingToast.Show($"已拥有：{owned}　当前：{CharacterRoster.CurrentId}");
            return;
        }

        for (int i = 1; i <= 9; i++)
        {
            if (!Input.GetKeyDown(KeyCode.Alpha0 + i)) continue;

            if (!CharacterRoster.SwitchByIndex(i))
            {
                FloatingToast.Show($"第 {i} 个角色未拥有（按 0 解锁全部）");
            }

            return;
        }
    }
}
