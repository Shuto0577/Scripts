using System.Linq;
using System.Reflection;
using CreativeAI.Gameplay;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CreativeAI.Tests.EditMode
{
    /// <summary>
    /// チュートリアルボスのクリップに置いたアニメーションイベントの関数が、ボスのルートの部品に全部あるかの確認。
    /// </summary>
    public sealed class TutorialBossAnimationEventRelayTests
    {
        private const string PrefabPath =
            "Assets/_Project/Features/Enemy/Prefabs/TutorialBoss.prefab";

        [Test]
        public void EveryAnimationEvent_HasAReceiverOnTheBossRoot()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
            var animator = prefab.GetComponent<Animator>();
            Assert.IsNotNull(animator, "ルートに Animator がありません");
            Assert.IsNotNull(
                animator.runtimeAnimatorController,
                "Animator に Controller がありません"
            );

            var receivers = prefab.GetComponents<MonoBehaviour>();
            var missing = animator
                .runtimeAnimatorController.animationClips.SelectMany(
                    AnimationUtility.GetAnimationEvents
                )
                .Select(e => e.functionName)
                .Distinct()
                .Where(name =>
                    !receivers.Any(r =>
                        r.GetType()
                            .GetMethods(
                                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic
                            )
                            .Any(m => m.Name == name)
                    )
                )
                .ToList();

            CollectionAssert.IsEmpty(missing, "受け取る部品が無いアニメーションイベント");
        }
    }
}
