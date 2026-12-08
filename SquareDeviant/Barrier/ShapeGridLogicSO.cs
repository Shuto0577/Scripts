using UnityEngine;
using System.Collections.Generic;

[CreateAssetMenu(fileName = "GridLogic", menuName = "SquareWar/Logic/Grid")]
public class ShapeGridLogicSO : BaseBarrierPatternSO
{
    public override void Spawn(BarrierManager manager, Vector3 center, Quaternion rotation, BarrierSettings settings, List<GameObject> overridePrefabs = null)
    {
        if (settings.isCrossGrid)
        {
            SpawnCrossGrid(manager, center, rotation, settings, overridePrefabs);
        }
        else
        {
            SpawnPointGrid(manager, center, rotation, settings, overridePrefabs);
        }
    }

    private void SpawnPointGrid(BarrierManager manager, Vector3 center, Quaternion rotation, BarrierSettings settings, List<GameObject> overridePrefabs)
    {
        Vector3 lt = Camera.main.ViewportToWorldPoint(new Vector3(0, 1, 10));
        Vector3 rb = Camera.main.ViewportToWorldPoint(new Vector3(1, 0, 10));
        float sw = rb.x - lt.x;
        float sh = lt.y - rb.y;

        float marginX = sw / Mathf.Max(1, settings.count);
        float loopWidth = sw + marginX;
        float colSpacing = (settings.movement == MovementType.Wrapping)
            ? loopWidth / Mathf.Max(1, settings.count)
            : (settings.fitToScreen ? sw / Mathf.Max(1, settings.count) : settings.radius);

        float marginY = sh / Mathf.Max(1, settings.layers);
        float loopHeight = sh + marginY;
        float rowSpacing = settings.fitToScreen
            ? Mathf.Abs(sh) / (settings.layers + 1)
            : settings.layerSpacing;

        float startX = (settings.movement == MovementType.Wrapping)
            ? lt.x - (marginX * 0.5f) + (colSpacing * 0.5f)
            : (settings.fitToScreen ? lt.x + (colSpacing * 0.5f) : center.x - (colSpacing * (settings.count - 1)) / 2f);

        float startY = settings.fitToScreen
            ? lt.y - rowSpacing
            : center.y + (rowSpacing * (settings.layers - 1)) / 2f;

        for (int r = 0; r < settings.layers; r++)
        {
            float currentY = startY - (r * rowSpacing);

            Vector2 vel;
            if (settings.moveVertically)
            {
                bool isUp = settings.alternate && r % 2 != 0 ? !settings.moveLeftFirst : settings.moveLeftFirst;
                vel = (rotation * (isUp ? Vector2.up : Vector2.down)).normalized * settings.speed;
            }
            else
            {
                bool isLeft = settings.alternate && r % 2 != 0 ? !settings.moveLeftFirst : settings.moveLeftFirst;
                vel = (rotation * (isLeft ? Vector2.left : Vector2.right)).normalized * settings.speed;
            }

            for (int c = 0; c < settings.count; c++)
            {
                float currentX = startX + (c * colSpacing);
                Vector3 pos = new Vector3(currentX, currentY, center.z);
                GameObject obj = manager.SpawnBarrier(GetRandomPrefab(overridePrefabs), pos, rotation.eulerAngles, settings.followEnemy);

                if (settings.movement == MovementType.Wrapping)
                {
                    var mover = obj.GetComponent<WrappingMover>();
                    if (mover == null) mover = obj.AddComponent<WrappingMover>();
                    mover.enabled = true;
                    mover.Initialize2DWrapping(vel, loopWidth, loopHeight, marginX, marginY);
                }
            }
        }
    }

