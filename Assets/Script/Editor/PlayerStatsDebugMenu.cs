using UnityEditor;
using UnityEngine;

/// <summary>
/// 诊断：打印玩家属性链路（基础攻击 / 装备加成 / 等级加成 / 最终攻击），
/// 以及 MeleeAttack 拿到的 PlayerStats 是不是同一个。
///
/// 菜单：Tools/调试/打印玩家属性链路（Play 模式可用）
/// </summary>
public static class PlayerStatsDebugMenu
{
    [MenuItem("Tools/调试/打印玩家属性链路", false, 200)]
    public static void Dump()
    {
        var players = Object.FindObjectsOfType<Player>(true);

        if (players.Length == 0)
        {
            Debug.LogWarning("[DEBUG] 场景里没有 Player（Play 模式下才有效）");
            return;
        }

        foreach (var player in players)
        {
            var statsList = player.GetComponentsInChildren<PlayerStats>(true);

            Debug.Log($"[DEBUG] Player={player.name}，PlayerStats 数量={statsList.Length}", player);

            foreach (var stats in statsList)
            {
                Debug.Log($"[DEBUG]  - {stats.name}：基础 {stats.BaseAttack:0.#} + 装备 {stats.EquipmentAttackBonus:0.#} "
                          + $"+ 等级 {stats.LevelAttackBonus:0.#} = 最终攻击 {stats.Attack:0.#}，"
                          + $"生命 {stats.MaxHealth:0.#}，防御 {stats.Defense:0.#}", stats);
            }

            var equipment = player.GetComponent<PlayerEquipment>();

            if (equipment == null)
            {
                Debug.LogWarning("[DEBUG]  Player 上没有 PlayerEquipment —— 装备不会加属性", player);
            }
            else
            {
                string equipped = string.Empty;

                foreach (var slot in System.Enum.GetValues(typeof(PlayerEquipment.Slot)))
                {
                    var id = equipment.GetEquippedId((PlayerEquipment.Slot)slot);
                    if (!string.IsNullOrEmpty(id)) equipped += $"\n    {slot} = {id}";
                }

                Debug.Log($"[DEBUG]  装备栏：{(string.IsNullOrEmpty(equipped) ? "（空）" : equipped)}", equipment);
            }

            var level = player.GetComponent<PlayerLevel>();
            Debug.Log($"[DEBUG]  等级：{(level != null ? level.Level.ToString() : "无 PlayerLevel")}", player);

            var melee = player.GetComponentsInChildren<MeleeAttack>(true);
            Debug.Log($"[DEBUG]  MeleeAttack 数量={melee.Length}", player);
        }
    }
}
