using System.Text;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CaringFailures.EditorTools
{
    /// <summary>
    /// ライトをシーン階層上のパスで表し、パスからライトを探し直す。
    ///
    /// 同じ名前の兄弟がいる場合だけ「名前#番号」と書く。常に兄弟番号で書くと、
    /// 階層の並べ替えだけでプリセットが全部外れてしまうため。
    /// </summary>
    public static class LightHierarchyPath
    {
        private const char Separator = '/';
        private const char DuplicateMarker = '#';

        public static string Build(Transform transform)
        {
            var builder = new StringBuilder();
            for (Transform current = transform; current != null; current = current.parent)
            {
                string segment = BuildSegment(current);
                builder.Insert(0, builder.Length == 0 ? segment : segment + Separator);
            }
            return builder.ToString();
        }

        /// <summary>読み込み中のシーンからパスに一致する Light を探す。見つからなければ null。</summary>
        public static Light Resolve(string path)
        {
            string[] segments = path.Split(Separator);

            for (int sceneIndex = 0; sceneIndex < SceneManager.sceneCount; sceneIndex++)
            {
                Scene scene = SceneManager.GetSceneAt(sceneIndex);
                if (!scene.isLoaded) continue;

                foreach (GameObject root in scene.GetRootGameObjects())
                {
                    if (BuildSegment(root.transform) != segments[0]) continue;

                    Transform found = FindDescendant(root.transform, segments, 1);
                    if (found != null && found.TryGetComponent(out Light light)) return light;
                }
            }

            return null;
        }

        private static Transform FindDescendant(Transform parent, string[] segments, int depth)
        {
            if (depth == segments.Length) return parent;

            foreach (Transform child in parent)
            {
                if (BuildSegment(child) != segments[depth]) continue;
                return FindDescendant(child, segments, depth + 1);
            }

            return null;
        }

        private static string BuildSegment(Transform transform)
        {
            string name = transform.name;
            int occurrence = 0;
            int total = 0;

            foreach (Transform sibling in GetSiblings(transform))
            {
                if (sibling.name != name) continue;
                if (sibling == transform) occurrence = total;
                total++;
            }

            return total > 1 ? $"{name}{DuplicateMarker}{occurrence}" : name;
        }

        private static IEnumerable<Transform> GetSiblings(Transform transform)
        {
            if (transform.parent != null)
            {
                foreach (Transform sibling in transform.parent) yield return sibling;
                yield break;
            }

            foreach (GameObject root in transform.gameObject.scene.GetRootGameObjects()) yield return root.transform;
        }
    }
}
