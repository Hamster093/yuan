using UnityEngine;

/// <summary>数字键 1~9 切换角色（只切已拥有的）。</summary>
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

        for (int i = 1; i <= 9; i++)
        {
            if (!Input.GetKeyDown(KeyCode.Alpha0 + i)) continue;

            CharacterRoster.SwitchByIndex(i);
            return;
        }
    }
}
