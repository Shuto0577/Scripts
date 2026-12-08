using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 世話道具の種別を示す列挙型。
    /// CaringToolData に設定し、インタラクト時の処理分岐に使用する。
    /// 「何に使える道具か」（床の汚れ・世話対象の体・ゴミ）を表し、各インタラクト先がこの値を見て受け付けるかを決める。
    /// 金のモップ等の派生品は基本の種別（Mop 等）のまま使い、ここには値を足さない。
    /// 新しい基本の種別を足す場合は、値の追加に加えて、それを受け付けるインタラクト先の判定も書くこと。
    /// </summary>
    public enum CaringToolType
    {
        None,
        Mop,        // モップ：床・壁の汚れを掃除する
        Sponge,     // スポンジ：世話対象の体を洗浄する
        GarbageBag, // ゴミ袋：ゴミ・排泄物を収集する
    }

    /// <summary>
    /// 世話道具のデータ。
    /// デフォルト支給品（モップ・スポンジ・ゴミ袋・ボール・家畜用飼料）と
    /// ショップで購入できる特殊効果付き道具がある。
    ///
    /// 使い分け：
    /// ・何に使える道具か（モップ / スポンジ / ゴミ袋）は CaringToolType で決める。
    /// ・同じ種別の中での違い（特殊効果）は継承で決める。
    ///
    /// 金のモップ・アロマモップ等の「特殊効果付き道具」は、このクラスを直接使うのではなく、
    /// これを継承した専用スクリプト（例：GoldMopData）を作り、OnCleaned() をオーバーライドする。
    /// 種別は基本の道具と同じもの（金のモップなら Mop）を設定する。
    /// 派生品が増えても enum を編集する必要がなく、道具ごとに独立したファイルで管理できる。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/CaringTool/Basic", fileName = "NewCaringTool")]
    public class CaringToolData : ItemData
    {
        [Header("道具種別")]
        [Tooltip("この道具の種別（モップ / スポンジ / ゴミ袋 など）")]
        [SerializeField] private CaringToolType _toolType = CaringToolType.None;

        [Header("価格設定")]
        [SerializeField] private float _basePriceMin = 100f;
        [SerializeField] private float _basePriceMax = 300f;

        [Header("耐久度（部屋に設置するタイプの道具用）")]
        [Tooltip("耐久度が0になると破壊される。0なら無限耐久（モップ・スポンジ・ゴミ袋等の手持ち道具はこのまま0でよい）")]
        [SerializeField] private int _durability = 0;

        [Header("掃除ブラシ（モップ・スポンジ用。それ以外の道具では使われない）")]
        [Tooltip("一度に汚れを落とせる範囲の半径（メートル）")]
        [SerializeField] private float _cleanRadius = 0.22f;

        [Tooltip("1秒なぞり続けたときに落とせる汚れの濃さ。1.0でブラシ中心がちょうど落ちきる")]
        [SerializeField] private float _cleanStrengthPerSecond = 1.5f;

        [Header("特殊効果（パラメータ変動。単純な効果ならこちらで足りる）")]
        [SerializeField] private ParameterEffect[] _specialEffects = new ParameterEffect[0];

        public CaringToolType ToolType => _toolType;
        public float BasePriceMin => _basePriceMin;
        public float BasePriceMax => _basePriceMax;
        public int Durability => _durability;
        public override bool WearsOut => _durability > 0;
        public float CleanRadius => _cleanRadius;
        public float CleanStrengthPerSecond => _cleanStrengthPerSecond;
        public ParameterEffect[] SpecialEffects => _specialEffects;

        /// <summary>
        /// 世話対象を洗っている間、撫でているのと同じ扱いにするか。
        /// 手で触れていると言える道具（手袋スポンジ）だけが true を返す。
        /// 撫でる効果（喜・哀・しつこさによる怒）と、気持ちのいいところの表情が出るかがこれで決まる。
        /// </summary>
        public virtual bool CountsAsStroke => false;

        /// <summary>
        /// 世話対象に使うとき、体に触れるか。触れずに使う道具（ドンナキーモチのスキャン）だけが false を返す。
        /// false の道具では「触られた反応」（居眠りから起きる・暴走危機の反撃・プレイヤーを見る）が起きない。
        /// </summary>
        public virtual bool TouchesTarget => true;

        /// <summary>
        /// 洗う以外で、世話対象に使ったときに効果があるか（特殊効果を持つ・ドンナキーモチのスキャン等）。
        /// 効果の無い道具（モップ・ゴミ袋・プロテクター等）を化け物に向けたときに「使う」と案内を出さないために使う。
        /// スポンジの洗う効果は体の汚れの有無で決まるため、ここには含めない（StillHumanInteractable が判定する）。
        /// </summary>
        public virtual bool AffectsCaringTarget => _specialEffects.Length > 0;

        /// <summary>モップ系統（金・アロマを含む）は前後に往復して拭く。それ以外（スポンジ等）は円を描く</summary>
        public override SurfaceStrokePattern SurfaceStrokePattern =>
            ToolType == CaringToolType.Mop ? SurfaceStrokePattern.BackAndForth : SurfaceStrokePattern.Circle;

        /// <summary>
        /// 汚れを1回落とすたびに呼ばれる（モップなら部屋の汚れ、スポンジなら世話対象の清潔度）。
        /// 金のモップの小銭付与や銀のスポンジのランダム効果など、単純なパラメータ変動で
        /// 表現できない道具は、このメソッドをオーバーライドするサブクラスを作ること。
        /// 基本のモップ・スポンジ・ゴミ袋には追加効果がないため、既定では何もしない。
        /// </summary>
        /// <param name="monster">部屋にいる世話対象（null可）</param>
        /// <param name="cleanedAmount">落とした汚れ・清潔度の量</param>
        public virtual void OnCleaned(BaseCaringTargetBehaviour monster, float cleanedAmount)
        {
        }

        /// <summary>
        /// OnCleaned と同じ場面で、掃除した場所が分かっているときに呼ばれる（部屋のシミ・ゴミ）。
        /// 小銭の数字を拭いた場所から浮かべるような、場所が要る効果はこちらをオーバーライドする。
        /// 既定では OnCleaned をそのまま呼ぶので、場所が要らない道具は OnCleaned だけ書けばよい。
        /// </summary>
        /// <param name="cleanedPosition">掃除した場所（ワールド座標）</param>
        public virtual void OnCleanedAt(BaseCaringTargetBehaviour monster, float cleanedAmount, Vector3 cleanedPosition)
        {
            OnCleaned(monster, cleanedAmount);
        }

        /// <summary>
        /// この道具を選択した状態で世話対象にインタラクトした際に呼ばれる。
        /// ドンナキーモチ（パラメータ表示）のように、洗浄以外の使い方をする道具は
        /// このメソッドをオーバーライドするサブクラスを作ること。既定では何もしない。
        /// </summary>
        public virtual void OnUsedOnTarget(BaseCaringTargetBehaviour target, PlayerInteraction interactor)
        {
        }
    }
}
