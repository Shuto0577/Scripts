using System.Collections.Generic;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 床を格子に区切り、半径 clearance の体（ボスやプレイヤー）が、出発点から床のどこへでも行けるかを調べる。
    /// <see cref="ArenaLayoutGenerator"/> はすき間をあけて置くので本来は必ずつながるが、
    /// 設定の組み合わせ（すき間が体の幅より狭い等）で行けない場所ができていないかを、作った後に確かめるために使う。
    /// </summary>
    public static class ArenaReachability
    {
        /// <summary>
        /// 出発点から行けない床のマス目の数を返す。0 なら床全体がつながっている。出発点が埋まっていれば -1。
        /// </summary>
        public static int CountUnreachableCells(
            Rect area,
            IReadOnlyList<ArenaFootprint> obstacles,
            float clearance,
            Vector2 start,
            float cellSize
        )
        {
            int columns = Mathf.Max(1, Mathf.FloorToInt(area.width / cellSize));
            int rows = Mathf.Max(1, Mathf.FloorToInt(area.height / cellSize));
            var walkable = new bool[columns, rows];
            int walkableCount = 0;
            for (int x = 0; x < columns; x++)
            {
                for (int y = 0; y < rows; y++)
                {
                    walkable[x, y] = IsWalkable(
                        CellCenter(area, cellSize, x, y),
                        area,
                        obstacles,
                        clearance
                    );
                    if (walkable[x, y])
                        walkableCount++;
                }
            }

            int startX = Mathf.Clamp(
                Mathf.FloorToInt((start.x - area.xMin) / cellSize),
                0,
                columns - 1
            );
            int startY = Mathf.Clamp(
                Mathf.FloorToInt((start.y - area.yMin) / cellSize),
                0,
                rows - 1
            );
            if (!walkable[startX, startY])
                return -1;

            return walkableCount - CountReachable(walkable, startX, startY);
        }

        private static bool IsWalkable(
            Vector2 point,
            Rect area,
            IReadOnlyList<ArenaFootprint> obstacles,
            float clearance
        )
        {
            if (
                point.x < area.xMin + clearance
                || point.x > area.xMax - clearance
                || point.y < area.yMin + clearance
                || point.y > area.yMax - clearance
            )
            {
                return false;
            }

            foreach (ArenaFootprint obstacle in obstacles)
            {
                if (obstacle.DistanceTo(point) < clearance)
                    return false;
            }

            return true;
        }

        private static int CountReachable(bool[,] walkable, int startX, int startY)
        {
            int columns = walkable.GetLength(0);
            int rows = walkable.GetLength(1);
            var visited = new bool[columns, rows];
            var queue = new Queue<Vector2Int>();
            queue.Enqueue(new Vector2Int(startX, startY));
            visited[startX, startY] = true;
            int reached = 0;
            while (queue.Count > 0)
            {
                Vector2Int cell = queue.Dequeue();
                reached++;
                Visit(cell.x + 1, cell.y);
                Visit(cell.x - 1, cell.y);
                Visit(cell.x, cell.y + 1);
                Visit(cell.x, cell.y - 1);
            }

            return reached;

            void Visit(int x, int y)
            {
                if (x < 0 || y < 0 || x >= columns || y >= rows)
                    return;
                if (visited[x, y] || !walkable[x, y])
                    return;
                visited[x, y] = true;
                queue.Enqueue(new Vector2Int(x, y));
            }
        }

        private static Vector2 CellCenter(Rect area, float cellSize, int x, int y) =>
            new Vector2(area.xMin + (x + 0.5f) * cellSize, area.yMin + (y + 0.5f) * cellSize);
    }
}
