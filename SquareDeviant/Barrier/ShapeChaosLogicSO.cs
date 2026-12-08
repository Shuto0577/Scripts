using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "ChaosLogic", menuName = "SquareWar/Logic/Chaos")]
public class ShapeChaosLogicSO : BaseBarrierPatternSO
{
    // 軌道予測表示（警告エフェクト）と実際の生成位置がランダム性によりズレるのを防ぐため、計算結果をキャッシュする
    [System.NonSerialized]
    private Queue<List<(Vector3 pos, float angle)>> _positionsQueue = new Queue<List<(Vector3 pos, float angle)>>();

    public override void Spawn(BarrierManager manager, Vector3 center, Quaternion rotation, BarrierSettings settings, List<GameObject> overridePrefabs = null)
    {
        if (_positionsQueue.Count > 0)
        {
            var cachedPositions = _positionsQueue.Dequeue();
            // 警告表示後から実生成までの間に設定が変更された場合、古いキャッシュによる不正な動作を防ぐためのフェイルセーフ
            if (cachedPositions.Count == settings.count)
            {
                foreach (var p in cachedPositions)
                {
                    manager.SpawnBarrier(GetRandomPrefab(overridePrefabs), p.pos, new Vector3(0, 0, p.angle), false);
                }
                return;
            }
        }

        float z = -Camera.main.transform.position.z;
        // 画面比率やアスペクト比から逆算された安全マージン（画面外に見切れないための固定比率）
        float marginRatio = 1f / 4.284f;

        Vector3 leftBottom = Camera.main.ViewportToWorldPoint(new Vector3(marginRatio, 0f, z));
        Vector3 rightTop = Camera.main.ViewportToWorldPoint(new Vector3(1f - marginRatio, 1f, z));

        float minScreenX = leftBottom.x;
        float maxScreenX = rightTop.x;
        float minScreenY = leftBottom.y;
        float maxScreenY = rightTop.y;

        for (int i = 0; i < settings.count; i++)
        {
            Vector3 randPos = new Vector3(Random.Range(minScreenX, maxScreenX), Random.Range(minScreenY, maxScreenY), 0);
            manager.SpawnBarrier(GetRandomPrefab(overridePrefabs), randPos, new Vector3(0, 0, Random.Range(0, 360)), false);
        }
    }

    public override List<(Vector3 position, float angle)> GetSpawnPositions(Vector3 center, Quaternion rotation, BarrierSettings settings, List<GameObject> overridePrefabs = null)
    {
        float z = -Camera.main.transform.position.z;
        float marginRatio = 1f / 4.284f;

        Vector3 leftBottom = Camera.main.ViewportToWorldPoint(new Vector3(marginRatio, 0f, z));
        Vector3 rightTop = Camera.main.ViewportToWorldPoint(new Vector3(1f - marginRatio, 1f, z));

        float minScreenX = leftBottom.x;
        float maxScreenX = rightTop.x;
        float minScreenY = leftBottom.y;
        float maxScreenY = rightTop.y;

        var result = new List<(Vector3 position, float angle)>();
        for (int i = 0; i < settings.count; i++)
        {
            Vector3 randPos = new Vector3(Random.Range(minScreenX, maxScreenX), Random.Range(minScreenY, maxScreenY), 0);
            result.Add((randPos, Random.Range(0, 360)));
        }

        _positionsQueue.Enqueue(result);

        return result;
    }
}