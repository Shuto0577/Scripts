using UnityEngine;
using UnityEngine.EventSystems;
using Cysharp.Threading.Tasks;
using System.Threading;


public class UINavigationHelper : MonoBehaviour
{
    public static UINavigationHelper Instance { get; private set; }


    /// <summary>
    /// ボタンアニメーション側で、意図しないSE再生を抑制すべきかを判断するためのフラグ
    /// </summary>
    public bool IsForceSelecting { get; private set; }

    public bool IsTransitioning { get; private set; }


    public void BeginTransition() => IsTransitioning = true;


    public void EndTransition() => IsTransitioning = false;


    private bool _isGuardActive = true;

    // Unity UIの仕様で空白クリック時にフォーカスが外れるとゲームパッド操作が不能になるため、常に直近の選択オブジェクトを保持しておく
    private GameObject _lastSelected;


    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }


    private void Update()
    {
        if (!_isGuardActive) return;
        if (IsForceSelecting || IsTransitioning) return;
        if (EventSystem.current == null) return;

        var current = EventSystem.current.currentSelectedGameObject;

        if (current != null)
        {
            _lastSelected = current;
        }
        else if (_lastSelected != null && _lastSelected.activeInHierarchy)
        {
            // 意図しない空白クリック等でフォーカスを失った場合、操作不能になるのを防ぐため直前のボタンへ強制的に復帰させる。また復帰時に不要なSEが鳴らないようIsForceSelectingフラグで抑制する
            IsForceSelecting = true;
            EventSystem.current.SetSelectedGameObject(_lastSelected);
            IsForceSelecting = false;
        }
    }



    public async UniTask ForceSelectAsync(GameObject button, CancellationToken token)
    {
        if (button == null || EventSystem.current == null) return;

        IsForceSelecting = true;

        // 同一ボタンへの再選択時にもOnSelectイベントを確実に発火させるため、一度nullにリセットして状態をクリアする
        EventSystem.current.SetSelectedGameObject(null);
        await UniTask.Yield(PlayerLoopTiming.Update, token);
        EventSystem.current.SetSelectedGameObject(button);

        IsForceSelecting = false;

        SetGuard(button);
    }



    public void ResetAnims(Component parent)
    {
        if (parent == null) return;

        var anims = parent.GetComponentsInChildren<IButtonAnimResettable>(true);
        foreach (var anim in anims)
        {
            anim.ResetState();
        }
    }


    public void SetGuard(GameObject button)
    {
        _lastSelected = button;
        _isGuardActive = button != null;
    }


    public void ClearGuard()
    {
        _lastSelected = null;
        _isGuardActive = false;
    }
}
