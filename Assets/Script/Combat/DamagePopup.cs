using System.Collections.Generic;
using UnityEngine;

/// <summary>伤害飘字：任何地方调 DamagePopup.Spawn 即可，由 HUD 负责渲染。</summary>
public static class DamagePopup
{
    public struct Entry
    {
        public Vector3 worldPosition;
        public int amount;
        public float spawnTime;
        public bool critical;
    }

    private static readonly List<Entry> Pending = new List<Entry>();

    public static void Spawn(Vector3 worldPosition, int amount, bool critical = false)
    {
        Pending.Add(new Entry
        {
            worldPosition = worldPosition,
            amount = amount,
            spawnTime = Time.time,
            critical = critical,
        });
    }

    public static int Drain(List<Entry> into)
    {
        int count = Pending.Count;
        if (count > 0)
        {
            into.AddRange(Pending);
            Pending.Clear();
        }

        return count;
    }
}
