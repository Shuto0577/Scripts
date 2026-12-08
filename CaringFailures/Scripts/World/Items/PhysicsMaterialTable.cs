using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 材質ごとの跳ね返り・摩擦と、重さによる跳ね返りの減り方をまとめた表。
    /// 物の物理素材（PhysicsMaterial）はこの表と「材質・重さ」から実行時に作る。
    ///
    /// ItemPhysicsSetup はシーン・プレハブに多数あるため、1つずつ参照を入れさせず
    /// Resources から1つだけ読み込む。ファイルは Assets/Resources/PhysicsMaterialTable.asset。
    ///
    /// 【跳ね返りの合成を Maximum にする理由】
    /// 床や壁のコライダーには素材が無く（Unity 既定＝跳ね返り0・合成 Average）、Average だと
    /// こちらの跳ね返りが半分になる。また Quick Destruction は素材の無い破片に「跳ね返り0・合成 Minimum」を付け、
    /// Minimum は Average より優先されるため、触れた物の跳ね返りを0にしてしまう。
    /// Maximum はどちらよりも優先されるので、相手に関係なくこの物の材質どおりに跳ねる。
    /// </summary>
    [CreateAssetMenu(fileName = "PhysicsMaterialTable", menuName = "Caring Failures/Physics Material Table")]
    public class PhysicsMaterialTable : ScriptableObject
    {
        private const string ResourcePath = "PhysicsMaterialTable";

        /// <summary>
        /// 跳ね返りがほぼ同じ物同士で素材を共有するための刻み（0.01刻みで丸める）。
        /// 粗くするとサンドバッグのような重い布の物が0に丸まり、まったく跳ねなくなる。
        /// </summary>
        private const int BounceSteps = 100;

        [Serializable]
        private struct Entry
        {
            public PhysicalMaterialKind Kind;

            [Tooltip("跳ね返り（0＝跳ねない、1＝落とした高さまで戻る）。軽い物での値。重い物は下の設定で減る")]
            [Range(0f, 1f)] public float Bounciness;

            [Tooltip("摩擦（0＝氷のように滑る、1＝ほぼ滑らない）")]
            [Range(0f, 1f)] public float Friction;
        }

        [Tooltip("材質ごとの値。無い材質は Plastic の値を使う")]
        [SerializeField] private Entry[] _entries;

        [Tooltip("この重さ（kg）で跳ね返りが半分になる。重い物ほど跳ねにくくするための値。" +
                 "跳ね返り = 材質の値 ÷ (1 + 重さ ÷ この値)")]
        [SerializeField, Min(0.01f)] private float _bounceHalvingMass = 10f;

        private readonly Dictionary<(PhysicalMaterialKind, int), PhysicsMaterial> _cache = new();

        private static PhysicsMaterialTable _instance;
        private static bool _loadAttempted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
            _loadAttempted = false;
        }

        /// <summary>読み込めなかった場合は null（エラーは1度だけ出す）。</summary>
        public static PhysicsMaterialTable Instance
        {
            get
            {
                if (_loadAttempted) return _instance;

                _loadAttempted = true;
                _instance = Resources.Load<PhysicsMaterialTable>(ResourcePath);
                if (_instance == null)
                    Debug.LogError($"[物理] Resources/{ResourcePath}.asset が見つからない。物が跳ねず、材質ごとの摩擦も効かない。");
                return _instance;
            }
        }

        /// <summary>
        /// 材質と重さに合った物理素材を返す。同じ値になる物同士では同じ素材を共有する。
        /// </summary>
        public PhysicsMaterial GetMaterial(PhysicalMaterialKind kind, float massKg)
        {
            Entry entry = FindEntry(kind);
            float bounciness = entry.Bounciness / (1f + Mathf.Max(0f, massKg) / _bounceHalvingMass);
            int bounceStep = Mathf.RoundToInt(bounciness * BounceSteps);

            var key = (kind, bounceStep);
            if (_cache.TryGetValue(key, out var cached) && cached != null) return cached;

            var material = new PhysicsMaterial($"{kind}_Bounce{(float)bounceStep / BounceSteps:0.00}")
            {
                bounciness = (float)bounceStep / BounceSteps,
                bounceCombine = PhysicsMaterialCombine.Maximum,
                dynamicFriction = entry.Friction,
                staticFriction = entry.Friction,
                frictionCombine = PhysicsMaterialCombine.Average,
                hideFlags = HideFlags.DontSave,
            };
            _cache[key] = material;
            return material;
        }

        private Entry FindEntry(PhysicalMaterialKind kind)
        {
            Entry? fallback = null;
            foreach (var entry in _entries)
            {
                if (entry.Kind == kind) return entry;
                if (entry.Kind == PhysicalMaterialKind.Plastic) fallback = entry;
            }

            Debug.LogError($"[物理] PhysicsMaterialTable に {kind} の値が無い。Plastic の値で代用する。", this);
            return fallback ?? new Entry { Kind = kind, Bounciness = 0.3f, Friction = 0.4f };
        }
    }
}
