using UnityEngine;
using Cysharp.Threading.Tasks;
using System.Threading;
using System;

public class ParryMarker : MonoBehaviour
{
    [SerializeField] private SpriteRenderer _outerRing;
    [SerializeField] private SpriteRenderer _innerRing;
    
    private bool _isCompleted = false;
    private bool _inputProcessed = false;
    private Action<bool> _onResult;
    private float _duration;
    private float _timer;
    private Vector3 _startScale;
    private Vector3 _endScale;

    public void Initialize(float duration, float targetScale, Action<bool> onResult)
    {
        _duration = duration;
        _onResult = onResult;
        
        _endScale = new Vector3(targetScale, targetScale, 1f);
        
        _startScale = new Vector3(targetScale * 3.0f, targetScale * 3.0f, 1f);
        
        if (_innerRing != null) 
        {
            _innerRing.transform.localScale = _endScale;
        }

        if (_outerRing != null) 
        {
            _outerRing.transform.localScale = _startScale;
        }
        
        _timer = 0f;
        _inputProcessed = false;
        _isCompleted = false;
    }

    void Update()
    {
        if (_isCompleted) return;

        _timer += Time.deltaTime;

        if (_outerRing != null)
        {
            float t = Mathf.Clamp01(_timer / _duration);
            _outerRing.transform.localScale = Vector3.Lerp(_startScale, _endScale, t);
        }

        if (!_inputProcessed)
        {
            bool inWindow = Mathf.Abs(_timer - _duration) < 0.15f;
            
            if (inWindow)
            {
                if (Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Z))
                {
                    _inputProcessed = true;
                    Debug.Log($"Parry Hit! Diff: {_timer - _duration}");
                    bool success = true; 
                    
                    if (_outerRing != null) _outerRing.color = Color.clear;
                    if (_innerRing != null) _innerRing.color = Color.clear;
                    
                    _onResult?.Invoke(success);
                    _isCompleted = true;
                    Destroy(gameObject, 0.1f); 
                    return;
                }
            }
            
            if (_timer > _duration + 0.15f)
            {
                _inputProcessed = true;
                Debug.Log("Parry Miss (Time Over)");
                _onResult?.Invoke(false);
                _isCompleted = true;
                
                 Destroy(gameObject, 0.1f);
            }
        }
    }
}
