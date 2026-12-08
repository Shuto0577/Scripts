using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// プレイヤーのAnimatorへの薄いラッパー。
    /// CaringTarget側のCaringTargetVisualsと違い、プレイヤーは種別分岐がないため
    /// 抽象クラス化・継承はせず、単独クラスとしてAnimatorへそのまま委譲する。
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class PlayerVisuals : MonoBehaviour
    {
        [SerializeField] private Animator _animator;

        private void Awake()
        {
            if (_animator == null) _animator = GetComponent<Animator>();
        }

        public void SetFloat(int hash, float value) => _animator.SetFloat(hash, value);
        public void SetBool(int hash, bool value) => _animator.SetBool(hash, value);
        public bool GetBool(int hash) => _animator.GetBool(hash);
        public void SetTrigger(int hash) => _animator.SetTrigger(hash);

        public void CrossFade(int stateHash, float transitionDuration, int layer = 0)
        {
            _animator.CrossFade(stateHash, transitionDuration, layer);
        }
    }
}
