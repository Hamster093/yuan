using UnityEngine;

/// <summary>
/// 屏幕震动：挂在相机上，外部用 Shake(强度) 触发。
/// 只做位置偏移，不改旋转——相机是角色的子物体，
/// 一旦覆盖 localRotation 会让相机朝向跟着角色转，输入方向跟着转，形成自旋。
/// </summary>
[DefaultExecutionOrder(100)] // 必须晚于 PlayerCamera 执行，才能在其姿态之上叠加
public sealed class CameraShake : MonoBehaviour
{
    [SerializeField, Min(0.01f), Tooltip("震动衰减速度，越大衰减越快")]
    private float decay = 6f;

    [SerializeField, Min(0f), Tooltip("最大位移（米）")]
    private float maxOffset = 0.18f;

    private float _trauma;

    /// <summary>触发一次震动，amount 0~1。</summary>
    public void Shake(float amount)
    {
        _trauma = Mathf.Clamp01(_trauma + amount);
    }

    private static CameraShake _main;

    /// <summary>对主相机触发震动，找不到就忽略。</summary>
    public static void ShakeMain(float amount)
    {
        if (_main == null && Camera.main != null)
        {
            _main = Camera.main.GetComponent<CameraShake>();
        }

        if (_main != null) _main.Shake(amount);
    }

    private void LateUpdate()
    {
        if (_trauma <= 0f) return;

        _trauma = Mathf.Max(0f, _trauma - decay * Time.unscaledDeltaTime);

        float strength = _trauma * _trauma;

        float x = (Mathf.PerlinNoise(Time.unscaledTime * 25f, 0f) - 0.5f) * 2f;
        float y = (Mathf.PerlinNoise(0f, Time.unscaledTime * 25f) - 0.5f) * 2f;

        // PlayerCamera 这一帧刚写好的位置作为基准，叠加偏移；下一帧它会把位置重写回去
        transform.position += new Vector3(x, y, 0f) * (maxOffset * strength);
    }
}
