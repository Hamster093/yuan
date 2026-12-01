using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 金币显示的统一绑定：订阅 PlayerWallet.Changed，事件驱动刷新，不再每帧轮询。
///
/// 用法一（拖到场景里的 Text 上）：
///   WalletLabel 组件 → 指定 wallet 和 text
/// 用法二（代码里动态创建）：
///   WalletLabel.Bind(wallet, text, "金币 ");
/// 需要手动全刷时调 WalletLabel.RefreshAll()。
/// </summary>
[DisallowMultipleComponent]
public sealed class WalletLabel : MonoBehaviour
{
    private static readonly List<WalletLabel> Active = new List<WalletLabel>();

    [SerializeField, Tooltip("金币来源；留空自动在场景里找")]
    private PlayerWallet wallet;

    [SerializeField, Tooltip("显示文字；留空自动取子物体/自身的 Text")]
    private Text label;

    [SerializeField, Tooltip("前缀，例如 \"金币 \"")]
    private string prefix = "";

    private bool _subscribed;

    private void Awake()
    {
        Resolve();
    }

    private void OnEnable()
    {
        Resolve();
        Subscribe();

        if (!Active.Contains(this)) Active.Add(this);

        Refresh();
    }

    private void OnDisable()
    {
        Unsubscribe();
        Active.Remove(this);
    }

    private void Resolve()
    {
        if (wallet == null) wallet = FindObjectOfType<PlayerWallet>(true);
        if (label == null) label = GetComponent<Text>() ?? GetComponentInChildren<Text>(true);
    }

    private void Subscribe()
    {
        if (_subscribed || wallet == null) return;

        wallet.Changed += OnGoldChanged;
        _subscribed = true;
    }

    private void Unsubscribe()
    {
        if (!_subscribed || wallet == null) return;

        wallet.Changed -= OnGoldChanged;
        _subscribed = false;
    }

    private void OnGoldChanged(int gold)
    {
        Apply(gold);
    }

    /// <summary>立即刷一次（面板打开、读档后可用）。</summary>
    public void Refresh()
    {
        Apply(wallet != null ? wallet.Gold : 0);
    }

    private void Apply(int gold)
    {
        if (label == null) return;

        label.text = prefix + gold;
    }

    /// <summary>把所有已注册的金币文本刷一遍（读档、传送等场景切换后调）。</summary>
    public static void RefreshAll()
    {
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            if (Active[i] == null)
            {
                Active.RemoveAt(i);
                continue;
            }

            Active[i].Refresh();
        }
    }

    /// <summary>代码里动态创建金币文本时用它绑定（返回组件，可空）。</summary>
    public static WalletLabel Bind(PlayerWallet source, Text target, string textPrefix = "")
    {
        if (target == null) return null;

        var label = target.GetComponent<WalletLabel>();
        if (label == null) label = target.gameObject.AddComponent<WalletLabel>();

        label.wallet = source;
        label.label = target;
        label.prefix = textPrefix;

        label.Resolve();
        label.Subscribe();
        label.Refresh();

        return label;
    }
}
