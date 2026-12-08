using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// Quaternion の項目を、角度の表示と「物の軸まわりに回す」ボタンで編集できるようにする印
    /// （描画は Editor/RotationFieldDrawer）。
    /// 保存はクォータニオンのままなので、オイラー角のようにジンバルロックで思った向きにできなくなることがない。
    /// </summary>
    public class RotationFieldAttribute : PropertyAttribute
    {
    }
}
