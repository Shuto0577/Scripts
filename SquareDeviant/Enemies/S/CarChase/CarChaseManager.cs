using UnityEngine;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using System.Threading;

public enum CarPositionType { Ranged, Left, Right, Back, BackLeft, BackRight }

public class CarChaseManager : MonoBehaviour
{
    public static CarChaseManager Instance;

    [System.Serializable]
    public class PhasePattern
    {
        public int gunEnemyCount;
        public int meleeEnemyCount;
    }

    [System.Serializable]
    public class ChasePhase
    {
        public List<PhasePattern> patterns = new List<PhasePattern>();
    }

    [Header("フェーズ設定")]
    public List<ChasePhase> phases;
    private int currentPhaseIndex = 0;

    [Header("プレハブ")]
    public GameObject gunCarPrefab;
    public GameObject meleeCarPrefab;

    [Header("プレイヤーの車情報")]
    public Transform playerCarCenter;
    public GameObject playerLeftWall;
    public GameObject playerRightWall;
    public GameObject playerBackWall;

    [Header("CC_Gunnerの生成範囲（デバッグ用）")]
    [SerializeField] private float minRate = 1f;
    [SerializeField] private float maxRate = 1f;

    private readonly List<GameObject> activeEnemies = new List<GameObject>();
    public List<EnemyCarController> activeCars = new List<EnemyCarController>();

    private bool leftOccupied;
    private bool rightOccupied;
    private bool backOccupied;
    private bool backLeftOccupied;
    private bool backRightOccupied;

    private EnemyCarController _dockedLeftCar;
    private EnemyCarController _dockedRightCar;
    private EnemyCarController _dockedBackCar;
    private EnemyCarController _dockedBackLeftCar;
    private EnemyCarController _dockedBackRightCar;

    private readonly Queue<int> _spawnQueue = new Queue<int>();

    private readonly List<Vector3> _usedRangedOffsets = new List<Vector3>();

    private CancellationTokenSource _cts;

    private void Awake() { Instance = this; }

    private void OnEnable()
    {
        _cts = new CancellationTokenSource();

        _dockedLeftCar = null;
        _dockedRightCar = null;
        _dockedBackCar = null;
        _dockedBackLeftCar = null;
        _dockedBackRightCar = null;

        StartPhase(currentPhaseIndex, _cts.Token).Forget();
    }

    private void OnDisable()
    {
        _cts?.Cancel();
        _cts?.Dispose();
        _cts = null;
    }

    private async UniTaskVoid StartPhase(int phaseIndex, CancellationToken token)
    {
        try
        {
            // ビルド後の初期化タイミングのズレを防ぐため、開始時に少し待機（プレイヤーの車の配置完了を待つ）
            if (phaseIndex == 0)
            {
                await UniTask.Delay(1500, cancellationToken: token);
            }

            if (phaseIndex >= phases.Count)
            {
                Debug.Log("★カーチェイス クリア！★");
                if (BattleManager.Instance != null)
                {
                    BattleManager.Instance.GameClear(null, false);
                }
                return;
            }

            ChasePhase phase = phases[phaseIndex];
            activeEnemies.Clear();
            activeCars.Clear();

            // ポジション占有フラグをリセット（再利用時に剣敵がWait状態のまま生成されるバグを防ぐ）
            leftOccupied = false;
            rightOccupied = false;
            backOccupied = false;
            backLeftOccupied = false;
            backRightOccupied = false;

            _spawnQueue.Clear();
            if (phase.patterns.Count > 0)
            {
                PhasePattern selectedPattern = phase.patterns[Random.Range(0, phase.patterns.Count)];

                var tempList = new List<int>(selectedPattern.gunEnemyCount + selectedPattern.meleeEnemyCount);
                for (int i = 0; i < selectedPattern.gunEnemyCount; i++) tempList.Add(0);
                for (int i = 0; i < selectedPattern.meleeEnemyCount; i++) tempList.Add(1);

                for (int i = tempList.Count - 1; i > 0; i--)
                {
                    int r = Random.Range(0, i + 1);
                    (tempList[i], tempList[r]) = (tempList[r], tempList[i]);
                }

                foreach (int v in tempList) _spawnQueue.Enqueue(v);
            }

            int totalSpawns = _spawnQueue.Count;
            for (int i = 0; i < totalSpawns; i++)
            {
                SpawnEnemyFromQueue();
                await UniTask.Delay(800, cancellationToken: token);
            }

            while (activeEnemies.Count > 0)
            {
                activeEnemies.RemoveAll(e => e == null || !e.activeInHierarchy);
                activeCars.RemoveAll(c => c == null || !c.gameObject.activeInHierarchy);
                await UniTask.Delay(100, cancellationToken: token);
            }

            if (activeCars.Count > 0)
            {
                foreach (var car in activeCars)
                {
                    if (car != null && !car.IsLeaving)
                        car.TriggerLeave(false);
                }

                while (activeCars.Count > 0)
                {
                    activeCars.RemoveAll(c => c == null || !c.gameObject.activeInHierarchy);
                    await UniTask.Delay(100, cancellationToken: token);
                }
            }

            currentPhaseIndex++;
            await UniTask.Delay(2000, cancellationToken: token);
            StartPhase(currentPhaseIndex, token).Forget();
        }
        catch (System.OperationCanceledException) { }
    }

