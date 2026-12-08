using UnityEngine;
using System.Collections.Generic;
using Cysharp.Threading.Tasks;
using System;
using System.Threading;
using Random = UnityEngine.Random;
using DG.Tweening;

public class EnemyCarController : MonoBehaviour, IDamageable
{
    [SerializeField] private int maxHp = 2;
    [HideInInspector] public int hp;
    public float moveSpeed = 12f;
    public CarPositionType positionType;
    public Collider2D carAreaTrigger;

    [Header("接舷設定")]
    public Vector2 dockOffset = new Vector2(4f, 4f);

    [Header("自分の車の壁（乗り移り・閉じ込め用）")]
    public GameObject myLeftWall;
    public GameObject myRightWall;
    public GameObject myFrontWall;
    public GameObject myBackWall;

    [Header("Effect")]
    public EffectDataSO hitEffect;
    public GameObject warningMarkObject;
    public EffectDataSO explosionEffect;

    [SerializeField] private TrailRenderer[] trails;

    [Header("SE")]
    public AudioClip romingSE;
    public AudioClip engineLoopSE;
    public AudioClip[] crashSEs;
    public AudioClip carSpinSE;

    private AudioSource _audioSource;

    private CC_SwordController _mySwordEnemy;
    private CC_GunController _myGunEnemy;
    private SharpController _trappedPlayer;

    private Transform _playerCenter;
    private Vector3 _targetPos;
    private Vector3 _positionOffset;
    private bool _isArrived;
    private bool _isLeaving;
    private bool _isWarning;
    private Action _onArrivedCallback;
    private CancellationTokenSource _audioCts;

    public List<Transform> passengers = new List<Transform>();

    public Vector3 TargetOffset => _positionOffset;
    public bool IsLeaving => _isLeaving;

    private void Awake()
    {
        _audioSource = GetComponent<AudioSource>();
        if (_audioSource != null)
        {
            _audioSource.playOnAwake = false;
            _audioSource.loop = true;
            _audioSource.spatialBlend = 0;
        }

        _mySwordEnemy = GetComponentInChildren<CC_SwordController>(true);
        _myGunEnemy = GetComponentInChildren<CC_GunController>(true);
    }

    public void Initialize(CarPositionType type, Transform playerCenter, Action onArrived, Vector3? customOffset = null)
    {
        positionType = type;
        _playerCenter = playerCenter;
        _onArrivedCallback = onArrived;
        passengers.Clear();

        foreach (var trail in trails)
        {
            trail.Clear();
        }

        if (_audioSource != null && engineLoopSE != null)
        {
            _audioSource.clip = engineLoopSE;
            _audioSource.volume = 0.25f;
            _audioSource.Play();
        }

        hp = maxHp;
        _isArrived = false;
        _isLeaving = false;
        _isWarning = false;
        transform.rotation = Quaternion.identity;

        if (warningMarkObject != null) warningMarkObject.SetActive(false);

        if (customOffset.HasValue)
        {
            _positionOffset = customOffset.Value;
        }
        else
        {
            _positionOffset = type switch
            {
                CarPositionType.Ranged => new Vector3(Random.Range(-4f, 4f), -7f, 0),
                CarPositionType.Left => new Vector3(-dockOffset.x, -0.5f, 0),
                CarPositionType.Right => new Vector3(dockOffset.x, -0.5f, 0),
                CarPositionType.Back => new Vector3(0, -dockOffset.y, 0),
                CarPositionType.BackLeft => new Vector3(-dockOffset.x, -dockOffset.y - 0.25f, 0),
                CarPositionType.BackRight => new Vector3(dockOffset.x, -dockOffset.y - 0.25f, 0),
                _ => Vector3.zero,
            };
        }

        CarAreaTriggerEnable(true);
        SetAllMyWallsActive(true);
        CalculateTargetPosition();

        // CC_Sword は指定位置到着まで必ず無敵（OnEnable での設定をプール再利用時も保証）
        if (_mySwordEnemy != null && _mySwordEnemy.Status != null)
        {
            _mySwordEnemy.Status.IsInvincible = true;
        }
    }

