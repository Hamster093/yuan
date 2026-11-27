using System;

/// <summary>
/// 屏幕交互提示：谁想让玩家看到"按 F 开始战斗"就调 Show，用完调 Hide。
/// HUD 会订阅这个变化并把文字显示在屏幕中央偏下。
/// </summary>
public static class InteractionPrompt
{
    public static event Action<string> Changed;

    public static string Current { get; private set; }

    public static void Show(string text)
    {
        if (Current == text) return;

        Current = text;
        Changed?.Invoke(text);
    }

    public static void Hide()
    {
        Show(null);
    }
}
