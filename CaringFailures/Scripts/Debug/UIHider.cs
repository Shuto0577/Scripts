using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// 撮影用：登録したUIをキーで隠す・戻す。
///
/// 最初はSetActive のみで隠していたが、UI 側のスクリプトが SetActive(true) で出し直したときに表示されてしまう。
/// そのため GameObject はそのままにして、配下の Canvas の描画だけを止める。
/// 隠している間は毎フレーム確かめ、後から出てきた Canvas も止める。
/// </summary>
public class UIHider : MonoBehaviour
{
    [Tooltip("表示を切り替えるキー")]
    [SerializeField] private Key _toggleKey = Key.F11;

    [Header("隠すUI（Canvas か、Canvas を子に持つオブジェクト）")]
    [SerializeField] private GameObject[] _uis;

    private bool _isHidden;

    /// <summary>こちらが止めた Canvas。戻すときはこれだけを元に戻し、元から止まっていた物は触らない</summary>
    private readonly HashSet<Canvas> _hiddenCanvases = new HashSet<Canvas>();

    private readonly List<Canvas> _canvasBuffer = new List<Canvas>();

    private void Update()
    {
        if (!Keyboard.current[_toggleKey].wasPressedThisFrame) return;

        _isHidden = !_isHidden;
        if (!_isHidden) ShowAll();
    }

    // UI 側が Update で出し直した後に止めるため LateUpdate で行う
    private void LateUpdate()
    {
        if (_isHidden) HideAll();
    }

    private void HideAll()
    {
        foreach (var ui in _uis)
        {
            if (ui == null) continue;

            ui.GetComponentsInChildren(true, _canvasBuffer);
            foreach (var canvas in _canvasBuffer)
            {
                if (!canvas.enabled) continue;

                canvas.enabled = false;
                _hiddenCanvases.Add(canvas);
            }
        }
    }

    private void ShowAll()
    {
        foreach (var canvas in _hiddenCanvases)
        {
            if (canvas != null) canvas.enabled = true;
        }
        _hiddenCanvases.Clear();
    }

    private void OnDisable() => ShowAll();
}
