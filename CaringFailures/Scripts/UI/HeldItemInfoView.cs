using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CaringFailures
{
    /// <summary>
    /// 手に持っている物（選択中のスロット）の名前を、インベントリの上の中央に出す。
    /// 耐久値か残量がある物なら、その下に数値とゲージを足す。何も持っていなければ何も出さない。
    ///
    /// 耐久値は道具・遊び道具の実体の BreakableObject、残量は餌袋の実体の FoodBagContents が持つ
    /// （どちらも同じ種類の物で共有する ItemData ではなく、実体ごとの値）。
    /// 流し込みや攻撃で毎フレーム変わり得るため、持っている物の値を追いかける。
    /// </summary>
    public class HeldItemInfoView : MonoBehaviour
    {
        [SerializeField] private PlayerInventory _inventory;
        [SerializeField] private TMP_Text _nameText;

        [Header("耐久値・残量")]
        [Tooltip("耐久値・残量の行。どちらも無い物を持っているときは隠す")]
        [SerializeField] private GameObject _detailRoot;
        [SerializeField] private TMP_Text _detailText;
        [Tooltip("割合に合わせて左から伸び縮みするゲージ。右端（Anchor の Max X）を割合に合わせて動かす")]
        [SerializeField] private Image _gaugeFill;

        [Tooltip("{0}=残り耐久値, {1}=最大耐久値")]
        [SerializeField] private string _durabilityFormat = "耐久 {0}/{1}";
        [Tooltip("{0}=袋に残っている量, {1}=1袋の量。容器の案内（35/100）と同じ単位")]
        [SerializeField] private string _foodFormat = "残り {0}/{1}";

        [Tooltip("少ないと見なす割合。これ以下になるとゲージの色を変えて、壊れる・無くなるのが近いことを知らせる")]
        [Range(0f, 1f)]
        [SerializeField] private float _lowRatio = 0.25f;
        [SerializeField] private Color _normalColor = new Color(0.95f, 0.75f, 0.3f, 1f);
        [SerializeField] private Color _lowColor = new Color(0.85f, 0.15f, 0.12f, 1f);

        private FoodBagContents _bag;
        private BreakableObject _breakable;
        private float _shownCurrent = float.NaN;

        private void Awake()
        {
            // 例外で止めると他の初期化まで巻き込むため、この表示だけを止めて知らせる
            if (_inventory != null && _nameText != null && _detailRoot != null && _detailText != null && _gaugeFill != null) return;

            Debug.LogError("[持ち物の表示] HeldItemInfoView の参照（PlayerInventory・名前・耐久値と残量の行・ゲージ）に未設定があるため表示しない。" +
                           "インスペクタで割り当てること。", this);
            enabled = false;
        }

        private void Start()
        {
            _inventory.OnSlotChanged += OnSlotChanged;
            _inventory.OnSlotItemChanged += OnSlotItemChanged;
            Rebind();
        }

        private void OnDestroy()
        {
            if (_inventory == null) return;
            _inventory.OnSlotChanged -= OnSlotChanged;
            _inventory.OnSlotItemChanged -= OnSlotItemChanged;
        }

        private void OnSlotChanged(int index) => Rebind();

        private void OnSlotItemChanged(int index, ItemData item) => Rebind();

        private void Update() => RefreshDetail();

        /// <summary>選択中のスロットの物を読み直す。</summary>
        private void Rebind()
        {
            var item = _inventory.SelectedItem;
            var instance = _inventory.GetSlotInstance(_inventory.SelectedIndex);

            _nameText.gameObject.SetActive(item != null);
            if (item != null) _nameText.text = item.ItemName;

            _bag = item is FoodData && instance != null ? instance.GetComponent<FoodBagContents>() : null;
            _breakable = _bag == null && instance != null ? instance.GetComponent<BreakableObject>() : null;
            if (_breakable != null && _breakable.IsIndestructible) _breakable = null;

            _shownCurrent = float.NaN;
            _detailRoot.SetActive(_bag != null || _breakable != null);
            RefreshDetail();
        }

        private void RefreshDetail()
        {
            float current, max;
            string format;
            if (_bag != null)
            {
                current = _bag.Remaining;
                max = _bag.Capacity;
                format = _foodFormat;
            }
            else if (_breakable != null)
            {
                current = Mathf.Max(0f, _breakable.Health);
                max = _breakable.MaxHealth;
                format = _durabilityFormat;
            }
            else
            {
                // 使い切った袋・壊れた道具は、スロットから外れる前に実体が消えることがある
                if (_detailRoot.activeSelf) _detailRoot.SetActive(false);
                return;
            }

            if (current == _shownCurrent) return;
            _shownCurrent = current;

            float ratio = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            var fillRect = _gaugeFill.rectTransform;
            // Image の Filled はスプライトが無いと効かないため、長さはアンカーで変える
            fillRect.anchorMax = new Vector2(ratio, fillRect.anchorMax.y);
            _gaugeFill.enabled = ratio > 0f; // 内側の余白のぶん、0に近いと幅が負になって裏返って描かれるため
            _gaugeFill.color = ratio <= _lowRatio ? _lowColor : _normalColor;

            // 切り上げる。四捨五入だと、まだ少し残っているのに0と出てしまう
            _detailText.text = string.Format(format, Mathf.CeilToInt(current), Mathf.CeilToInt(max));
        }
    }
}