    private Vector2 GetCombatFieldRadius()
    {
        if (Camera.main != null)
        {
            float minX = Camera.main.ViewportToWorldPoint(new Vector3(1f / 4.2f, 0, Camera.main.nearClipPlane)).x;
            float maxX = Camera.main.ViewportToWorldPoint(new Vector3(1f - (1f / 4.2f), 0, Camera.main.nearClipPlane)).x;
            float minY = Camera.main.ViewportToWorldPoint(new Vector3(0, 0, Camera.main.nearClipPlane)).y;
            float maxY = Camera.main.ViewportToWorldPoint(new Vector3(0, 1, Camera.main.nearClipPlane)).y;

            return new Vector2((maxX - minX) * 0.5f, (maxY - minY) * 0.5f);
        }
        return new Vector2(8f, 10f);
    }

    private Vector3 GetRangedOffset()
    {
        _usedRangedOffsets.Clear();
        foreach (var car in activeCars)
        {
            if (car == null || !car.gameObject.activeInHierarchy) continue;
            if (car.positionType == CarPositionType.Ranged)
                _usedRangedOffsets.Add(car.TargetOffset);
        }

        Vector2 fieldRadius = GetCombatFieldRadius();

        Vector2 maxRadii = fieldRadius * maxRate; 
        Vector2 minRadii = maxRadii * minRate;

        Vector3 offset = Vector3.zero;

        for (int attempts = 0; attempts < 30; attempts++)
        {
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float radiusRatio = Random.Range(0.7f, 1.0f); // 最小半径〜最大半径の割合

            // X軸, Y軸それぞれの半径に基づいて楕円状に配置
            offset = new Vector3(Mathf.Cos(angle) * maxRadii.x * radiusRatio, Mathf.Sin(angle) * maxRadii.y * radiusRatio, 0f);

            // プレイヤーの真上（Y軸プラス方向かつX軸が近い位置）は自車と重なって不自然になるため除外する
            if (Mathf.Abs(offset.x) < 4.5f && offset.y > 0f) continue;

            bool valid = true;
            foreach (var up in _usedRangedOffsets)
            {
                if (Vector3.Distance(offset, up) < 4f) { valid = false; break; }
            }
            if (valid) break;
        }
        return offset;
    }

