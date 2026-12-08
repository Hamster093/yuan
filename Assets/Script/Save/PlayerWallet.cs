using System;
using UnityEngine;

/// <summary>
/// 金币（摩拉）。以后掉落、商店、抽卡都走这里，别在各处自己存一个 int。
/// </summary>
public sealed class PlayerWallet : MonoBehaviour
{
    [SerializeField, Min(0), Tooltip("初始金币；演示阶段直接给足")]
    private int gold = 9999999;

    public event Action<int> Changed;

    public int Gold => gold;

    /// <summary>读档用：直接设置余额（不走加减）。</summary>
    public void SetGold(int amount)
    {
        gold = Mathf.Max(0, amount);
        Changed?.Invoke(gold);
    }

    public bool CanAfford(int amount)
    {
        return amount <= 0 || gold >= amount;
    }

    public void Add(int amount)
    {
        if (amount == 0) return;

        gold = Mathf.Max(0, gold + amount);
        Changed?.Invoke(gold);

        if (amount > 0) GoldNotifications.Notify(amount);
    }

    /// <summary>加钱但不弹全局 +N 提示（用于采集这类已有专门提示的场合）。</summary>
    public void AddSilent(int amount)
    {
        if (amount == 0) return;

        gold = Mathf.Max(0, gold + amount);
        Changed?.Invoke(gold);
    }

    /// <summary>够就扣并返回 true，不够返回 false（不扣）。</summary>
    public bool TrySpend(int amount)
    {
        if (amount <= 0) return true;
        if (gold < amount) return false;

        gold -= amount;
        Changed?.Invoke(gold);

        return true;
    }
}