    private void OnEnable()
    {
        if (_audioSource != null)
        {
            _audioSource.Stop();
            _audioSource.volume = 0.25f;
        }
    }

    private void OnDisable()
    {
        if (_audioSource != null)
        {
            _audioSource.Stop();
            _audioSource.volume = 0.25f;
        }
        transform.DOKill();
    }

    private void ResetInherentEnemiesParent()
    {
        if (_mySwordEnemy != null)
        {
            _mySwordEnemy.transform.SetParent(this.transform);
            _mySwordEnemy.transform.localPosition = Vector3.zero;
            _mySwordEnemy.transform.localRotation = Quaternion.identity;
        }

        if (_myGunEnemy != null)
        {
            _myGunEnemy.transform.SetParent(this.transform);
            _myGunEnemy.transform.localPosition = Vector3.zero;
            _myGunEnemy.transform.localRotation = Quaternion.identity;
        }
    }

    private bool IsTrappedByLeavingCar(Transform characterRoot)
    {
        if (characterRoot.parent != null && characterRoot.parent != this.transform)
        {
            var leavingCar = characterRoot.parent.GetComponent<EnemyCarController>();
            if (leavingCar != null && leavingCar.IsLeaving) return true;
        }
        return false;
    }

    private void OnTriggerEnter2D(Collider2D col)
    {
        // Ranged(Gunner)の車には誰も乗れないようにする
        if (_isLeaving || positionType == CarPositionType.Ranged) return;

        Transform characterRoot = GetCharacterRoot(col);
        if (characterRoot != null)
        {
            if (IsTrappedByLeavingCar(characterRoot)) return;
            if (!passengers.Contains(characterRoot))
            {
                passengers.Add(characterRoot);
                characterRoot.SetParent(this.transform);
            }
        }
    }

    private void OnTriggerStay2D(Collider2D col)
    {
        // Ranged(Gunner)の車には誰も乗れないようにする
        if (_isLeaving || positionType == CarPositionType.Ranged) return;

        Transform characterRoot = GetCharacterRoot(col);
        if (characterRoot != null)
        {
            if (IsTrappedByLeavingCar(characterRoot)) return;
            if (!passengers.Contains(characterRoot))
            {
                passengers.Add(characterRoot);
            }

            if (characterRoot.parent != this.transform)
            {
                characterRoot.SetParent(this.transform);
            }
        }
    }

    private void OnTriggerExit2D(Collider2D col)
    {
        if (_isLeaving) return;

        Transform characterRoot = GetCharacterRoot(col);
        if (characterRoot != null && passengers.Contains(characterRoot))
        {
            passengers.Remove(characterRoot);
            if (characterRoot.parent == this.transform)
            {
                // CC_SwordはSetParent(null)でワールドに放り出さず、自分のparentCarに戻す
                // これにより他の車のTriggerを通過しただけで投げ出されるバグを防ぐ
                var ccSword = characterRoot.GetComponent<CC_SwordController>();
                if (ccSword != null && ccSword.parentCar != null && ccSword.parentCar.gameObject.activeInHierarchy)
                {
                    characterRoot.SetParent(ccSword.parentCar.transform);
                }
                else
                {
                    characterRoot.SetParent(null);
                }
            }
        }
    }

    private Transform GetCharacterRoot(Collider2D col)
    {
        if (col.CompareTag("Player"))
        {
            var sc = col.GetComponentInParent<SharpController>();
            if (sc != null) return sc.transform;
        }
        else if (col.CompareTag("Enemy"))
        {
            var sword = col.GetComponentInParent<CC_SwordController>();
            // 自分の車のCC_SwordはpassengerSystemで管理しない（_mySwordEnemyで直接管理するため）
            // 他の車のCC_SwordのみpassengerとしてTracking（退場時trapメカニクス用）
            if (sword != null && sword.parentCar != this) return sword.transform;
        }
        return null;
    }