    private void SpawnEnemyFromQueue()
    {
        if (_spawnQueue.Count == 0) return;

        int type = _spawnQueue.Dequeue();

        bool assigned = false;
        CarPositionType posType = CarPositionType.Ranged;

        if (type == 1)
        {
            if (!backOccupied) { posType = CarPositionType.Back; backOccupied = true; assigned = true; }
            else if (!leftOccupied) { posType = CarPositionType.Left; leftOccupied = true; assigned = true; }
            else if (!rightOccupied) { posType = CarPositionType.Right; rightOccupied = true; assigned = true; }
            else if (leftOccupied && backOccupied && !backLeftOccupied) { posType = CarPositionType.BackLeft; backLeftOccupied = true; assigned = true; }
            else if (rightOccupied && backOccupied && !backRightOccupied) { posType = CarPositionType.BackRight; backRightOccupied = true; assigned = true; }

            if (!assigned) type = 0;
        }

        Vector3 spawnPos = playerCarCenter.position;

        if (type == 0)
        {
            Vector3 offset = GetRangedOffset();
            spawnPos += offset.normalized * 25f;

            GameObject car = ObjectPoolManager.Instance.GetObject(gunCarPrefab, spawnPos, Quaternion.identity);
            var carCtrl = car.GetComponent<EnemyCarController>();
            var gunEnemy = car.GetComponentInChildren<CC_GunController>(true);

            if (gunEnemy != null)
            {
                gunEnemy.gameObject.SetActive(true);
                activeEnemies.Add(gunEnemy.gameObject);
                carCtrl.Initialize(CarPositionType.Ranged, playerCarCenter, () => gunEnemy.OnArrivedAtPosition(), offset);
            }
            activeCars.Add(carCtrl);
        }
        else
        {
            if (posType == CarPositionType.Left || posType == CarPositionType.BackLeft)
                spawnPos += new Vector3(Random.Range(-10f, -6f), -15f, 0);
            else if (posType == CarPositionType.Right || posType == CarPositionType.BackRight)
                spawnPos += new Vector3(Random.Range(6f, 10f), -15f, 0);
            else
                spawnPos += new Vector3(Random.Range(-2f, 2f), -18f, 0);

            GameObject car = ObjectPoolManager.Instance.GetObject(meleeCarPrefab, spawnPos, Quaternion.identity);
            var carCtrl = car.GetComponent<EnemyCarController>();
            var swordEnemy = car.GetComponentInChildren<CC_SwordController>(true);

            if (swordEnemy != null)
            {
                swordEnemy.gameObject.SetActive(true);
                activeEnemies.Add(swordEnemy.gameObject);
                swordEnemy.SetParentCar(carCtrl);
                carCtrl.Initialize(posType, playerCarCenter, () => swordEnemy.OnArrivedAtPosition());
            }
            activeCars.Add(carCtrl);
        }
    }

    public void RegisterDockedCar(EnemyCarController car, CarPositionType posType)
    {
        switch (posType)
        {
            case CarPositionType.Left: _dockedLeftCar = car; break;
            case CarPositionType.Right: _dockedRightCar = car; break;
            case CarPositionType.Back: _dockedBackCar = car; break;
            case CarPositionType.BackLeft: _dockedBackLeftCar = car; break;
            case CarPositionType.BackRight: _dockedBackRightCar = car; break;
        }
        UpdateAllWalls();
    }

    public void UnregisterDockedCar(CarPositionType posType)
    {
        switch (posType)
        {
            case CarPositionType.Left:
                _dockedLeftCar = null;
                if (_dockedBackLeftCar != null && !_dockedBackLeftCar.IsLeaving)
                {
                    var car = _dockedBackLeftCar;
                    _dockedBackLeftCar = null;
                    leftOccupied = true;
                    backLeftOccupied = false;
                    car.PromoteToPosition(CarPositionType.Left);
                    _dockedLeftCar = car; // 昇格した車を正しく登録
                }
                else
                {
                    leftOccupied = false; // 昇格がなければポジション解放
                }
                break;
            case CarPositionType.Right:
                _dockedRightCar = null;
                if (_dockedBackRightCar != null && !_dockedBackRightCar.IsLeaving)
                {
                    var car = _dockedBackRightCar;
                    _dockedBackRightCar = null;
                    rightOccupied = true;
                    backRightOccupied = false;
                    car.PromoteToPosition(CarPositionType.Right);
                    _dockedRightCar = car; // 昇格した車を正しく登録
                }
                else
                {
                    rightOccupied = false; // 昇格がなければポジション解放
                }
                break;
            case CarPositionType.Back:
                _dockedBackCar = null;
                backOccupied = false;
                break;
            case CarPositionType.BackLeft:
                _dockedBackLeftCar = null;
                backLeftOccupied = false;
                break;
            case CarPositionType.BackRight:
                _dockedBackRightCar = null;
                backRightOccupied = false;
                break;
        }
        UpdateAllWalls();
    }

