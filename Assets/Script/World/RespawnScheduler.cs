using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// 简单的延时调度器：给采集物这类"隐藏后等冷却恢复"的对象用。
///
/// 为什么不用对象自己的协程：采集物隐藏后（SetActive(false)）协程会停，
/// 所以计时必须放在一个常驻的宿主上。
/// </summary>
public static class RespawnScheduler
{
    private static Runner _runner;

    public static void Schedule(float delay, Action action)
    {
        if (action == null) return;

        if (_runner == null)
        {
            var go = new GameObject("[RespawnScheduler]");
            UnityEngine.Object.DontDestroyOnLoad(go);
            _runner = go.AddComponent<Runner>();
        }

        _runner.Run(delay, action);
    }

    private sealed class Runner : MonoBehaviour
    {
        public void Run(float delay, Action action)
        {
            StartCoroutine(Wait(delay, action));
        }

        private IEnumerator Wait(float delay, Action action)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay);

            action();
        }
    }
}
