using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    /// <summary>
    /// キーボード・マウスの割り当て（Player マップ）の変更と保存。ゲームパッドの割り当ては触らない。
    ///
    /// 1つの操作に付けられるキーは主・副の2つ（.inputactions に副用の空の割り当てを置いてある）。
    /// 移動は前後左右それぞれが主・副を持つ（Move の 2DVector の up / down / left / right）。
    /// 音量と同じく好みの設定なので、セーブデータではなく PlayerPrefs に保存する。
    /// 変更は割り当ての「上書き」だけを保存し、起動時に Initialize で .inputactions へ戻す。
    /// </summary>
    public static class KeyBindingSettings
    {
        public enum AssignResult
        {
            Applied,
            /// <summary>そのキーを使っていた別の操作と入れ替えた。</summary>
            Swapped,
            /// <summary>キーが無い操作ができてしまうため、変更しなかった。</summary>
            Rejected,
        }

        /// <summary>1つの操作に付けられるキーの数（主・副）。</summary>
        public const int SlotCount = 2;

        private const string PrefsKey = "KeyBindings";
        private const string MapName = "Player";
        private const string ControlScheme = "KeyboardMouse";

        [Serializable]
        private class SavedBinding
        {
            public string id;
            public string path;
        }

        [Serializable]
        private class SavedBindings
        {
            public List<SavedBinding> items = new List<SavedBinding>();
        }

        private static InputActionAsset _asset;

        /// <summary>割り当てが変わった（変更・初期化）。表示中の行が見た目を更新するのに使う。</summary>
        public static event Action Changed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _asset = null;
            Changed = null;
        }

        private static InputActionMap Map => _asset.FindActionMap(MapName, true);

        /// <summary>保存されている割り当てを反映する。各シーンの共通オーバーレイから、入力を使い始める前に呼ぶ。</summary>
        public static void Initialize(InputActionAsset asset)
        {
            if (_asset == asset) return;
            _asset = asset;

            // Editor では前回の再生で付けた上書きが残ることがあるため、保存されている物だけに揃える
            var map = Map;
            map.RemoveAllBindingOverrides();

            string json = PlayerPrefs.GetString(PrefsKey, string.Empty);
            if (string.IsNullOrEmpty(json)) return;

            var saved = JsonUtility.FromJson<SavedBindings>(json);
            if (saved == null) return;

            var bindings = map.bindings;
            foreach (var item in saved.items)
            {
                for (int i = 0; i < bindings.Count; i++)
                {
                    if (bindings[i].id.ToString() != item.id) continue;
                    map.ApplyBindingOverride(i, new InputBinding { overridePath = item.path });
                    break;
                }
            }
        }

        /// <summary>
        /// 操作（actionName）のキーのうち slot 番目（0=主・1=副）の割り当て番号を返す。見つからなければ -1。
        /// 移動のように複数の方向を持つ操作は partName（up / down / left / right）で方向を指定する。
        /// </summary>
        public static int FindBindingIndex(string actionName, string partName, int slot)
        {
            var bindings = Map.bindings;
            int found = 0;
            for (int i = 0; i < bindings.Count; i++)
            {
                var binding = bindings[i];
                if (binding.action != actionName || !IsKeyboardMouse(binding)) continue;
                if (string.IsNullOrEmpty(partName) ? binding.isPartOfComposite : binding.name != partName) continue;
                if (found++ == slot) return i;
            }
            return -1;
        }

        /// <summary>画面に出すキーの名前。割り当てが無ければ空。</summary>
        public static string GetLabel(int bindingIndex) => InputKeyLabels.OfPath(GetPath(bindingIndex));

        /// <summary>
        /// 割り当てを newPath（例 "&lt;Keyboard&gt;/w"）に変える。空文字なら割り当てを外す。
        /// すでに他の操作が使っているキーなら、その操作へ変更前のキーを渡して入れ替える。
        /// </summary>
        public static AssignResult Assign(int bindingIndex, string newPath)
        {
            string oldPath = GetPath(bindingIndex);
            if (IsSameKey(oldPath, newPath)) return AssignResult.Applied;

            if (newPath.Length == 0)
            {
                // 最後の1つを外すと、その操作ができなくなる
                if (!HasOtherKey(bindingIndex)) return AssignResult.Rejected;
                Apply(bindingIndex, newPath);
                return Finish(AssignResult.Applied);
            }

            int holder = FindHolder(bindingIndex, newPath);
            if (holder < 0)
            {
                Apply(bindingIndex, newPath);
                return Finish(AssignResult.Applied);
            }

            // 空いていた所へ動かすと、相手が最後のキーを失ってしまう
            if (oldPath.Length == 0 && !HasOtherKey(holder)) return AssignResult.Rejected;

            Apply(holder, oldPath);
            Apply(bindingIndex, newPath);
            return Finish(AssignResult.Swapped);
        }

        /// <summary>全ての割り当てを .inputactions の初期状態へ戻す。</summary>
        public static void ResetToDefault()
        {
            Map.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(PrefsKey);
            Changed?.Invoke();
        }

        /// <summary>変えた割り当てをファイルへ書き出す。変えるたびに書き出すと重いため、設定画面を閉じるときに呼ぶ。</summary>
        public static void Save() => PlayerPrefs.Save();

        private static AssignResult Finish(AssignResult result)
        {
            Persist();
            Changed?.Invoke();
            return result;
        }

        private static void Apply(int bindingIndex, string path)
            => Map.ApplyBindingOverride(bindingIndex, new InputBinding { overridePath = path });

        private static void Persist()
        {
            var saved = new SavedBindings();
            var bindings = Map.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                if (bindings[i].overridePath == null) continue;
                saved.items.Add(new SavedBinding { id = bindings[i].id.ToString(), path = bindings[i].overridePath });
            }
            PlayerPrefs.SetString(PrefsKey, JsonUtility.ToJson(saved));
        }

        private static string GetPath(int bindingIndex) => Map.bindings[bindingIndex].effectivePath ?? string.Empty;

        private static bool IsKeyboardMouse(InputBinding binding)
            => !binding.isComposite && Array.IndexOf((binding.groups ?? string.Empty).Split(';'), ControlScheme) >= 0;

        /// <summary>
        /// 同じキーかどうか。Input System は同じキーを "&lt;Keyboard&gt;/w" や "&lt;Keyboard&gt;/#(w)" と別の書き方にするため、
        /// 文字列ではなく人が読む名前で比べる。
        /// </summary>
        private static bool IsSameKey(string a, string b)
        {
            if (a.Length == 0 || b.Length == 0) return a.Length == b.Length;
            return InputControlPath.ToHumanReadableString(a) == InputControlPath.ToHumanReadableString(b);
        }

        /// <summary>newPath をすでに使っている割り当て（bindingIndex 自身を除く）。無ければ -1。</summary>
        private static int FindHolder(int bindingIndex, string newPath)
        {
            var bindings = Map.bindings;
            for (int i = 0; i < bindings.Count; i++)
            {
                if (i == bindingIndex || !IsKeyboardMouse(bindings[i]) || !IsRebindableAction(bindings[i])) continue;
                if (IsSameKey(bindings[i].effectivePath ?? string.Empty, newPath)) return i;
            }
            return -1;
        }

        /// <summary>同じ操作（移動なら同じ方向）に、bindingIndex 以外のキーが残っているか。</summary>
        private static bool HasOtherKey(int bindingIndex)
        {
            var bindings = Map.bindings;
            var target = bindings[bindingIndex];
            for (int i = 0; i < bindings.Count; i++)
            {
                if (i == bindingIndex || !IsKeyboardMouse(bindings[i])) continue;
                var other = bindings[i];
                if (other.action != target.action || other.isPartOfComposite != target.isPartOfComposite || other.name != target.name) continue;
                if (!string.IsNullOrEmpty(other.effectivePath)) return true;
            }
            return false;
        }

        /// <summary>視点（Look）はマウスの動きなので、キーの割り当ての対象に含めない。</summary>
        private static bool IsRebindableAction(InputBinding binding) => binding.action != "Look";
    }
}