    private void SetAllMyWallsActive(bool isActive)
    {
        if (myLeftWall != null) myLeftWall.SetActive(isActive);
        if (myRightWall != null) myRightWall.SetActive(isActive);
        if (myFrontWall != null) myFrontWall.SetActive(isActive);
        if (myBackWall != null) myBackWall.SetActive(isActive);
    }

    private void CalculateTargetPosition()
    {
        if (_playerCenter != null)
            _targetPos = _playerCenter.position + _positionOffset;
    }

    private void Update()
    {
        if (_isLeaving) return;

        CalculateTargetPosition();

        if (_isArrived)
        {
            if (!_isWarning)
            {
                transform.position = _targetPos;
            }
        }
        else
        {
            Vector3 currentPos = transform.position;
            Vector3 toTarget = _targetPos - currentPos;
            float distToTarget = toTarget.magnitude;

            if (distToTarget < 0.3f)
            {
                _isArrived = true;
                transform.position = _targetPos;
                if (positionType != CarPositionType.Ranged)
                    CarChaseManager.Instance.RegisterDockedCar(this, positionType);
                _onArrivedCallback?.Invoke();
            }
            else
            {
                Vector3 avoidance = Vector3.zero;
                const float avoidRadius = 4.0f;

                // 目標が非常に近い場合は回避を無効化して確実に到達させる
                bool tooCloseToAvoid = distToTarget < 1.5f;

                if (!tooCloseToAvoid)
                {
                    foreach (var otherCar in CarChaseManager.Instance.activeCars)
                    {
                        if (otherCar == null || otherCar == this || !otherCar.gameObject.activeInHierarchy) continue;

                        Vector3 diff = currentPos - otherCar.transform.position;
                        float distToOther = diff.magnitude;

                        if (distToOther < avoidRadius)
                        {
                            float repulsionWeight = 1.0f - (distToOther / avoidRadius);
                            avoidance += diff.normalized * repulsionWeight;
                        }
                    }
                }

                float avoidanceStrength = Mathf.Clamp01(distToTarget / 4f) * 3f;
                Vector3 finalDir = tooCloseToAvoid
                    ? toTarget.normalized
                    : (toTarget.normalized + avoidance * avoidanceStrength).normalized;
                transform.position += finalDir * moveSpeed * Time.deltaTime;
            }
        }
    }

    public void UpdateWalls()
    {
        if (!_isArrived || _isLeaving) return;

        SetAllMyWallsActive(true);

        bool hasLeft = CarChaseManager.Instance.GetDockedCar(CarPositionType.Left) != null;
        bool hasRight = CarChaseManager.Instance.GetDockedCar(CarPositionType.Right) != null;
        bool hasBack = CarChaseManager.Instance.GetDockedCar(CarPositionType.Back) != null;
        bool hasBackLeft = CarChaseManager.Instance.GetDockedCar(CarPositionType.BackLeft) != null;
        bool hasBackRight = CarChaseManager.Instance.GetDockedCar(CarPositionType.BackRight) != null;

        switch (positionType)
        {
            case CarPositionType.Left:
                if (myRightWall != null) myRightWall.SetActive(false);
                if (hasBackLeft && myBackWall != null) myBackWall.SetActive(false);
                break;
            case CarPositionType.Right:
                if (myLeftWall != null) myLeftWall.SetActive(false);
                if (hasBackRight && myBackWall != null) myBackWall.SetActive(false);
                break;
            case CarPositionType.Back:
                if (myFrontWall != null) myFrontWall.SetActive(false);
                if (hasBackLeft && myLeftWall != null) myLeftWall.SetActive(false);
                if (hasBackRight && myRightWall != null) myRightWall.SetActive(false);
                break;
            case CarPositionType.BackLeft:
                if (hasLeft && myFrontWall != null) myFrontWall.SetActive(false);
                if (hasBack && myRightWall != null) myRightWall.SetActive(false);
                break;
            case CarPositionType.BackRight:
                if (hasRight && myFrontWall != null) myFrontWall.SetActive(false);
                if (hasBack && myLeftWall != null) myLeftWall.SetActive(false);
                break;
        }
    }

