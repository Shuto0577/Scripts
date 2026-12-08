using UnityEngine;
using System.Collections.Generic;

public interface IBarrierPattern
{
    void Spawn(BarrierManager manager, Vector3 center, Quaternion rotation, BarrierSettings settings, List<GameObject> prefabs = null);

    /// <summary>
    /// 動的生成されるバリアの事前警告エフェクト等を適切な位置・角度で表示するための座標取得
    /// </summary>
    List<(Vector3 position, float angle)> GetSpawnPositions(Vector3 center, Quaternion rotation, BarrierSettings settings, List<GameObject> prefabs = null);
}
