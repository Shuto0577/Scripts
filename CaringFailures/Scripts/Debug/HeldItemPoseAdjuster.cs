#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    /// <summary>
    /// 持っているアイテムの姿勢を、Game ビューで見たままマウスで動かして決める。エディタ専用。
    ///
    /// Play 中は持ったアイテムの Transform が毎フレーム ItemData から作り直される（PlayerHands.Update）ので、
    /// Scene ビューで動かしても元に戻る。そのため、結果を ItemData へ直接書き込み、ゲーム側の反映に任せる。
    ///
    /// 動かすものは 2 つ。
    ///   ・保持中の姿勢 … Held Local Position / Rotation（視点基準）。普段はこちら
    ///   ・使用中の角度 … Using Local Rotation。F で面に当てた姿勢にしている間はこちら（Use Motion が Surface のアイテムだけ）。
    ///     位置はゲーム側が自動で決める（道具の先がクロスヘアの点、一番低い所が面に接する）ので、角度だけを動かす。
    ///     未設定のアイテムは、動かし始めた時点の向きを初期値にする。
    ///
    /// F9 で入り、もう一度 F9 で保存して終わる（入っている間は移動・視点・行動の入力が止まる）。
    /// 起動時に自動で用意されるので、シーンに置く必要はない。
    /// </summary>
    public class HeldItemPoseAdjuster : MonoBehaviour
    {
        private const Key ToggleKey = Key.F12;
        private const Key ResetKey = Key.R;
        private const Key SurfaceKey = Key.F;

        /// <summary>マウスを 1 ピクセル動かしたときに回す角度（度）</summary>
        private const float RotateDegreesPerPixel = 0.25f;

        /// <summary>マウスを 1 ピクセル動かしたときに動かす位置（m）。画面上で 1 ピクセルずつ追える細かさ</summary>
        private const float MovePerPixel = 0.0005f;

        /// <summary>ホイール 1 回で傾ける角度（度）</summary>
        private const float RollDegreesPerStep = 3f;

        /// <summary>ホイール 1 回で手前／奥へ動かす距離（m）</summary>
        private const float DepthPerStep = 0.01f;

        /// <summary>面へ寄せ切ったとみなす強さ。寄せている途中は向きが定まらないので、動かし始めるのを待つ</summary>
        private const float SettledSurfaceWeight = 0.99f;

        private const int FontSize = 18;
        private static readonly Rect OverlayArea = new Rect(16f, 16f, 1100f, 150f);
        private static readonly Color OverlayBackColor = new Color(0f, 0f, 0f, 0.7f);

        private PlayerHands _hand;
        private PlayerInteraction _interaction;
        private ItemData _item;
        private bool _isActive;
        private bool _isOnSurface;
        private string _overlayText;
        private GUIStyle _overlayStyle;

        // 入ったときの状態。R で戻す
        private Vector3 _initialHeldPosition;
        private Quaternion _initialHeldRotation;
        private Quaternion _initialUsingRotation;

        /// <summary>今、使用中の角度を動かしているか（面に当てた姿勢の確認中）</summary>
        private bool IsEditingUsingRotation => _isOnSurface && _item.UseMotion == ItemUseMotion.Surface;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (FindAnyObjectByType<HeldItemPoseAdjuster>() != null) return;

            var holder = new GameObject(nameof(HeldItemPoseAdjuster)) { hideFlags = HideFlags.HideInHierarchy };
            DontDestroyOnLoad(holder);
            holder.AddComponent<HeldItemPoseAdjuster>();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard[ToggleKey].wasPressedThisFrame)
            {
                if (_isActive) End();
                else Begin();
            }

            if (!_isActive) return;

            // 持ち物が外れた（捨てた・シーンが変わった）ら終わる
            if (_hand == null || _hand.HeldData != _item || _hand.HeldInstance == null)
            {
                End();
                return;
            }

            if (keyboard[ResetKey].wasPressedThisFrame) ResetPose();
            if (keyboard[SurfaceKey].wasPressedThisFrame && _item.UseMotion == ItemUseMotion.Surface) _isOnSurface = !_isOnSurface;

            if (TryReadDrag(Mouse.current, keyboard, out Quaternion turn, out Vector3 move))
            {
                if (IsEditingUsingRotation) ApplyToUsingRotation(turn);
                else ApplyToHeldPose(turn, move);
            }

            // 使用ボタンを押しているときと同じ「視線先の面に当てる」要求を出し続け、汚れが無くても拭く姿勢のまま止めて見せる
            if (_isOnSurface && _interaction.HasSurfaceTarget)
                _hand.RequestSurfaceFollow(_interaction.CurrentHitPoint, _interaction.CurrentHitNormal);

            _overlayText = BuildOverlayText();
        }

        private void OnDestroy()
        {
            if (_isActive) End();
        }

        private void OnGUI()
        {
            if (!_isActive || string.IsNullOrEmpty(_overlayText)) return;

            _overlayStyle ??= new GUIStyle(GUI.skin.label) { fontSize = FontSize, normal = { textColor = Color.white } };

            GUI.color = OverlayBackColor;
            GUI.DrawTexture(OverlayArea, Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(OverlayArea, _overlayText, _overlayStyle);
        }

        private void Begin()
        {
            if (_hand == null) _hand = FindAnyObjectByType<PlayerHands>();
            if (_interaction == null) _interaction = FindAnyObjectByType<PlayerInteraction>();

            if (_hand == null || _hand.HeldData == null || _hand.HeldInstance == null)
            {
                Debug.Log("[持ち位置の調整] アイテムを手に持ってから F9 を押す。");
                return;
            }

            _item = _hand.HeldData;
            _initialHeldPosition = _item.HeldLocalPosition;
            _initialHeldRotation = _item.HeldLocalRotation;
            _initialUsingRotation = _item.UsingLocalRotation;
            _isOnSurface = false;
            _isActive = true;

            // 動かしている間に視点や行動の入力が走らないようにし、カーソルも解放する
            PlayerControlLock.Acquire(this);
        }

        private void End()
        {
            if (!_isActive) return;

            _isActive = false;
            _isOnSurface = false;
            PlayerControlLock.Release(this);
            AssetDatabase.SaveAssets();
            Debug.Log($"[持ち位置の調整] {_item.ItemName} の持ち方を保存した。");
            _item = null;
        }

        private void ResetPose()
        {
            if (IsEditingUsingRotation) WriteUsingRotation(_initialUsingRotation);
            else WriteHeldPose(_initialHeldPosition, _initialHeldRotation);
        }

        /// <summary>
        /// 今フレームのマウス操作を、視点の軸での回転と位置のずれにまとめる。動かさなかったら false。
        ///   左ドラッグ … 回転（右へ引けば、見えている面が右へ回る）
        ///   右ドラッグ … 位置を画面の上下左右へ
        ///   ホイール   … 傾き（視線まわりの回転）
        ///   Shift + ホイール … 位置を手前／奥へ
        /// </summary>
        private static bool TryReadDrag(Mouse mouse, Keyboard keyboard, out Quaternion turn, out Vector3 move)
        {
            turn = Quaternion.identity;
            move = Vector3.zero;
            if (mouse == null) return false;

            Vector2 delta = mouse.delta.ReadValue();
            float wheel = mouse.scroll.ReadValue().y;

            if (mouse.leftButton.isPressed && delta != Vector2.zero)
            {
                turn = Quaternion.AngleAxis(-delta.x * RotateDegreesPerPixel, Vector3.up)
                       * Quaternion.AngleAxis(delta.y * RotateDegreesPerPixel, Vector3.right);
            }

            if (mouse.rightButton.isPressed && delta != Vector2.zero)
                move += new Vector3(delta.x, delta.y, 0f) * MovePerPixel;

            if (Mathf.Abs(wheel) > 0.01f)
            {
                float direction = Mathf.Sign(wheel);
                if (keyboard.shiftKey.isPressed) move += Vector3.forward * (direction * DepthPerStep);
                else turn = Quaternion.AngleAxis(direction * RollDegreesPerStep, Vector3.forward) * turn;
            }

            return turn != Quaternion.identity || move != Vector3.zero;
        }

        /// <summary>保持中の姿勢は視点のローカルなので、視点の軸の操作をそのまま掛けられる。</summary>
        private void ApplyToHeldPose(Quaternion turn, Vector3 move)
        {
            Quaternion rotation = turn * _item.HeldLocalRotation;
            rotation.Normalize(); // 何度も掛け合わせても、誤差で長さが 1 からずれていかないようにする
            WriteHeldPose(_item.HeldLocalPosition + move, rotation);
        }

        /// <summary>
        /// 使用中の角度は面をなぞる座標系の値なので、視点の軸の操作をいったんワールドへ直してから座標系へ戻す。
        /// 位置はゲーム側が角度から決め直すので、ここでは触らない。
        /// </summary>
        private void ApplyToUsingRotation(Quaternion turn)
        {
            Quaternion frame = _hand.SurfaceFrameRotation;
            Quaternion view = _hand.HeldPoseAnchor.rotation;

            Quaternion local = _item.UsingLocalRotation;
            if (!_item.HasUsingPose)
            {
                if (_hand.SurfaceWeight < SettledSurfaceWeight) return;
                local = Quaternion.Inverse(frame) * _hand.HeldInstance.transform.rotation;
            }

            Quaternion worldTurn = view * turn * Quaternion.Inverse(view);
            Quaternion rotation = Quaternion.Inverse(frame) * worldTurn * frame * local;
            rotation.Normalize();
            WriteUsingRotation(rotation);
        }

        /// <summary>ゲーム側が毎フレーム ItemData から姿勢を作るので、書いた内容はすぐ画面に反映される。</summary>
        private void WriteHeldPose(Vector3 position, Quaternion rotation)
        {
            var serialized = new SerializedObject(_item);
            serialized.FindProperty("_heldLocalPosition").vector3Value = position;
            serialized.FindProperty("_heldLocalRotation").quaternionValue = rotation;
            serialized.ApplyModifiedProperties();
        }

        private void WriteUsingRotation(Quaternion rotation)
        {
            var serialized = new SerializedObject(_item);
            serialized.FindProperty("_usingLocalRotation").quaternionValue = rotation;
            serialized.ApplyModifiedProperties();
        }

        private string BuildOverlayText()
        {
            bool isUsing = IsEditingUsingRotation;
            string target = !isUsing ? "保持中の姿勢"
                : _item.HasUsingPose ? "拭いている間の角度（位置は自動）"
                : "拭いている間の角度（未設定。回すと、今見えている向きから始まる）";
            string controls = isUsing
                ? "左ドラッグ：回転　ホイール：傾き　R：最初に戻す　F：面に当てるのをやめる\n"
                : "左ドラッグ：回転　右ドラッグ：移動　ホイール：傾き　Shift+ホイール：手前/奥　R：最初に戻す\n" +
                  (_item.UseMotion == ItemUseMotion.Surface ? "F：見ている面に当てて、拭いている間の角度を調整\n" : "");

            Vector3 euler = isUsing
                ? (_item.HasUsingPose ? _item.UsingLocalRotation.eulerAngles : Vector3.zero)
                : _item.HeldLocalRotation.eulerAngles;
            string position = isUsing ? "" : $"位置 ({_item.HeldLocalPosition.x:F3}, {_item.HeldLocalPosition.y:F3}, {_item.HeldLocalPosition.z:F3})　";

            return $"持ち位置の調整：{_item.ItemName}　（F9：保存して終了）\n" +
                   $"動かしているのは：{target}\n" +
                   controls +
                   position + $"角度 ({euler.x:F1}, {euler.y:F1}, {euler.z:F1})";
        }
    }
}
#endif