    public void PromoteToPosition(CarPositionType newType)
    {
        positionType = newType;
        _isArrived = false;

        SetAllMyWallsActive(true);

        _positionOffset = positionType switch
        {
            CarPositionType.Ranged => new Vector3(Random.Range(-4f, 4f), -7f, 0),
            CarPositionType.Left => new Vector3(-dockOffset.x, -0.5f, 0),
            CarPositionType.Right => new Vector3(dockOffset.x, -0.5f, 0),
            CarPositionType.Back => new Vector3(0, -dockOffset.y, 0),
            CarPositionType.BackLeft => new Vector3(-dockOffset.x, -dockOffset.y - 0.5f, 0),
            CarPositionType.BackRight => new Vector3(dockOffset.x, -dockOffset.y - 0.5f, 0),
            _ => Vector3.zero,
        };
    }

    public void TakeDamage(int damage) => TakeDamageFromReflect();

    public void TakeDamageFromReflect()
    {
        hp--;
        if (hitEffect != null) EffectManager.Instance.PlayEffect(hitEffect, transform.position);
        if (hp <= 0 && !_isLeaving) LeaveRoutine(false).Forget();
    }

    public void TriggerSpinOut()
    {
        if (!_isLeaving) LeaveRoutine(true).Forget();
    }

    public void TriggerLeave(bool isSpin = false)
    {
        if (!_isLeaving) LeaveRoutine(isSpin).Forget();
    }

    // 主を失った車は、フェーズ全滅後に CarChaseManager から TriggerLeave で退場命令が来る
    public void LeaveWithoutOwner() { }

    private void PlayRandomPitchedSE(AudioClip clip)
    {
        if (clip == null) return;

        GameObject tempAudioObj = new GameObject("TempAudio_" + clip.name);
        tempAudioObj.transform.position = transform.position;

        AudioSource source = tempAudioObj.AddComponent<AudioSource>();
        source.clip = clip;
        source.pitch = Random.Range(0.8f, 1.2f);
        source.volume = 1.0f;
        source.spatialBlend = 0f;
        source.Play();

        Destroy(tempAudioObj, clip.length + 0.1f);
    }

    private async UniTaskVoid PlayFadingSpinSE(AudioClip clip, float duration)
    {
        if (clip == null) return;

        GameObject tempAudioObj = new GameObject("TempSpinAudio");
        tempAudioObj.transform.position = transform.position;

        AudioSource source = tempAudioObj.AddComponent<AudioSource>();
        source.clip = clip;
        source.volume = 1.0f;
        source.pitch = Random.Range(0.8f, 1.2f);
        source.spatialBlend = 0f;
        source.Play();

        var token = tempAudioObj.GetCancellationTokenOnDestroy();
        try
        {
            float elapsed = 0f;
            while (elapsed < duration)
            {
                if (source == null) break;
                elapsed += Time.deltaTime;
                source.volume = Mathf.Lerp(1.0f, 0f, elapsed / duration);
                await UniTask.Yield(token);
            }
        }
        catch (OperationCanceledException) { }
        finally
        {
            if (tempAudioObj != null) Destroy(tempAudioObj);
        }
    }

    // 車の配置から、落下する方向（斜め）とスピン＆揺れの方向を計算する
    private Vector3 GetDropDirection(out float swaySign)
    {
        swaySign = 1f;
        if (positionType == CarPositionType.Left || positionType == CarPositionType.BackLeft)
        {
            swaySign = 1f;
            return new Vector3(-0.6f, -1f, 0).normalized;
        }
        else if (positionType == CarPositionType.Right || positionType == CarPositionType.BackRight)
        {
            swaySign = -1f;
            return new Vector3(0.6f, -1f, 0).normalized;
        }
        return Vector3.down;
    }