    public EnemyCarController GetDockedCar(CarPositionType posType)
    {
        return posType switch
        {
            CarPositionType.Left => _dockedLeftCar,
            CarPositionType.Right => _dockedRightCar,
            CarPositionType.Back => _dockedBackCar,
            CarPositionType.BackLeft => _dockedBackLeftCar,
            CarPositionType.BackRight => _dockedBackRightCar,
            _ => null,
        };
    }

    private void UpdateAllWalls()
    {
        if (playerLeftWall != null) playerLeftWall.SetActive(_dockedLeftCar == null);
        if (playerRightWall != null) playerRightWall.SetActive(_dockedRightCar == null);
        if (playerBackWall != null) playerBackWall.SetActive(_dockedBackCar == null);

        _dockedLeftCar?.UpdateWalls();
        _dockedRightCar?.UpdateWalls();
        _dockedBackCar?.UpdateWalls();
        _dockedBackLeftCar?.UpdateWalls();
        _dockedBackRightCar?.UpdateWalls();
    }

    public void FreePosition(CarPositionType posType)
    {
        switch (posType)
        {
            case CarPositionType.Left:
                if (_dockedBackLeftCar != null && !_dockedBackLeftCar.IsLeaving)
                    backLeftOccupied = false;
                else
                    leftOccupied = false;
                break;
            case CarPositionType.Right:
                if (_dockedBackRightCar != null && !_dockedBackRightCar.IsLeaving)
                    backRightOccupied = false;
                else
                    rightOccupied = false;
                break;
            case CarPositionType.Back: backOccupied = false; break;
            case CarPositionType.BackLeft: backLeftOccupied = false; break;
            case CarPositionType.BackRight: backRightOccupied = false; break;
        }
    }

#if UNITY_EDITOR
    private void OnDrawGizmos()
    {
        if (!Application.isPlaying) return;

        Vector2 maxRadii = GetCombatFieldRadius() * maxRate;
        Vector2 minRadii = maxRadii * minRate;
        
        Vector3 center = playerCarCenter != null ? playerCarCenter.position : transform.position;

        Gizmos.color = Color.yellow;
        DrawEllipseGizmo(center, maxRadii);
        Gizmos.color = Color.red;
        DrawEllipseGizmo(center, minRadii);

        // プレイヤー真上の除外ゾーンを描画
        Gizmos.color = new Color(1, 0, 0, 0.3f);
        Vector3 exCenter = center + new Vector3(0, maxRadii.y / 2f, 0);
        Gizmos.DrawCube(exCenter, new Vector3(4.5f * 2f, maxRadii.y, 0));
    }

    private void DrawEllipseGizmo(Vector3 center, Vector2 radii)
    {
        int segments = 36;
        float angleStep = 360f / segments;
        Vector3 prevPoint = center + new Vector3(radii.x, 0, 0);

        for (int i = 1; i <= segments; i++)
        {
            float angle = i * angleStep * Mathf.Deg2Rad;
            Vector3 nextPoint = center + new Vector3(Mathf.Cos(angle) * radii.x, Mathf.Sin(angle) * radii.y, 0);
            Gizmos.DrawLine(prevPoint, nextPoint);
            prevPoint = nextPoint;
        }
    }
#endif
}
