using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 金のモップ：部屋の汚れを落とすたびに、小銭を得る。
    /// 得た金額は、拭いた場所から浮かび上がる数字で知らせる。
    /// </summary>
    [CreateAssetMenu(menuName = "CaringFailures/Items/CaringTool/GoldMop", fileName = "NewGoldMop")]
    public class GoldMopData : CaringToolData
    {
        [Tooltip("汚れを落とすたびに得られる小銭")]
        [SerializeField] private float _moneyPerClean = 50f;

        [Tooltip("得た金額が拭いた場所から浮かぶ数字の見た目（数値は仮。見て調整する）")]
        [SerializeField] private FloatingTextStyle _popupStyle = new FloatingTextStyle();

        /// <summary>場所が分からない呼び出し（世話対象の洗浄など）では、数字を出さずに小銭だけ渡す。</summary>
        public override void OnCleaned(BaseCaringTargetBehaviour monster, float cleanedAmount)
        {
            Pay();
        }

        public override void OnCleanedAt(BaseCaringTargetBehaviour monster, float cleanedAmount, Vector3 cleanedPosition)
        {
            Pay();
            FloatingTextPopup.Spawn(cleanedPosition, $"+{_moneyPerClean:F0}G", _popupStyle);
        }

        private void Pay()
        {
            if (Shop.Instance != null) Shop.Instance.AddMoney(_moneyPerClean);
            Debug.Log($"[GoldMopData] 金のモップ：小銭{_moneyPerClean}を得た。");
        }
    }
}
