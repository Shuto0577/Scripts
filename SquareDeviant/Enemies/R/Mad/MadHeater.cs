using UnityEngine;
using Cysharp.Threading.Tasks;

namespace SquareWar
{
    [RequireComponent(typeof(DestructibleObject))]
    public class MadHeater : MonoBehaviour
    {
        public static float GlobalTemperature = 0f;
        public static float MaxGlobalTemperature = 100f;

        private bool _isActive = true;
        private DestructibleObject _destructible;

        private void Awake()
        {
            _destructible = GetComponent<DestructibleObject>();
        }

        private void OnEnable()
        {
            if (_destructible != null)
            {
                _destructible.OnDestroyed += HandleDestroyed;
            }
        }

        private void OnDisable()
        {
            if (_destructible != null)
            {
                _destructible.OnDestroyed -= HandleDestroyed;
            }
            _isActive = false;
        }

        public void Initialize(float initialMaxTempIncrease)
        {
            _isActive = true;
            MaxGlobalTemperature += initialMaxTempIncrease;
            HeatingRoutine().Forget();
            SpawnAnimationRoutine().Forget();
        }

        private async UniTaskVoid SpawnAnimationRoutine()
        {
            float duration = 0.1f;
            Vector3 targetPos = transform.position;
            Vector3 startPos = targetPos + Vector3.up * 1.25f;
            transform.position = startPos;

            var srs = GetComponentsInChildren<SpriteRenderer>();
            var initialColors = new Color[srs.Length];
            for (int i = 0; i < srs.Length; i++)
            {
                initialColors[i] = srs[i].color;
                Color c = initialColors[i];
                c.a = 0f;
                srs[i].color = c;
            }

            float elapsed = 0f;
            while (elapsed < duration && _isActive)
            {
                elapsed += Time.deltaTime;
                float t = elapsed / duration;
                float easedT = 1f - (1f - t) * (1f - t); // easeOutQuad
                
                transform.position = Vector3.Lerp(startPos, targetPos, easedT);
                
                for (int i = 0; i < srs.Length; i++)
                {
                    if (srs[i] != null)
                    {
                        Color c = initialColors[i];
                        c.a = Mathf.Lerp(0f, initialColors[i].a, t);
                        srs[i].color = c;
                    }
                }

                await UniTask.Yield(this.GetCancellationTokenOnDestroy());
            }

            transform.position = targetPos;
            for (int i = 0; i < srs.Length; i++)
            {
                if (srs[i] != null)
                {
                    srs[i].color = initialColors[i];
                }
            }
        }

        private async UniTaskVoid HeatingRoutine()
        {
            var token = this.GetCancellationTokenOnDestroy();
            while (_isActive)
            {
                if (GlobalTemperature < MaxGlobalTemperature)
                {
                    GlobalTemperature += Time.deltaTime * 2f;
                    if (GlobalTemperature > MaxGlobalTemperature) GlobalTemperature = MaxGlobalTemperature;
                }
                await UniTask.Yield(token);
            }
        }

        private void HandleDestroyed()
        {
            _isActive = false;

            MaxGlobalTemperature -= 20f;
            if (MaxGlobalTemperature < 0) MaxGlobalTemperature = 0;

        }
    }
}