    private void SpawnCrossGrid(BarrierManager manager, Vector3 center, Quaternion rotation, BarrierSettings settings, List<GameObject> overridePrefabs)
    {
        Vector3 lt = Camera.main.ViewportToWorldPoint(new Vector3(0, 1, 10));
        Vector3 rb = Camera.main.ViewportToWorldPoint(new Vector3(1, 0, 10));
        float sw = rb.x - lt.x;
        float sh = lt.y - rb.y;

        float marginX = sw / Mathf.Max(1, settings.count);
        float loopWidth = sw + marginX;
        float barrierSpacingX = (settings.movement == MovementType.Wrapping)
            ? loopWidth / Mathf.Max(1, settings.count)
            : (settings.fitToScreen ? sw / Mathf.Max(1, settings.count) : settings.radius);

        float marginY = sh / Mathf.Max(1, settings.count);
        float loopHeight = sh + marginY;
        float barrierSpacingY = (settings.movement == MovementType.Wrapping)
            ? loopHeight / Mathf.Max(1, settings.count)
            : (settings.fitToScreen ? sh / Mathf.Max(1, settings.count) : settings.layerSpacing);


        if (settings.horizontalLineCount > 0)
        {
            float lineSpacingY = settings.fitToScreen ? sh / (settings.horizontalLineCount + 1) : settings.layerSpacing;
            float startY = settings.fitToScreen ? lt.y - lineSpacingY : center.y + (lineSpacingY * (settings.horizontalLineCount - 1)) / 2f;

            float startX = (settings.movement == MovementType.Wrapping)
                ? lt.x - (marginX * 0.5f) + (barrierSpacingX * 0.5f)
                : (settings.fitToScreen ? lt.x + (barrierSpacingX * 0.5f) : center.x - (barrierSpacingX * (settings.count - 1)) / 2f);

            for (int r = 0; r < settings.horizontalLineCount; r++)
            {
                float currentY = startY - (r * lineSpacingY);

                Vector2 vel;
                if (settings.moveVertically)
                {
                    bool isUp = settings.alternate && r % 2 != 0 ? !settings.moveLeftFirst : settings.moveLeftFirst;
                    vel = (rotation * (isUp ? Vector2.up : Vector2.down)).normalized * settings.speed;
                }
                else
                {
                    bool isLeft = settings.alternate && r % 2 != 0 ? !settings.moveLeftFirst : settings.moveLeftFirst;
                    vel = (rotation * (isLeft ? Vector2.left : Vector2.right)).normalized * settings.speed;
                }

                // 格子状のデザインを維持するため、連続配置ではなく意図的に間引きしてスペースを確保する
                for (int c = 0; c < settings.count; c++)
                {
                    float currentX = startX + (c * barrierSpacingX);
                    Vector3 pos = new Vector3(currentX, currentY, center.z);
                    GameObject obj = manager.SpawnBarrier(GetRandomPrefab(overridePrefabs), pos, rotation.eulerAngles, settings.followEnemy);

                    if (settings.movement == MovementType.Wrapping)
                    {
                        var mover = obj.GetComponent<WrappingMover>();
                        if (mover == null) mover = obj.AddComponent<WrappingMover>();
                        mover.enabled = true;
                        mover.Initialize2DWrapping(vel, loopWidth, loopHeight, marginX, marginY);
                    }
                }
            }
        }

        if (settings.verticalLineCount > 0)
        {
            float lineSpacingX = settings.fitToScreen ? sw / (settings.verticalLineCount + 1) : settings.radius;
            float startX = settings.fitToScreen ? lt.x + lineSpacingX : center.x - (lineSpacingX * (settings.verticalLineCount - 1)) / 2f;

            float startY = (settings.movement == MovementType.Wrapping)
                ? lt.y + (marginY * 0.5f) - (barrierSpacingY * 0.5f)
                : (settings.fitToScreen ? lt.y - (barrierSpacingY * 0.5f) : center.y + (barrierSpacingY * (settings.count - 1)) / 2f);

            for (int c = 0; c < settings.verticalLineCount; c++)
            {
                float currentX = startX + (c * lineSpacingX);

                Vector2 vel;
                if (settings.moveVertically)
                {
                    bool isLeft = settings.alternate && c % 2 != 0 ? !settings.moveLeftFirst : settings.moveLeftFirst;
                    vel = (rotation * (isLeft ? Vector2.left : Vector2.right)).normalized * settings.speed;
                }
                else
                {
                    bool isUp = settings.alternate && c % 2 != 0 ? !settings.moveLeftFirst : settings.moveLeftFirst;
                    vel = (rotation * (isUp ? Vector2.up : Vector2.down)).normalized * settings.speed;
                }

                // 格子状のデザインを維持するため、連続配置ではなく意図的に間引きしてスペースを確保する
                for (int r = 0; r < settings.count; r++)
                {
                    float currentY = startY - (r * barrierSpacingY);
                    Vector3 pos = new Vector3(currentX, currentY, center.z);
                    Vector3 rot = rotation.eulerAngles + new Vector3(0, 0, 90f);
                    GameObject obj = manager.SpawnBarrier(GetRandomPrefab(overridePrefabs), pos, rot, settings.followEnemy);

                    if (settings.movement == MovementType.Wrapping)
                    {
                        var mover = obj.GetComponent<WrappingMover>();
                        if (mover == null) mover = obj.AddComponent<WrappingMover>();
                        mover.enabled = true;
                        mover.Initialize2DWrapping(vel, loopWidth, loopHeight, marginX, marginY);
                    }
                }
            }
        }
    }

    public override List<(Vector3 position, float angle)> GetSpawnPositions(Vector3 center, Quaternion rotation, BarrierSettings settings, List<GameObject> overridePrefabs = null)
    {
        var result = new List<(Vector3 position, float angle)>();
        if (settings.isCrossGrid)
            CollectCrossGridPositions(result, center, rotation, settings);
        else
            CollectPointGridPositions(result, center, rotation, settings);
        return result;
    }

