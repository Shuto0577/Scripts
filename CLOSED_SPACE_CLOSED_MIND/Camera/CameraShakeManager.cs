// セットアップ: 任意の GameObject にアタッチし、CinemachineImpulseSource を追加して _impulseSource に割り当てる。
//   揺らしたいカメラ（メイン・AimCamera 両方）に CinemachineImpulseListener を追加し、ChannelMask を揃える（デフォルト: 1）。

using Unity.Cinemachine;
using UnityEngine;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 画面を揺らす入口。カメラリグに1つだけ置き、どこからでも <see cref="Shake"/> で揺らす。
    /// </summary>
    public sealed class CameraShakeManager : MonoBehaviour
    {
        // シーンに1つだけ存在するシングルトンインスタンス
        private static CameraShakeManager s_instance;

        [Tooltip("CinemachineImpulseSource コンポーネントへの参照（同じ GameObject にアタッチ）")]
        [SerializeField]
        private CinemachineImpulseSource _impulseSource;

        private void Awake()
        {
            if (s_instance != null && s_instance != this)
            {
                Destroy(gameObject);
                return;
            }
            s_instance = this;
        }

        /// <summary>
        /// 画面を揺らす。カメラリグが無い(タイトルや一部の確認用シーン)ときは何もしない。
        /// </summary>
        /// <param name="amplitude">揺れの大きさ（目安: 小=0.2 / 中=0.5 / 大=1.0）</param>
        public static void Shake(float amplitude)
        {
            if (s_instance != null)
                s_instance.Generate(amplitude);
        }

        private void Generate(float amplitude)
        {
            if (_impulseSource == null)
            {
                Debug.LogWarning("[CameraShakeManager] _impulseSource が設定されていません。");
                return;
            }
            _impulseSource.GenerateImpulse(amplitude);
        }
    }
}
