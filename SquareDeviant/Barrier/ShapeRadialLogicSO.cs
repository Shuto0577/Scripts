using System.Collections.Generic;
using UnityEngine;

[CreateAssetMenu(fileName = "RadialLogic", menuName = "SquareWar/Logic/Radial")]
public class ShapeRadialLogicSO : BaseBarrierPatternSO
{
    public override void Spawn(BarrierManager manager, Vector3 center, Quaternion rotation, BarrierSettings settings, List<GameObject> overridePrefabs = null)
    {
        if (settings.shape == ShapeType.Square)
        {
            SpawnSquareShape(manager, center, rotation, settings, overridePrefabs);
        }
        else
        {
            SpawnCircleShape(manager, center, rotation, settings, overridePrefabs);
        }
    }

    public override List<(Vector3 position, float angle)> GetSpawnPositions(Vector3 center, Quaternion rotation, BarrierSettings settings, List<GameObject> overridePrefabs = null)
    {
        var result = new List<(Vector3 position, float angle)>();
        if (settings.shape == ShapeType.Square)
        {
            Quaternion baseRot = settings.faceEnemy ? rotation : Quaternion.identity;
            int countPerEdge = Mathf.Max(1, settings.count / 4);

            for (int L = 0; L < settings.layers; L++)
            {
                float currentRadius = settings.radius + (L * settings.layerSpacing);
                float r = currentRadius;
                Vector3 tl = new Vector3(-r, r, 0);
                Vector3 tr = new Vector3(r, r, 0);
                Vector3 br = new Vector3(r, -r, 0);
                Vector3 bl = new Vector3(-r, -r, 0);

                bool drawBottom = !settings.faceEnemy;
                CollectSquareEdge(result, center, baseRot, countPerEdge, tl, tr, 0f);
                CollectSquareEdge(result, center, baseRot, countPerEdge, tr, br, 90f);
                if (drawBottom) CollectSquareEdge(result, center, baseRot, countPerEdge, br, bl, 0f);
                CollectSquareEdge(result, center, baseRot, countPerEdge, bl, tl, 90f);
            }
        }
        else
        {
            float centerAngle = settings.faceEnemy ? 90f : 0f;
            Quaternion baseRot = settings.faceEnemy ? rotation : Quaternion.identity;

            for (int L = 0; L < settings.layers; L++)
            {
                float currentRadius = settings.radius + (L * settings.layerSpacing);
                for (int i = 0; i < settings.count; i++)
                {
                    float angleStep = settings.arcAngle / (settings.arcAngle >= 360 ? settings.count : Mathf.Max(1, settings.count - 1));
                    float angle = centerAngle - (settings.arcAngle / 2f) + (i * angleStep);
                    float rad = angle * Mathf.Deg2Rad;
                    Vector3 offset = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0) * currentRadius;
                    Vector3 spawnPos = center + (baseRot * offset);
                    result.Add((spawnPos, angle + 90f));
                }
            }
        }
        return result;
    }

    private void SpawnSquareShape(BarrierManager manager, Vector3 center, Quaternion rotation, BarrierSettings settings, List<GameObject> overridePrefabs)
    {
        Quaternion baseRot = settings.faceEnemy ? rotation : Quaternion.identity;

        // 四角形の各辺に均等にバリアを配置するための分割数計算
        int countPerEdge = Mathf.Max(1, settings.count / 4);

        for (int L = 0; L < settings.layers; L++)
        {
            float currentRadius = settings.radius + (L * settings.layerSpacing);
            bool isReverse = settings.alternate && L % 2 != 0;

            bool drawTop = true;
            bool drawRight = true;
            bool drawBottom = true;
            bool drawLeft = true;

            // 敵の背後（画面外）など不要な方向へのバリア生成を省略し、負荷を軽減・視認性を向上させるため
            if (settings.faceEnemy)
            {
                drawBottom = false;
            }

            float r = currentRadius;
            Vector3 tl = new Vector3(-r, r, 0);
            Vector3 tr = new Vector3(r, r, 0);
            Vector3 br = new Vector3(r, -r, 0);
            Vector3 bl = new Vector3(-r, -r, 0);

            if (drawTop) SpawnSquareEdge(manager, center, baseRot, settings, isReverse, overridePrefabs, countPerEdge, tl, tr, 0f);
            if (drawRight) SpawnSquareEdge(manager, center, baseRot, settings, isReverse, overridePrefabs, countPerEdge, tr, br, 90f);
            if (drawBottom) SpawnSquareEdge(manager, center, baseRot, settings, isReverse, overridePrefabs, countPerEdge, br, bl, 0f);
            if (drawLeft) SpawnSquareEdge(manager, center, baseRot, settings, isReverse, overridePrefabs, countPerEdge, bl, tl, 90f);
        }
    }

    private void SpawnSquareEdge(BarrierManager manager, Vector3 center, Quaternion baseRot, BarrierSettings settings, bool isReverse, List<GameObject> overridePrefabs, int countPerEdge, Vector3 startLocal, Vector3 endLocal, float normalAngle)
    {
        for (int i = 0; i < countPerEdge; i++)
        {
            float t = (i + 0.5f) / countPerEdge;
            Vector3 offset = Vector3.Lerp(startLocal, endLocal, t);

            Vector3 spawnPos = center + (baseRot * offset);
            Quaternion barrierRot = baseRot * Quaternion.Euler(0, 0, normalAngle);

            GameObject obj = manager.SpawnBarrier(GetRandomPrefab(overridePrefabs), spawnPos, barrierRot.eulerAngles, settings.followEnemy);

            ApplyOrbitMovement(obj, center, settings, isReverse);
        }
    }

    private void CollectSquareEdge(List<(Vector3, float)> result, Vector3 center, Quaternion baseRot, int countPerEdge, Vector3 startLocal, Vector3 endLocal, float normalAngle)
    {
        for (int i = 0; i < countPerEdge; i++)
        {
            float t = (i + 0.5f) / countPerEdge;
            Vector3 offset = Vector3.Lerp(startLocal, endLocal, t);
            Vector3 spawnPos = center + (baseRot * offset);
            Quaternion barrierRot = baseRot * Quaternion.Euler(0, 0, normalAngle);
            result.Add((spawnPos, barrierRot.eulerAngles.z));
        }
    }

    private void SpawnCircleShape(BarrierManager manager, Vector3 center, Quaternion rotation, BarrierSettings settings, List<GameObject> overridePrefabs)
    {
        float centerAngle = settings.faceEnemy ? 90f : 0f;
        Quaternion baseRot = settings.faceEnemy ? rotation : Quaternion.identity;

        for (int L = 0; L < settings.layers; L++)
        {
            float currentRadius = settings.radius + (L * settings.layerSpacing);
            bool isReverse = settings.alternate && L % 2 != 0;

            for (int i = 0; i < settings.count; i++)
            {
                float angleStep = settings.arcAngle / (settings.arcAngle >= 360 ? settings.count : Mathf.Max(1, settings.count - 1));
                float angle = centerAngle - (settings.arcAngle / 2f) + (i * angleStep);
                float rad = angle * Mathf.Deg2Rad;

                Vector3 offset = new Vector3(Mathf.Cos(rad), Mathf.Sin(rad), 0) * currentRadius;
                float barrierAngle = angle + 90f;

                Vector3 spawnPos = center + (baseRot * offset);
                Quaternion barrierRot = baseRot * Quaternion.Euler(0, 0, barrierAngle);

                GameObject obj = manager.SpawnBarrier(GetRandomPrefab(overridePrefabs), spawnPos, barrierRot.eulerAngles, settings.followEnemy);

                ApplyOrbitMovement(obj, center, settings, isReverse);
            }
        }
    }

    private void ApplyOrbitMovement(GameObject obj, Vector3 center, BarrierSettings settings, bool isReverse)
    {
        if (settings.movement == MovementType.Orbiting)
        {
            var mover = obj.AddComponent<OrbitBarrierMover>();
            mover.speed = isReverse ? -settings.speed : settings.speed;
            mover.centerOffset = center;
            mover.useTransformCenter = false;

            if (obj.transform.parent != null)
            {
                mover.centerTransform = obj.transform.parent;
                mover.useTransformCenter = true;
            }
        }
    }
}