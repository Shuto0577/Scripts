using UnityEngine;

namespace CaringFailures
{
    /// <summary>床の材質。足音を選び分ける。</summary>
    public enum FootstepSurfaceType
    {
        Floor,
        Metal,
    }

    /// <summary>
    /// 床の材質の目印。足音を普通の床と変えたい床に付ける。
    /// 床は部品の数が多いので1枚ずつ付けず、まとめた親に1つ付ければ子の床すべてに効く。
    /// 何も付いていない床は普通の床（Floor）として扱う。
    /// </summary>
    public class FootstepSurface : MonoBehaviour
    {
        [SerializeField] private FootstepSurfaceType _type = FootstepSurfaceType.Metal;

        public FootstepSurfaceType Type => _type;

        /// <summary>この Collider の床の材質。目印が無ければ普通の床。</summary>
        public static FootstepSurfaceType Of(Collider ground)
        {
            var surface = ground.GetComponentInParent<FootstepSurface>();
            return surface != null ? surface.Type : FootstepSurfaceType.Floor;
        }
    }
}
