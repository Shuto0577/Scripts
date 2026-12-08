using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 全アイテムの基底 ScriptableObject。
    /// 世話道具・餌・遊び道具・サプリメント・薬がこれを継承する。
    ///
    /// 持ち方の数値は「アイテム自身をどこへ置くか」で指定する。手の位置はここでは指定しない。
    /// 手はアイテムプレハブの ItemGripPoints へ自動的に追従するため、
    /// 手の位置を変えたい場合はプレハブ側のGripPointを動かすこと。
    /// </summary>
    public abstract class ItemData : ScriptableObject
    {
        [Header("基本情報")]
        [SerializeField] private string _itemName;
        [SerializeField, TextArea] private string _description;
        [SerializeField] private Sprite _icon;

        [Header("持ち方（手の本数）")]
        [Tooltip("TwoHandedにすると、保持中に左手もアイテム側の ItemGripPoints.LeftHand へ追従する。" +
                 "モップ・サンドバッグ等の大きなアイテム向け。" +
                 "プレハブに LeftHand が未設定の場合は片手持ちとして扱われる")]
        [SerializeField] private ItemGripMode _gripMode = ItemGripMode.OneHanded;

        [Header("保持中のアイテム姿勢（視点基準のローカル座標系）")]
        [Tooltip("保持している間、アイテム自身を置く位置。視点（FPSCameraRoot等）のローカル座標。" +
                 "手はここから決まるGripPointへ追従するので、手の位置を直接指定する必要はない")]
        [SerializeField] private Vector3 _heldLocalPosition = new Vector3(0.25f, -0.25f, 0.5f);
        [Tooltip("保持している間のアイテム自身の角度（視点のローカル座標系）。" +
                 "ボタンでアイテム自身の軸まわりに回すと、ジンバルロックを起こさずに向きを変えられる")]
        [SerializeField, RotationField] private Quaternion _heldLocalRotation = Quaternion.identity;

        [Header("使用時の動き")]
        [Tooltip("インタラクトで使用した時の動き。" +
                 "Thrustは視線先の対象へアイテムを突き出して戻す（モップ等）、" +
                 "Tiltは押している間アイテムを傾ける（餌袋等）")]
        [SerializeField] private ItemUseMotion _useMotion = ItemUseMotion.None;
        [Tooltip("面をなぞっている間（Use Motion が Surface）のアイテムの角度。保持中の角度とは別に持つ。" +
                 "面の法線が上、なぞる方向が前の座標系。Play 中に F9 → F で、見たままマウスで回して決める。" +
                 "位置は設定不要（道具の先がクロスヘアの当たった点に来て、一番低い所が面に接するよう自動で決まる）。" +
                 "成分がすべて 0 のままだと未設定で、保持中の角度のまま面を這う")]
        [SerializeField, RotationField] private Quaternion _usingLocalRotation = UnsetRotation;

        [Tooltip("Tilt時にアイテムを傾ける角度。保持姿勢に対する追加回転。" +
                 "右手のGripPointを軸に回るため、手の位置は動かず手首だけが返る")]
        // Z軸まわりに -70 度（Quaternion.Euler(0, 0, -70) と同じ値）。フィールドの初期値なので計算済みの値で持つ
        [SerializeField, RotationField] private Quaternion _tiltRotation = new Quaternion(0f, 0f, -0.5735764f, 0.8191520f);

        [Header("床に置く（Drop）際のアイテム姿勢")]
        [Tooltip("手放す直前にアイテムを移動させる位置。プレイヤーの正面・水平を基準としたローカル座標" +
                 "（カメラを下に向けても傾かないよう、ピッチは無視される）")]
        [SerializeField] private Vector3 _dropLocalPosition = new Vector3(0f, -0.4f, 0.8f);
        [Tooltip("手放す直前のアイテムの角度（プレイヤーの正面・水平が基準）")]
        [SerializeField, RotationField] private Quaternion _dropLocalRotation = Quaternion.identity;

        [Header("使ったときの音（無ければ空でよい）")]
        [Tooltip("使用ボタンで使った瞬間に1回鳴らす音（サプリを飲む・投薬する・ゴミ袋で拾う・スイッチを入れる等）")]
        [SerializeField] private SoundCue _useSound;

        [Tooltip("使用ボタンを長押しして使い続けている間、鳴り続ける音（モップで拭く・スポンジで洗う・餌を注ぐ等）")]
        [SerializeField] private SoundCue _usingLoopSound;

        public string ItemName => _itemName;
        public string Description => _description;
        public Sprite Icon => _icon;

        public ItemGripMode GripMode => _gripMode;
        public Vector3 HeldLocalPosition => _heldLocalPosition;
        public Quaternion HeldLocalRotation => _heldLocalRotation;
        public ItemUseMotion UseMotion => _useMotion;
        public Quaternion UsingLocalRotation => _usingLocalRotation;

        /// <summary>使用中の姿勢を決めてあるか。未設定（回転の成分がすべて 0）なら false</summary>
        public bool HasUsingPose => !IsUnset(_usingLocalRotation);
        public Quaternion TiltRotation => _tiltRotation;

        /// <summary>面をなぞる（UseMotion が Surface）ときの自動の動き方。基本は円。モップ等は派生側で変える</summary>
        public virtual SurfaceStrokePattern SurfaceStrokePattern => SurfaceStrokePattern.Circle;
        public Vector3 DropLocalPosition => _dropLocalPosition;
        public Quaternion DropLocalRotation => _dropLocalRotation;
        public SoundCue UseSound => _useSound;
        public SoundCue UsingLoopSound => _usingLoopSound;

        /// <summary>
        /// 視線先に対象を取らず、このアイテム自身をその場で使う（サプリメントを飲む等）。
        ///
        /// 使用ボタンを押した瞬間、実体側の IHeldItemUsable（レーザーポインター等）の次、
        /// 視線先の対象へ使うより前に呼ばれる。対象を必要とする道具は
        /// オーバーライドせず既定の false のままでよく、その場合は従来どおり
        /// 視線先の IItemTarget へ処理が渡る。
        ///
        /// 実体側のコンポーネントではなくデータ側の仮想メソッドにしているのは、
        /// プレハブへのコンポーネント付け忘れが「持てるのに使えない」という無言の失敗に
        /// なるのを避けるため。CaringToolData.OnCleaned() と同じ考え方である。
        /// </summary>
        /// <returns>
        /// このアイテムが使用入力を処理した場合は true。true を返すと視線先への使用は行われない。
        /// </returns>
        public virtual bool TryUseOnSelf(PlayerInteraction interactor) => false;

        /// <summary>
        /// 使うと減っていく物か（耐久度のある道具・遊び道具、残量のある餌袋）。
        /// 減り具合は日をまたいで引き継ぎ、所持中でもショップで買い替えられる（買うと新品に戻る）。
        /// </summary>
        public virtual bool WearsOut => false;

        /// <summary>減り具合を表示するときの呼び名（「耐久」「残り」）。</summary>
        public virtual string WearLabel => "耐久";

        /// <summary>
        /// 視点の上下の角度に応じた保持姿勢（視点ローカル）。既定では角度によらず
        /// Held Local Position / Held Local Rotation を返す。
        /// 見下ろすと画面を覗き込む位置へ寄る（ドンナキーモチ）等、角度で持ち方が変わるアイテムはオーバーライドする。
        /// </summary>
        /// <param name="viewPitchDown">視点の上下の角度（度）。水平が0、下向きが正</param>
        public virtual void GetHeldLocalPose(float viewPitchDown, out Vector3 position, out Quaternion rotation)
        {
            position = HeldLocalPosition;
            rotation = HeldLocalRotation;
        }

        /// <summary>
        /// 「未設定」の印（Using Local Rotation 用）。成分がすべて0のクォータニオンは回転として成り立たないため、
        /// 設定値と取り違えることがない。
        /// </summary>
        private static readonly Quaternion UnsetRotation = new Quaternion(0f, 0f, 0f, 0f);

        private static bool IsUnset(Quaternion rotation)
            => rotation.x == 0f && rotation.y == 0f && rotation.z == 0f && rotation.w == 0f;
    }
}