    private async UniTaskVoid LeaveRoutineWithoutSpin()
    {
        if (romingSE != null) PlayRandomPitchedSE(romingSE);
        if (positionType != CarPositionType.Ranged) CarChaseManager.Instance.UnregisterDockedCar(positionType);
        SetAllMyWallsActive(true);

        var token = this.GetCancellationTokenOnDestroy();
        try
        {
            _isLeaving = true;
            Vector3 dropDir = GetDropDirection(out _);
            _ = transform.DOBlendableMoveBy(dropDir * 20f, 1.5f).SetEase(Ease.Linear).SetLink(gameObject);
            await UniTask.Delay(TimeSpan.FromSeconds(1.5f), cancellationToken: token);

            ResetInherentEnemiesParent();
            ObjectPoolManager.Instance.Release(gameObject, 0f);
        }
        catch (OperationCanceledException) { }
    }

    private async UniTaskVoid LeaveRoutine(bool isSpin)
    {
        var token = this.GetCancellationTokenOnDestroy();

        if (positionType == CarPositionType.Ranged && _myGunEnemy != null)
            _myGunEnemy.gameObject.SetActive(false);

        if (crashSEs != null && crashSEs.Length > 0)
            PlayRandomPitchedSE(crashSEs[Random.Range(0, crashSEs.Length)]);

        if (positionType == CarPositionType.Ranged)
        {
            try
            {
                _isLeaving = true;

                // 爆発1回目
                var effObj1 = EffectManager.Instance.PlayEffect(explosionEffect, transform.position + new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(-1.5f, 1.5f), 0), 3f);
                if (effObj1 != null) effObj1.transform.SetParent(this.transform);

                // 後退開始
                _ = transform.DOBlendableMoveBy(Vector3.down * 30f, 2.0f).SetEase(Ease.Linear).SetLink(gameObject);

                await UniTask.Delay(TimeSpan.FromSeconds(0.3f), cancellationToken: token);

                // 爆発2回目
                var effObj2 = EffectManager.Instance.PlayEffect(explosionEffect, transform.position + new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(-1.5f, 1.5f), 0), 3f);
                if (effObj2 != null) effObj2.transform.SetParent(this.transform);

                await UniTask.Delay(TimeSpan.FromSeconds(0.4f), cancellationToken: token);

                // 爆発3回目
                var effObj3 = EffectManager.Instance.PlayEffect(explosionEffect, transform.position + new Vector3(Random.Range(-1.5f, 1.5f), Random.Range(-1.5f, 1.5f), 0), 3.5f);
                if (effObj3 != null) effObj3.transform.SetParent(this.transform);

                // 画面外に出るまで待機
                float timeout = 0f;
                while (timeout < 5f) // 最大5秒で強制消去（無限ループ防止）
                {
                    timeout += Time.deltaTime;
                    if (Camera.main != null)
                    {
                        Vector3 viewPos = Camera.main.WorldToViewportPoint(transform.position);
                        if (viewPos.y < -0.2f || viewPos.x < -0.2f || viewPos.x > 1.2f || viewPos.y > 1.2f)
                        {
                            break; // 画面外に出た
                        }
                    }
                    await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken: token);
                }

                // 爆発エフェクトを切り離して再利用時の残留を防ぐ
                if (effObj1 != null) effObj1.transform.SetParent(null, true);
                if (effObj2 != null) effObj2.transform.SetParent(null, true);
                if (effObj3 != null) effObj3.transform.SetParent(null, true);

