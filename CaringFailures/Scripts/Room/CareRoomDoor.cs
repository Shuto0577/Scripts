using UnityEngine;
using UnityEngine.Assertions;
using CaringFailures;

/// <summary>
/// CareRoomを隔てる自動ドア。
/// 世話フェーズ開始（照明スイッチON）までは反応せず、開始後はPlayerタグのオブジェクトが
/// トリガー内にいる間だけ開き、出ると閉じる。
///
/// 動かないトリガー用オブジェクト（CareRoom シーンの Trigger (1)）に付けること。
/// 羽（Wing）に付けると、トリガーが羽と一緒にスライドするため、開いた瞬間にプレイヤーが
/// 範囲外になって閉じる・閉じると範囲に戻って開く、を繰り返し、開閉の判定が崩れる。
/// </summary>
public class CareRoomDoor : MonoBehaviour
{
    private const string WingClipName = "door_02_wing";
    private const string PlayerTag = "Player";

    public Animation Wing;

    [Tooltip("シーン内のStageSessionへの参照。世話フェーズ開始まではドアが反応しない。")]
    [SerializeField] private StageSession _stageSession;

    [Tooltip("ドアが開く・閉じるときの音")]
    [SerializeField] private SoundCue _moveSound;

    private AnimationState _wingState;

    // プレイヤーが複数のColliderを持つ場合でもEnter/Exitの対応が崩れないよう数で管理する
    private int _playerColliderCount;
    private bool _isOpen;

    /// <summary>ジャンプスケア演出中など、プレイヤーが近づいても開けてはいけない状態か。</summary>
    private bool _isLocked;

    private void Awake()
    {
        Assert.IsNotNull(Wing, $"[CareRoomDoor] {name}: Wing が未設定です。");

        // 部屋はプレハブ（RoomRoot）でタイトル画面とも共有するため、シーンの StageSession を参照できないことがある。
        // 世話をしないシーン（タイトル）では、閉じたまま開かないドアとして振る舞う
        if (_stageSession == null) _stageSession = FindAnyObjectByType<StageSession>();
        if (_stageSession == null)
            Debug.Log($"[CareRoomDoor] {name}: 世話をしないシーンのため、このドアは開かない。", this);

        _wingState = Wing[WingClipName];
        Assert.IsNotNull(_wingState, $"[CareRoomDoor] {name}: クリップ '{WingClipName}' が Animation に登録されていません。");

        // 開始時は必ず閉じた状態にする（Play Automatically による自動再生を止める）
        Wing.playAutomatically = false;
        Wing.Stop();
        _wingState.enabled = true;
        _wingState.weight = 1f;
        _wingState.time = 0f;
        Wing.Sample();
        _wingState.enabled = false;
    }

    private void OnEnable()
    {
        if (_stageSession != null) _stageSession.OnCaringStarted += HandleCaringStarted;
    }

    private void OnDisable()
    {
        if (_stageSession != null) _stageSession.OnCaringStarted -= HandleCaringStarted;
    }

    private void OnTriggerEnter(Collider c)
    {
        if (!c.CompareTag(PlayerTag)) return;

        _playerColliderCount++;
        RefreshDoor();
    }

    private void OnTriggerExit(Collider c)
    {
        if (!c.CompareTag(PlayerTag)) return;

        _playerColliderCount = Mathf.Max(0, _playerColliderCount - 1);
        RefreshDoor();
    }

    // 開始前からトリガー内に立っていた場合にも開くようにする
    private void HandleCaringStarted() => RefreshDoor();

    /// <summary>
    /// ドアを開かないようにする／元に戻す。
    /// 施錠時に開いていれば閉じる。解錠時は、その時点でプレイヤーが近くにいれば開く。
    /// トリガー内の人数は施錠中も数え続けるので、解錠した瞬間の状態に正しく合わせられる。
    /// </summary>
    public void SetLocked(bool isLocked)
    {
        _isLocked = isLocked;
        RefreshDoor();
    }

    private void RefreshDoor()
    {
        bool shouldOpen = !_isLocked && _stageSession != null && _stageSession.IsCaringActive && _playerColliderCount > 0;
        if (shouldOpen == _isOpen) return;

        _isOpen = shouldOpen;
        PlayWing(shouldOpen);
    }

    private void PlayWing(bool open)
    {
        // 開閉途中で反転しても跳ばないよう、現在位置から再生方向だけを切り替える
        // クリップ先頭（x=-2）を閉、終端（x=-0.604）を開として扱う。先頭はシーンに置かれた羽の位置と同じ
        float currentTime = Wing.IsPlaying(WingClipName)
            ? Mathf.Clamp(_wingState.time, 0f, _wingState.length)
            : (open ? 0f : _wingState.length);

        _wingState.speed = open ? 1f : -1f;
        Wing.Play(WingClipName);
        _wingState.time = currentTime;

        WorldSoundPlayer.Play(_moveSound, Wing.transform.position, this);
    }
}
