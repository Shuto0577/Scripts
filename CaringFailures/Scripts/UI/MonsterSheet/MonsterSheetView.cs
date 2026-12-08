using System;
using System.Text;
using System.Threading;
using Cysharp.Threading.Tasks;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    /// <summary>
    /// 世話対象の資料（左上をホチキスで留めた紙の束）。Tab で両手を使って手元から取り出して掲げ、もう一度 Tab で手元へしまう。
    /// 読んでいる間は両手で束の左右を持つ。E（またはホイールを下）で次の紙へ、Q（またはホイールを上）で前の紙へ戻る。
    ///   1枚目：名前・性格とその効果・好み
    ///   2枚目：ステータスごとの行動
    ///   3枚目：誕生経緯
    ///
    /// めくり方：右手が一番上の紙の右下の角をつまみ、留めてある上端を支点に上へめくり上げる。
    /// 持ち上げきったところで手を離し、紙は束の上を越えて裏側へ回る。戻るときは右手が裏側の一番外の紙の角をつまみ、
    /// 上を越えて前へ持ってくる。紙は硬い板として回すため、ホチキスの位置（左上）を通る軸をわずかに傾けて、
    /// 角で留めた紙らしく少し斜めにめくれるようにしている。
    ///
    /// 紙の束は手に持つ3Dの物（紙ごとに World Space の Canvas）。持ち上げ・しまう動きと両手の追従は
    /// PlayerHands 経由で ReadingSequence（資料を読む動作）が行う。ここは入力・中身・めくり・案内・音を受け持つ。
    /// 見ている間は移動と視点操作だけができる。演出中や他の画面が開いたときは自動でしまう。
    /// </summary>
    public class MonsterSheetView : MonoBehaviour

    {
        /// <summary>束の一番前の紙の描く順。後ろの紙ほど小さくする</summary>
        private const int FrontSortingOrder = 10;
        /// <summary>めくっている途中で、まだ束の前側にある紙は一番上に描く</summary>
        private const int TurningFrontSortingOrder = 30;
        /// <summary>めくっている途中で、束の裏側へ回った紙は一番下に描く</summary>
        private const int TurningBackSortingOrder = 0;
        /// <summary>一周（裏へ回りきる）の角度</summary>
        private const float FullTurnAngle = 360f;
        /// <summary>この角度を越えると、紙は束の上を越えて裏側にある（描く順を一番下へ切り替える）</summary>
        private const float OverTheTopAngle = 180f;
        /// <summary>カメラが見つからないときに使う画角（度）</summary>
        private const float FallbackFieldOfView = 60f;

        [Header("中身")]
        [Tooltip("紹介文を読む世話対象。未設定ならシーンから探す")]
        [SerializeField] private CaringTargetParameters _target;
        [SerializeField] private TextMeshProUGUI _nameText;
        [SerializeField] private TextMeshProUGUI _firstBodyText;
        [SerializeField] private TextMeshProUGUI _statusBehavioursText;
        [SerializeField] private TextMeshProUGUI _birthStoryText;
        [Tooltip("1枚目の見出し（性格・好み）の色")]
        [SerializeField] private Color _headingColor = new Color(0.55f, 0.12f, 0.08f, 1f);
        [Tooltip("性格の効果の色")]
        [SerializeField] private Color _effectColor = new Color(0.4f, 0.37f, 0.33f, 1f);

        [Header("紙の束")]
        [Tooltip("手に持つ束全体。原点が紙の中央で、ItemGripPoints で左右の手の位置を持つ")]
        [SerializeField] private Transform _stack;
        [Tooltip("紙（上から順に）。それぞれ左上（ホチキスの位置）を原点にした World Space の Canvas")]
        [SerializeField] private Canvas[] _sheets;
        [Tooltip("紙の表の中身。紙の裏が見えている間は隠す（裏から文字が反転して透けるのを防ぐ）")]
        [SerializeField] private CanvasGroup[] _sheetContents;
        [Tooltip("めくるとき右手がつまむ、紙の右下の角")]
        [SerializeField] private Transform[] _turnCorners;
        [Tooltip("紙を重ねる間隔（m）。重なり方は描く順で決めるので、見た目の厚み程度でよい")]
        [SerializeField] private float _sheetSpacing = 0.001f;

        [Header("持ち方（視点基準）")]
        [Tooltip("読むときに紙の高さが視界の高さのどれだけを占めるか。この割合になる距離へ自動で掲げる（画角が変わっても読みやすい大きさにするため）")]
        [SerializeField, Range(0.3f, 0.95f)] private float _viewHeightRatio = 0.72f;
        [Tooltip("読むときの位置のずらし（左右・上下, m）。前後の距離は上の割合から決まる")]
        [SerializeField] private Vector2 _readOffset = new Vector2(0f, -0.02f);
        [Tooltip("読むときの傾き（度）。X＝上端を奥へ倒す、Z＝ひねり")]
        [SerializeField] private Vector3 _readEulerAngles = new Vector3(8f, 0f, -2f);
        [Tooltip("しまっているときの位置（視点基準, m）。画面の下の外＝手元")]
        [SerializeField] private Vector3 _storedLocalPosition = new Vector3(0.04f, -0.45f, 0.22f);
        [Tooltip("しまっているときの傾き（度）。束を寝かせて手元に持っている向き")]
        [SerializeField] private Vector3 _storedEulerAngles = new Vector3(70f, 0f, 12f);

        [Header("めくる")]
        [Tooltip("1枚を裏へ回しきるまでの時間")]
        [SerializeField] private float _turnDuration = 0.8f;
        [SerializeField] private Ease _turnEase = Ease.InOutSine;
        [Tooltip("めくる軸の傾き（度）。0なら上端に沿ってまっすぐめくれる。左上の角で留めた紙らしく、少し斜めにめくれるようにする")]
        [SerializeField] private float _turnAxisTilt = 12f;
        [Tooltip("進むとき、右手が紙を離す角度（度）。それより先は紙だけが束の上を越えて裏へ回る")]
        [SerializeField, Range(30f, 170f)] private float _releaseAngle = 110f;

        [Header("案内")]
        [Tooltip("しまっている間・見ている間の案内を出す文字。空なら出さない")]
        [SerializeField] private TextMeshProUGUI _keyHintText;
        [Tooltip("しまっている間の案内。{0} に資料のキーが入る")]
        [SerializeField] private string _keyHintFormat = "［{0}］資料を見る";
        [Tooltip("見ている間の案内。{0} 戻る・{1} 進む・{2} しまうキーが入る")]
        [SerializeField] private string _readingHintFormat = "［{0}］［{1}］めくる　　［{2}］しまう";

        [Header("音")]
        [SerializeField] private SoundCue _takeOutSound;
        [SerializeField] private SoundCue _putAwaySound;
        [SerializeField] private SoundCue _pageTurnSound;

        private PlayerInputReceiver _receiver;
        private PlayerInput _playerInput;
        private PlayerHands _hand;
        private InputAction _previousAction;
        private InputAction _nextAction;
        private bool _wasPressed;
        private string _lastControlScheme;

        /// <summary>裏へ回した紙の数。上から順にめくるので、次にめくるのは _sheets[_turnedCount]</summary>
        private int _turnedCount;
        private bool _isTurning;
        private CancellationTokenSource _turnCts;

        /// <summary>出している（出す途中を含む）。しまう途中からは false</summary>
        public bool IsOut { get; private set; }

        private RectTransform FirstSheet => (RectTransform)_sheets[0].transform;
        private float SheetHeight => FirstSheet.rect.height * FirstSheet.localScale.y;

        /// <summary>めくる軸。ホチキスの位置（紙の原点）を通り、上端の向きから _turnAxisTilt だけ傾ける</summary>
        private Vector3 TurnAxis => Quaternion.Euler(0f, 0f, -_turnAxisTilt) * Vector3.right;

        private void Awake()
        {
            if (_target == null) _target = FindAnyObjectByType<CaringTargetParameters>();
            if (_target == null || _target.SpeciesData == null)

                Debug.LogError("[資料] 世話対象（CaringTargetParameters）か種族データが見つからないため、資料に紹介文を出せない。", this);

            ResetSheets();
            _stack.gameObject.SetActive(false);
        }

        private void Start()
        {
            _receiver = FindAnyObjectByType<PlayerInputReceiver>();
            if (_receiver == null)
            {

                Debug.LogError("[資料] PlayerInputReceiver が見つからないため、Tab で資料を出せない。", this);
                return;
            }
            _playerInput = _receiver.GetComponent<PlayerInput>();
            _hand = _receiver.GetComponent<PlayerHands>();
            if (_hand == null)

                Debug.LogError("[資料] プレイヤーに PlayerHands が無いため、資料を手に持てない。", this);

            // めくるのは、資料を見ている間は使わないスロット切り替えのキー（Q / E）
            if (_playerInput != null)
            {
                _previousAction = _playerInput.actions.FindAction("Previous");
                _nextAction = _playerInput.actions.FindAction("Next");
            }

            FillContent();
            RefreshHint();
        }

        private void OnDestroy()
        {
            CancelTurn();
            if (_receiver != null) _receiver.UnblockActions(this);
        }

        private void Update()
        {
            if (_receiver == null || _hand == null) return;

            if (IsOut && ShouldForcePutAway())
            {
                PutAway();
                return;
            }

            bool pressed = _receiver.monsterSheet;
            if (pressed && !_wasPressed)
            {
                if (IsOut) PutAway();
                else if (!ShouldForcePutAway()) TakeOut();
            }
            _wasPressed = pressed;

            if (IsOut) HandleTurnInput();
            if (_playerInput != null && _playerInput.currentControlScheme != _lastControlScheme) RefreshHint();
        }

        /// <summary>
        /// 演出（ジャンプスケア・殺害演出）で行動入力が止められた、または他の画面（日給集計など）が操作を奪ったときはしまう。
        /// ポーズは持ったまま止めて、再開したらそのまま読めるようにする。
        /// </summary>
        private bool ShouldForcePutAway()
            => !_receiver.actionInputEnabled || (PlayerControlLock.IsLocked && !GamePause.IsPaused);

        // ---------------- 出し入れ ----------------

        private void TakeOut()
        {
            // 毎回1枚目から読ませる（しまっている間に戻しておく）
            ResetSheets();

            // 拾う・置く等の途中で手がふさがっていれば出さない（終わってから押し直す）
            var stored = new Pose(_storedLocalPosition, Quaternion.Euler(_storedEulerAngles));
            if (!_hand.BeginReading(_stack.gameObject, stored, ComputeReadPose())) return;

            IsOut = true;
            _receiver.BlockActions(this);
            RefreshHint();
            WorldSoundPlayer.Play(_takeOutSound, _receiver.transform.position, this);
        }

        private void PutAway()
        {
            if (!_hand.EndReading(OnStored)) return;

            CancelTurn();
            IsOut = false;
            WorldSoundPlayer.Play(_putAwaySound, _receiver.transform.position, this);
        }

        /// <summary>束が手元にしまわれた（見えなくなった）。ここで初めて行動入力を戻す</summary>
        private void OnStored()
        {
            _receiver.UnblockActions(this);
            ResetSheets();
            RefreshHint();
        }

        /// <summary>
        /// 紙の高さが視界の高さの _viewHeightRatio を占める距離に掲げる。
        /// 一人称カメラの画角はシーンごとに違い得るため、距離を決め打ちにすると大きすぎたり小さすぎたりする。
        /// </summary>
        private Pose ComputeReadPose()
        {
            var camera = Camera.main;
            float fieldOfView = camera != null ? camera.fieldOfView : FallbackFieldOfView;
            float viewHeightAtOneMeter = 2f * Mathf.Tan(fieldOfView * 0.5f * Mathf.Deg2Rad);
            float distance = SheetHeight / (viewHeightAtOneMeter * _viewHeightRatio);

            return new Pose(new Vector3(_readOffset.x, _readOffset.y, distance), Quaternion.Euler(_readEulerAngles));
        }

        // ---------------- めくる ----------------

        private void HandleTurnInput()
        {
            // 持ち上げきってから。めくっている途中は次の入力を受けない
            if (_isTurning || !_hand.IsReading) return;

            float wheel = Mouse.current != null ? Mouse.current.scroll.ReadValue().y : 0f;
            bool next = (_nextAction != null && _nextAction.WasPressedThisFrame()) || wheel < 0f;
            bool previous = (_previousAction != null && _previousAction.WasPressedThisFrame()) || wheel > 0f;

            // 最後の紙はめくらない（めくると白い裏しか残らない）
            if (next && _turnedCount < _sheets.Length - 1) TurnAsync(forward: true).Forget();
            else if (previous && _turnedCount > 0) TurnAsync(forward: false).Forget();
        }

        /// <summary>
        /// 1枚めくる（進む）か、裏の一番外の紙を前へ戻す。右手がその紙の右下の角をつまんで一緒に動く。
        /// 進むときは途中（_releaseAngle）で手を離し、紙だけが束の上を越えて裏へ回る。
        /// 戻るときは裏から前へ戻しきるまで手で持っていく。
        /// </summary>
        private async UniTaskVoid TurnAsync(bool forward)
        {
            _isTurning = true;
            CancelTurn();
            _turnCts = new CancellationTokenSource();
            var ct = _turnCts.Token;

            int index = forward ? _turnedCount : _turnedCount - 1;
            bool handHolding = true;

            try
            {
                // ① 右手を紙の角へ伸ばす（持っている右端から、すぐ下の角へ）
                _hand.SetPageHand(_turnCorners[index]);
                await UniTask.Delay(TimeSpan.FromSeconds(_hand.PageHandBlendDuration), cancellationToken: ct);

                // ② 留めてある上端を支点に回す。前側にある間は一番上、裏へ回ったら一番下に描く
                WorldSoundPlayer.Play(_pageTurnSound, _receiver.transform.position, this);

                float from = forward ? 0f : FullTurnAngle;
                float to = forward ? FullTurnAngle : 0f;
                float angle = from;
                await DOTween.To(() => angle, value =>
                    {
                        angle = value;
                        ApplyTurnAngle(index, value);

                        // 進むときは持ち上げきったところで手を離す（手が束の裏まで回り込まないように）
                        if (forward && handHolding && value >= _releaseAngle)
                        {
                            handHolding = false;
                            _hand.SetPageHand(null);
                        }
                    }, to, _turnDuration)
                    .SetEase(_turnEase)
                    .SetLink(gameObject)
                    .ToUniTask(cancellationToken: ct);

                _turnedCount = forward ? _turnedCount + 1 : _turnedCount - 1;
                ArrangeStack();
            }
            catch (OperationCanceledException)
            {
            }
            finally
            {
                // ③ 手を持っている位置（束の右端）へ戻す
                _hand.SetPageHand(null);
                _isTurning = false;
            }
        }

        /// <summary>めくっている紙1枚の角度を反映する。束の上を越えたかどうかで描く順を切り替え、裏が見えている間は文字を隠す</summary>
        private void ApplyTurnAngle(int index, float angle)
        {
            var sheet = _sheets[index].transform;

            Quaternion rotation = Quaternion.AngleAxis(angle, TurnAxis);
            sheet.localRotation = rotation;

            // 前側（0〜180°）にある間は束の一番上、越えたら束の一番下
            bool overTheTop = angle > OverTheTopAngle;
            _sheets[index].sortingOrder = overTheTop ? TurningBackSortingOrder : TurningFrontSortingOrder;

            Vector3 front = rotation * Vector3.back;
            _sheetContents[index].alpha = front.z < 0f ? 1f : 0f;
        }

        /// <summary>
        /// 重なり順に並べ直す。前から「まだめくっていない紙（上から順）」「裏へ回した紙（先に回した物ほど内側）」の順。
        /// 裏へ回した紙は最後に回した物が一番外になるので、戻すときはそれから戻る。
        /// </summary>
        private void ArrangeStack()
        {
            int position = 0;
            for (int i = _turnedCount; i < _sheets.Length; i++) PlaceInStack(i, position++);
            for (int i = 0; i < _turnedCount; i++) PlaceInStack(i, position++);
        }

        private void PlaceInStack(int index, int position)
        {
            var sheet = _sheets[index].transform;

            Vector3 staplePoint = sheet.localPosition;
            sheet.localPosition = new Vector3(staplePoint.x, staplePoint.y, position * _sheetSpacing);
            sheet.localRotation = Quaternion.identity;
            _sheets[index].sortingOrder = FrontSortingOrder - position;
            _sheetContents[index].alpha = 1f;
        }

        /// <summary>すべての紙を1枚目が上の状態へ戻す。手に持っていない間に呼ぶ</summary>
        private void ResetSheets()
        {
            CancelTurn();
            _turnedCount = 0;
            _isTurning = false;
            ArrangeStack();
        }

        private void CancelTurn()
        {
            _turnCts?.Cancel();
            _turnCts?.Dispose();
            _turnCts = null;
        }

        // ---------------- 中身・案内 ----------------

        private void FillContent()
        {
            var species = _target != null ? _target.SpeciesData : null;
            if (species == null) return;

            _nameText.text = species.DisplayName;
            _firstBodyText.text = BuildFirstBody(species);
            _statusBehavioursText.text = species.StatusBehaviours;
            _birthStoryText.text = species.BirthStory;
        }

        /// <summary>1枚目の本文（性格とその効果・好み）</summary>
        private string BuildFirstBody(CaringTargetSpeciesData species)
        {
            string heading = ColorUtility.ToHtmlStringRGB(_headingColor);
            string effect = ColorUtility.ToHtmlStringRGB(_effectColor);
            var personality = _target.GetComponent<CaringTargetPersonality>();

            var text = new StringBuilder();
            text.Append($"<color=#{heading}><b>性格</b></color>\n");
            if (personality == null || personality.Personalities.Count == 0)
            {
                text.Append("特になし\n");
            }
            else
            {
                foreach (var type in personality.Personalities)
                    text.Append($"・{GameTermLabels.Of(type)}\n　<color=#{effect}>{GameTermLabels.EffectOf(type)}</color>\n");
            }

            text.Append($"\n<color=#{heading}><b>好み</b></color>\n");
            text.Append(species.Preferences);
            return text.ToString();
        }

        /// <summary>キーの名前は割り当てから読む（キーボードなら Tab・Q・E、パッドなら View・十字キー等）。</summary>
        private void RefreshHint()
        {
            _lastControlScheme = _playerInput != null ? _playerInput.currentControlScheme : null;
            if (_keyHintText == null) return;

            string sheetKey = KeyOf("MonsterSheet", "Tab");
            _keyHintText.text = IsOut
                ? string.Format(_readingHintFormat, KeyOf("Previous", "Q"), KeyOf("Next", "E"), sheetKey)
                : string.Format(_keyHintFormat, sheetKey);
        }

        private string KeyOf(string actionName, string fallback)
        {
            var action = _playerInput != null ? _playerInput.actions.FindAction(actionName) : null;
            return action != null ? InputKeyLabels.Of(action, _lastControlScheme) : fallback;
        }
    }
}
