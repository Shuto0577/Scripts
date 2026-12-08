using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// 1回だけ出して終わるエフェクト（ヒット・サプリを飲んだときなど）の入口。
    /// 出したいエフェクトのプレハブ（ParticleSystem）を渡すだけで、位置に出す・物に付けて出すのどちらにも使える。
    ///
    /// 出す側の物にエフェクトを子として持たせず、使い回し用の複製をその場へ置いて再生する。
    /// エフェクトの種類（攻撃の種類・サプリの種類など）が増えても、プレイヤーや化け物に子を足していかずに済むようにするため。
    /// また、出した物がすぐ消えても（壊れる・拾われる）エフェクトが途中で消えない（WorldSoundPlayer と同じ考え方）。
    ///
    /// 押している間だけ出し続けるエフェクト（掃除など）はここではなく、物に子として付けた ItemUsingParticles を使う。
    /// ポーズ・ゲームオーバーの停止（Time.timeScale = 0）では、ParticleSystem の通常の時間で動くので一緒に止まる。
    /// </summary>
    public static class WorldEffectPlayer
    {
        /// <summary>
        /// 同じエフェクトを同時に出せる数の上限。ヒットが連続した程度なら足りる数。
        /// 連鎖的に呼ばれた場合に複製が際限なく増えるのを防ぐ。
        /// </summary>
        private const int MaxInstancesPerPrefab = 8;

        private static readonly Dictionary<ParticleSystem, List<ParticleSystem>> _pools =
            new Dictionary<ParticleSystem, List<ParticleSystem>>();
        private static readonly HashSet<string> _warned = new HashSet<string>();
        private static Transform _root;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _pools.Clear();
            _warned.Clear();
            _root = null;
        }

        /// <summary>指定した位置に出す。出した後は動かない（ヒットした場所に残る火花など）。</summary>
        /// <param name="prefab">出すエフェクト。null なら初回だけ警告して出さない</param>
        /// <param name="rotation">エフェクトの +Z（ParticleSystem が粒を出す向き）をどこへ向けるか</param>
        /// <param name="owner">どこから出したか。未設定・上限超えの警告に使う</param>
        /// <returns>
        /// 再生した複製。早めに止めたいとき用。再生が終わると別の呼び出しに使い回されるので、終わった後は触らないこと。
        /// 出さなかったら null。
        /// </returns>
        public static ParticleSystem Play(ParticleSystem prefab, Vector3 position, Quaternion rotation, Object owner)
        {
            ParticleSystem instance = Acquire(prefab, owner);
            if (instance == null) return null;

            instance.transform.SetParent(GetRoot(), false);
            instance.transform.SetPositionAndRotation(position, rotation);
            Restart(instance);
            return instance;
        }

        /// <summary>
        /// 物に付けて出す。付けた物と一緒に動く（プレイヤーの周りに出るサプリの効果など）。
        /// 位置・向きのずれはエフェクトのプレハブ側（子の配置）で作る。
        /// </summary>
        /// <param name="parent">付ける先。これが消えるとエフェクトも一緒に消える</param>
        /// <returns><see cref="Play"/> と同じ</returns>
        public static ParticleSystem PlayAttached(ParticleSystem prefab, Transform parent, Object owner)
        {
            ParticleSystem instance = Acquire(prefab, owner);
            if (instance == null) return null;

            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.identity;
            Restart(instance);
            return instance;
        }

        private static void Restart(ParticleSystem instance)
        {
            // 使い回しなので、前回の粒が残っていたら消してから出す
            instance.Clear(true);
            instance.Play(true);
        }

        private static ParticleSystem Acquire(ParticleSystem prefab, Object owner)
        {
            if (prefab == null)
            {
                WarnOnce(owner, "エフェクトが未設定のため出さない。エフェクトができたらインスペクタで割り当てること。");
                return null;
            }

            // 1回で終わる前提なので、ループするエフェクトは止まらず使い回せなくなる
            if (prefab.main.loop)
                WarnOnce(owner, $"「{prefab.name}」が Looping のため出し続けて止まらない。1回で終わるエフェクトは Looping をオフにすること。");

            if (!_pools.TryGetValue(prefab, out var pool))
            {
                pool = new List<ParticleSystem>();
                _pools.Add(prefab, pool);
            }

            for (int i = pool.Count - 1; i >= 0; i--)
            {
                // 物に付けて出した複製は、付けた先が消えると一緒に消えるので捨てる
                if (pool[i] == null)
                {
                    pool.RemoveAt(i);
                    continue;
                }
                if (!pool[i].IsAlive(true)) return pool[i];
            }

            if (pool.Count >= MaxInstancesPerPrefab)
            {
                WarnOnce(owner, $"「{prefab.name}」を同時に出せる数（{MaxInstancesPerPrefab}）を超えたため、一部を出さなかった。");
                return null;
            }

            var instance = Object.Instantiate(prefab, GetRoot());
            instance.name = prefab.name;
            pool.Add(instance);
            return instance;
        }

        private static Transform GetRoot()
        {
            if (_root == null)
            {
                var rootObject = new GameObject("WorldEffectPlayer");
                Object.DontDestroyOnLoad(rootObject);
                _root = rootObject.transform;
            }
            return _root;
        }

        private static void WarnOnce(Object owner, string what)
        {
            string ownerName = owner != null ? $"{owner.GetType().Name}（{owner.name}）" : "不明";
            string message = $"[エフェクト] {ownerName}：{what}";
            if (_warned.Add(message)) Debug.LogWarning(message, owner);
        }
    }
}
