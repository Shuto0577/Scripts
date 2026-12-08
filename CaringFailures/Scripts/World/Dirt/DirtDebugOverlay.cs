using UnityEngine;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    /// <summary>
    /// 汚れ・掃除システムの動作確認用オーバーレイ。
    ///
    /// 空の GameObject にこれ1つ付けるだけで動く。参照は実行時に自分で探すため、
    /// Inspector での配線は不要（確認したいときに足して、要らなくなったら外す使い方を想定）。
    /// 表示は IMGUI で描いており、Canvas も TextMeshPro も要らない。
    ///
    /// 見られるもの：
    /// 　・必要なコンポーネントが揃っているかの診断
    /// 　・部屋の汚れ量、清潔度、出ているシミと体の汚れの残量
    /// 　・汚れマスクの中身（塗った位置と消した位置が合っているかの確認に使う）
    /// 　・汚れの発生と一括消去
    /// </summary>
    public class DirtDebugOverlay : MonoBehaviour
    {
        private const float PanelWidth = 360f;
        private const float MaskPreviewSize = 128f;

        [Tooltip("表示を切り替えるキー")]
        [SerializeField] private Key _toggleKey = Key.F4;

        [Tooltip("起動直後から表示するか")]
        [SerializeField] private bool _visibleOnStart;

        [Tooltip("汚れマスクの中身も表示する。塗る位置と消す位置のズレを見るのに使う")]
        [SerializeField] private bool _showMasks = true;

        [Tooltip("視線で汚れを置くときの到達距離")]
        [SerializeField] private float _gazeDistance = 10f;

        private BodyDirtLayer _bodyDirt;
        private CaringTargetParameters _parameters;
        private SkinnedMeshUvProbe _uvProbe;
        private CaringTargetMessEmitter _messEmitter;
        private bool _isVisible;
        private Vector2 _scroll;
        private GUIStyle _headerStyle;

        /// <summary>
        /// 見出し用のスタイル。GUI.skin は OnGUI の中でしか触れないため、遅延生成する。
        /// </summary>
        private GUIStyle HeaderStyle
            => _headerStyle ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };

        private void Awake()
        {
            // 製品版では開けないようにする
            if (!EditorOnlyDebug.IsAvailable) enabled = false;
        }

        private void Start()
        {
            if (!EditorOnlyDebug.IsAvailable) return;

            _isVisible = _visibleOnStart;
            RefreshReferences();
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard[_toggleKey].wasPressedThisFrame) return;

            _isVisible = !_isVisible;
            if (_isVisible) RefreshReferences();
        }

        /// <summary>
        /// 世話対象はステージ開始時に生成される可能性があるため、
        /// 起動時に一度だけでなく表示のたびに探し直す。
        /// </summary>
        private void RefreshReferences()
        {
            _bodyDirt = FindAnyObjectByType<BodyDirtLayer>();
            _parameters = FindAnyObjectByType<CaringTargetParameters>();
            _uvProbe = FindAnyObjectByType<SkinnedMeshUvProbe>();
            _messEmitter = FindAnyObjectByType<CaringTargetMessEmitter>();
        }

        private void OnGUI()
        {
            if (!_isVisible) return;

            GUILayout.BeginArea(new Rect(10f, 10f, PanelWidth, Screen.height - 20f), GUI.skin.box);
            _scroll = GUILayout.BeginScrollView(_scroll);

            GUILayout.Label($"汚れデバッグ（{_toggleKey} で開閉）", HeaderStyle);

            DrawSetupSection();
            GUILayout.Space(6f);
            DrawValueSection();
            GUILayout.Space(6f);
            DrawSpawnSection();
            GUILayout.Space(6f);
            DrawCleanlinessSection();

            if (_showMasks)
            {
                GUILayout.Space(6f);
                DrawMaskSection();
            }

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private void DrawSetupSection()
        {
            GUILayout.Label("セットアップ", HeaderStyle);
            DrawPresence("DirtSystem", DirtSystem.Instance != null, "部屋の汚れが一切出ない");
            DrawPresence("RoomEnvironment", RoomEnvironment.Instance != null, "汚れ量が集計されない");
            DrawPresence("RoomDirtSpawner", RoomDirtSpawner.Instance != null, "時間経過で埃が溜まらない");
            DrawPresence("CaringTargetMessEmitter", _messEmitter != null, "食べこぼし・排泄が出ない");
            DrawPresence("BodyDirtLayer", _bodyDirt != null, "体の汚れが出ない");
            DrawPresence("SkinnedMeshUvProbe", _uvProbe != null, "世話対象に触れず、体も洗えない");
            DrawPresence("読み戻し行順の実測", DirtMaskOrientation.IsCalibrated,
                "体の汚れを落としきった判定が始まらない");

            GUILayout.Space(4f);
            DrawGazeTarget();
        }

        /// <summary>
        /// 視線の先に何が当たっていて、それがインタラクト対象として解決できるかを出す。
        /// 「触れない」「使えない」の原因は、当たり判定が無いのか、
        /// 当たっているが対象として解決されないのかで直し方が変わる。
        /// </summary>
        private void DrawGazeTarget()
        {
            GUILayout.Label("視線の先", HeaderStyle);

            if (!TryGazeHit(out RaycastHit hit))
            {
                GUILayout.Label("  何も当たっていない");
                return;
            }

            string layerName = LayerMask.LayerToName(hit.collider.gameObject.layer);
            GUILayout.Label($"  {hit.collider.name}（レイヤー: {layerName}）");

            var interactable = hit.collider.GetComponentInParent<IInteractable>();
            if (interactable == null)
            {
                GUILayout.Label("  IInteractable が親に無い → 触れない");
                return;
            }

            string role = interactable is IItemTarget ? "使用ボタン（手の物を使う）" : "インタラクトボタン";
            GUILayout.Label($"  {(interactable as MonoBehaviour)?.GetType().Name} / {role}");
        }

        private static void DrawPresence(string label, bool exists, string consequenceIfMissing)
        {
            GUILayout.Label(exists ? $"  OK   {label}" : $"  無し {label} … {consequenceIfMissing}");
        }

        private void DrawValueSection()
        {
            GUILayout.Label("数値", HeaderStyle);

            if (RoomEnvironment.Instance != null)
            {
                GUILayout.Label($"  部屋の汚れ: {RoomEnvironment.Instance.RoomDirtLevel:F1} / 100");
            }

            if (_parameters != null)
            {
                float cleanliness = _parameters.GetParameter(ParameterType.Cleanliness);
                GUILayout.Label($"  清潔度: {cleanliness:F0} / {CaringTargetParameters.MaxValue:F0}");
            }

            if (DirtSystem.Instance != null)
            {
                var stains = DirtSystem.Instance.ActiveStains;
                GUILayout.Label($"  部屋のシミ: {stains.Count} 個");
                for (int i = 0; i < stains.Count; i++)
                {
                    GUILayout.Label($"    #{i} 残量 {stains[i].Remaining * 100f:F0}%");
                }
            }

            if (_bodyDirt != null)
            {
                GUILayout.Label($"  体の汚れ: {_bodyDirt.SpotCount} 個");
                for (int i = 0; i < _bodyDirt.SpotCount; i++)
                {
                    GUILayout.Label($"    #{i} 残量 {_bodyDirt.GetSpotRemaining(i) * 100f:F0}%");
                }
            }
        }

        private void DrawSpawnSection()
        {
            GUILayout.Label("汚れを出す", HeaderStyle);

            if (GUILayout.Button("視線の先にシミを1つ")) SpawnStainAtGaze();
            if (GUILayout.Button("食べこぼしを発生（世話対象の口から）")) _messEmitter?.SpillFood();
            if (GUILayout.Button("排泄の飛沫を発生（世話対象から）")) _messEmitter?.SplashExcrement();
            if (GUILayout.Button("食い散らかしのゴミを発生")) _messEmitter?.SpillGarbage();
            if (GUILayout.Button("体の汚れを1つ追加")) _bodyDirt?.AddDirtSpot();

            GUILayout.Space(4f);
            if (GUILayout.Button("部屋のシミを全消し")) DirtSystem.Instance?.ClearAllStains();
            if (GUILayout.Button("体の汚れを全消し")) _bodyDirt?.ClearAllDirt();
        }

        private void DrawCleanlinessSection()
        {
            if (_parameters == null) return;

            GUILayout.Label("清潔度を動かす（体の汚れが増えるか確認する）", HeaderStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("-100")) _parameters.AddParameter(ParameterType.Cleanliness, -100f, ParameterChangeCause.Debug);
            if (GUILayout.Button("+100")) _parameters.AddParameter(ParameterType.Cleanliness, 100f, ParameterChangeCause.Debug);
            GUILayout.EndHorizontal();
        }

        /// <summary>
        /// マスクの中身をそのまま表示する。
        /// 汚れが見えているのに擦っても消えない、といった場合に
        /// 「塗った場所」と「消した場所」がどうズレているかがここで分かる。
        /// </summary>
        private void DrawMaskSection()
        {
            GUILayout.Label("汚れマスク", HeaderStyle);

            if (_bodyDirt != null && _bodyDirt.Mask != null)
            {
                GUILayout.Label("  体（UV空間）");
                GUILayout.Box(_bodyDirt.Mask, GUILayout.Width(MaskPreviewSize), GUILayout.Height(MaskPreviewSize));
            }

            DirtStain stain = FindStainAtGaze();
            if (stain != null && stain.Mask != null)
            {
                GUILayout.Label("  視線の先のシミ");
                GUILayout.Box(stain.Mask, GUILayout.Width(MaskPreviewSize), GUILayout.Height(MaskPreviewSize));
            }
        }

        private void SpawnStainAtGaze()
        {
            if (!TryGazeHit(out RaycastHit hit)) return;
            DirtSystem.Instance?.SpawnStain(hit.point, hit.normal);
        }

        private bool TryGazeHit(out RaycastHit hit)
        {
            hit = default;

            var camera = Camera.main;
            if (camera == null) return false;

            var ray = new Ray(camera.transform.position, camera.transform.forward);
            return Physics.Raycast(ray, out hit, _gazeDistance, ~0, QueryTriggerInteraction.Ignore);
        }

        /// <summary>視線の先にあるシミを探す。マスクの中身を覗く対象を選ぶために使う。</summary>
        private DirtStain FindStainAtGaze()
        {
            if (DirtSystem.Instance == null) return null;
            if (!TryGazeHit(out RaycastHit hit)) return null;

            var stains = DirtSystem.Instance.ActiveStains;
            DirtStain nearest = null;
            float nearestDistance = float.MaxValue;

            for (int i = 0; i < stains.Count; i++)
            {
                float distance = (stains[i].transform.position - hit.point).sqrMagnitude;
                if (distance >= nearestDistance) continue;

                nearestDistance = distance;
                nearest = stains[i];
            }

            return nearest;
        }
    }
}
