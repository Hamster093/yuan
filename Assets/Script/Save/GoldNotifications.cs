using System;

/// <summary>
/// 金币获得广播：PlayerWallet.Add 时发一条，界面（GoldToast）订阅后弹提示。
/// 用静态事件是为了让 UI 不必持有场景里的 wallet 引用。
/// </summary>
public static class GoldNotifications
{
    public static event Action<int> Gained;

    public static void Notify(int amount)
    {
        if (amount <= 0) return;

        Gained?.Invoke(amount);
    }
}
