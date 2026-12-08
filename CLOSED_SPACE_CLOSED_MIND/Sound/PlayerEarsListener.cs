using UnityEngine;
using UnityEngine.SceneManagement;

namespace CreativeAI.Gameplay
{
    /// <summary>
    /// 音を聞く位置（AudioListener）を、カメラではなくプレイヤーの頭に置く。向きはカメラに合わせる。
    /// カメラはプレイヤーの後ろに離れているため、カメラで聞くと、プレイヤーのすぐそばで鳴った音までカメラからの距離で小さくなり、
    /// 少し離れただけで聞こえなくなる。プレイヤーの位置で聞けば距離はプレイヤーから測られ、左右は画面の向きどおりに聞こえる。
    ///
    /// シーンごとに置き忘れないよう、シーンを読み込むたびに自動で付け替える（カメラの AudioListener を止め、この耳に AudioListener を付ける）。
    /// プレイヤーがいない場面（タイトルなど）では、カメラの位置で聞く。
    /// </summary>
    [DefaultExecutionOrder(10000)]
    public sealed class PlayerEarsListener : MonoBehaviour
    {
        private Transform _camera;
        private PlayerController _player;
        private Transform _head;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState() => SceneManager.sceneLoaded -= OnSceneLoaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Install()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
        }

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            // すでに耳がある（同じシーンを読み直した等）なら付け替えない
            if (FindAnyObjectByType<PlayerEarsListener>() != null)
                return;

            Camera mainCamera = Camera.main;
            if (mainCamera == null || !mainCamera.TryGetComponent(out AudioListener cameraListener))
                return;

            var ears = new GameObject("PlayerEars");
            SceneManager.MoveGameObjectToScene(ears, mainCamera.gameObject.scene);
            ears.transform.SetPositionAndRotation(
                mainCamera.transform.position,
                mainCamera.transform.rotation
            );
            // AudioListener は1つだけにする（2つ以上あると Unity が警告を出し、どちらで聞くか定まらない）
            cameraListener.enabled = false;
            ears.AddComponent<AudioListener>();
            ears.AddComponent<PlayerEarsListener>()._camera = mainCamera.transform;
        }

        // カメラとプレイヤーの頭がこのフレームの位置に動いた後で合わせるため、最後の方の LateUpdate で動かす
        private void LateUpdate()
        {
            if (_camera == null)
            {
                Destroy(gameObject);
                return;
            }

            Transform head = FindHead();
            Vector3 position = head != null ? head.position : _camera.position;
            transform.SetPositionAndRotation(position, _camera.rotation);
        }

        // プレイヤーが入れ替わった時（シーンをまたいだ時など）だけ、頭のボーンを取り直す
        private Transform FindHead()
        {
            PlayerController player = PlayerRegistry.Current;
            if (player != _player)
            {
                _player = player;
                _head = player != null ? PlayerModel.Of(player).GetBone(HumanBodyBones.Head) : null;
            }
            return _head;
        }
    }
}