    private void CollectPointGridPositions(List<(Vector3, float)> result, Vector3 center, Quaternion rotation, BarrierSettings settings)
    {
        Vector3 lt = Camera.main.ViewportToWorldPoint(new Vector3(0, 1, 10));
        Vector3 rb = Camera.main.ViewportToWorldPoint(new Vector3(1, 0, 10));
        float sw = rb.x - lt.x;
        float sh = lt.y - rb.y;

        float marginX = sw / Mathf.Max(1, settings.count);
        float loopWidth = sw + marginX;
        float colSpacing = (settings.movement == MovementType.Wrapping)
            ? loopWidth / Mathf.Max(1, settings.count)
            : (settings.fitToScreen ? sw / Mathf.Max(1, settings.count) : settings.radius);

        float marginY = sh / Mathf.Max(1, settings.layers);
        float rowSpacing = settings.fitToScreen
            ? Mathf.Abs(sh) / (settings.layers + 1)
            : settings.layerSpacing;

        float startX = (settings.movement == MovementType.Wrapping)
            ? lt.x - (marginX * 0.5f) + (colSpacing * 0.5f)
            : (settings.fitToScreen ? lt.x + (colSpacing * 0.5f) : center.x - colSpacing * (settings.count - 1) / 2f);

        float startY = settings.fitToScreen
            ? lt.y - rowSpacing
            : center.y + (rowSpacing * (settings.layers - 1)) / 2f;

        for (int r = 0; r < settings.layers; r++)
        {
            float currentY = startY - (r * rowSpacing);
            for (int c = 0; c < settings.count; c++)
            {
                float currentX = startX + (c * colSpacing);
                result.Add((new Vector3(currentX, currentY, center.z), rotation.eulerAngles.z));
            }
        }
    }

    private void CollectCrossGridPositions(List<(Vector3, float)> result, Vector3 center, Quaternion rotation, BarrierSettings settings)
    {
        Vector3 lt = Camera.main.ViewportToWorldPoint(new Vector3(0, 1, 10));
        Vector3 rb = Camera.main.ViewportToWorldPoint(new Vector3(1, 0, 10));
        float sw = rb.x - lt.x;
        float sh = lt.y - rb.y;

        float marginX = sw / Mathf.Max(1, settings.count);
        float loopWidth = sw + marginX;
        float barrierSpacingX = (settings.movement == MovementType.Wrapping)
            ? loopWidth / Mathf.Max(1, settings.count)
            : (settings.fitToScreen ? sw / Mathf.Max(1, settings.count) : settings.radius);

        float marginY = sh / Mathf.Max(1, settings.count);
        float loopHeight = sh + marginY;
        float barrierSpacingY = (settings.movement == MovementType.Wrapping)
            ? loopHeight / Mathf.Max(1, settings.count)
            : (settings.fitToScreen ? sh / Mathf.Max(1, settings.count) : settings.layerSpacing);

        if (settings.horizontalLineCount > 0)
        {
            float lineSpacingY = settings.fitToScreen ? sh / (settings.horizontalLineCount + 1) : settings.layerSpacing;
            float startY = settings.fitToScreen ? lt.y - lineSpacingY : center.y + lineSpacingY * (settings.horizontalLineCount - 1) / 2f;
            float startX = (settings.movement == MovementType.Wrapping)
                ? lt.x - (marginX * 0.5f) + (barrierSpacingX * 0.5f)
                : (settings.fitToScreen ? lt.x + (barrierSpacingX * 0.5f) : center.x - barrierSpacingX * (settings.count - 1) / 2f);

            for (int r = 0; r < settings.horizontalLineCount; r++)
            {
                float currentY = startY - (r * lineSpacingY);
                for (int c = 0; c < settings.count; c++)
                {
                    float currentX = startX + (c * barrierSpacingX);
                    result.Add((new Vector3(currentX, currentY, center.z), rotation.eulerAngles.z));
                }
            }
        }

        if (settings.verticalLineCount > 0)
        {
            float lineSpacingX = settings.fitToScreen ? sw / (settings.verticalLineCount + 1) : settings.radius;
            float startX = settings.fitToScreen ? lt.x + lineSpacingX : center.x - lineSpacingX * (settings.verticalLineCount - 1) / 2f;
            float startY = (settings.movement == MovementType.Wrapping)
                ? lt.y + (marginY * 0.5f) - (barrierSpacingY * 0.5f)
                : (settings.fitToScreen ? lt.y - (barrierSpacingY * 0.5f) : center.y + barrierSpacingY * (settings.count - 1) / 2f);

            for (int c = 0; c < settings.verticalLineCount; c++)
            {
                float currentX = startX + (c * lineSpacingX);
                for (int r = 0; r < settings.count; r++)
                {
                    float currentY = startY - (r * barrierSpacingY);
                    Vector3 rot = rotation.eulerAngles + new Vector3(0, 0, 90f);
                    result.Add((new Vector3(currentX, currentY, center.z), rot.z));
                }
            }
        }
    }
}