                ResetInherentEnemiesParent();
                ObjectPoolManager.Instance.Release(gameObject, 0f);
            }
            catch (OperationCanceledException) { }
            return;
        }

        try
        {
            _isWarning = true;
            if (warningMarkObject != null) warningMarkObject.SetActive(true);

            float warnElapsed = 0f;
            const float warnDuration = 1.5f;
            while (warnElapsed < warnDuration && !token.IsCancellationRequested)
            {
                warnElapsed += Time.deltaTime;
                CalculateTargetPosition();
                float shakeX = Mathf.Sin(warnElapsed * 50f) * 0.15f;
                transform.position = _targetPos + new Vector3(shakeX, 0, 0);
                await UniTask.Yield(token);
            }
            _isWarning = false;

            if (carSpinSE != null) PlayFadingSpinSE(carSpinSE, 1f).Forget();
            if (warningMarkObject != null) warningMarkObject.SetActive(false);
            _isLeaving = true;

            CarChaseManager.Instance.UnregisterDockedCar(positionType);
            SetAllMyWallsActive(true);
            if (carAreaTrigger != null) carAreaTrigger.enabled = false;

            // 自車のCC_SwordがChase/Attackなど戦闘中なら、退場前に強制停止させる
            // （退場中の車に乗ったまま攻撃し続けるバグを防ぐ）
            if (_mySwordEnemy != null && _mySwordEnemy.gameObject.activeInHierarchy)
            {
                var state = _mySwordEnemy.CurrentState;
                bool isActivelyFighting = state is SwordChaseState || state is SwordAttackState;
                // 既に死亡処理中（KnockbackState/DeadState）の場合は GetTrappedAndFall を呼ばない
                // CC_Sword死亡後に車がLeaveRoutineに入った際にTrappedStateへ誤遷移するバグを防ぐ
                bool isAlreadyDying = state is CC_SwordKnockbackState || state is CC_SwordDeadState;
                if (isActivelyFighting && !isAlreadyDying)
                {
                    _mySwordEnemy.GetTrappedAndFall();
                }
            }

            bool isPlayerTrapped = TrapPassengers();

            Vector3 dropDir = GetDropDirection(out float swaySign);

            if (isSpin)
            {
                _ = transform.DORotate(new Vector3(0, 0, 720f * swaySign), 1.5f, RotateMode.FastBeyond360)
                         .SetEase(Ease.Linear).SetRelative(true).SetLink(gameObject);
                _ = transform.DOBlendableMoveBy(new Vector3(swaySign * 1.5f, 0, 0), 0.25f)
                         .SetEase(Ease.InOutSine).SetLoops(6, LoopType.Yoyo).SetLink(gameObject);
            }
            _ = transform.DOBlendableMoveBy(dropDir * 20f, 1.5f).SetEase(isSpin ? Ease.InQuad : Ease.Linear).SetLink(gameObject);

            await UniTask.Delay(TimeSpan.FromSeconds(1.5f), cancellationToken: token);

            if (isPlayerTrapped)
            {
                Debug.LogError("★ プレイヤーが退場する車に連れ去られた！ Game Over！");
                if (_trappedPlayer != null)
                {
                    // PlayerInput等のコンポーネントを生かすため、オブジェクト自体の無効化は避け、親子関係を解除する
                    _trappedPlayer.transform.SetParent(null);

                    foreach (var r in _trappedPlayer.GetComponentsInChildren<Renderer>())
                    {
                        r.enabled = false;
                    }

                    if (_trappedPlayer.Status != null)
                    {
                        _trappedPlayer.Status.SetInvincible(false);
                        _trappedPlayer.Status.TakeDamage(99999);
                    }
                    if (BattleManager.Instance != null) BattleManager.Instance.OnPlayerDied();
                }
            }

            ResetInherentEnemiesParent();
            ObjectPoolManager.Instance.Release(gameObject, 0f);
        }
        catch (OperationCanceledException) { }
    }

    private void CarAreaTriggerEnable(bool enable)
    {
        carAreaTrigger.enabled = enable;
    }

    private bool TrapPassengers()
    {
        bool playerTrapped = false;

        foreach (var t in passengers.ToArray())
        {
            if (t == null) continue;

            if (t.GetComponent<SharpController>() != null)
            {
                var sc = t.GetComponent<SharpController>();
                sc.SetInputEnabled(false);

                if (sc.Status != null) sc.Status.SetInvincible(true);

                _trappedPlayer = sc;
                playerTrapped = true;

                t.SetParent(this.transform);
            }
            else
            {
                var ccSword = t.GetComponent<CC_SwordController>();
                if (ccSword != null && ccSword.parentCar != this)
                {
                    ccSword.GetTrappedAndFall();
                    if (ccSword.parentCar != null && !ccSword.parentCar.IsLeaving)
                    {
                        ccSword.parentCar.LeaveWithoutOwner();
                    }

                    t.SetParent(this.transform);
                }
            }
        }
        return playerTrapped;
    }
}
