using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 任务目录：把所有 QuestData 收在一张表里，放在 Resources 下，
/// 这样即使场景里没有 QuestManager，运行时也能自动创建并加载全部任务。
///
/// 由 Tools/任务/同步任务目录 生成/更新（生成任务时也会顺带同步）。
/// </summary>
[CreateAssetMenu(menuName = "任务/任务目录", fileName = "QuestCatalog")]
public sealed class QuestCatalog : ScriptableObject
{
    [SerializeField] private List<QuestData> quests = new List<QuestData>();

    public IReadOnlyList<QuestData> Quests => quests;
}
