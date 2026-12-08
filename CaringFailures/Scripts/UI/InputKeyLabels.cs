using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace CaringFailures
{
    /// <summary>
    /// 入力アクションに割り当てられたキー・ボタンを、画面に出す短い名前へ変換する。
    /// キー配置を変えても案内が食い違わないよう、文字は .inputactions の割り当てから毎回作る。
    /// </summary>
    public static class InputKeyLabels
    {
        /// <summary>
        /// Input System の表示名はマウスが「LMB」などの英略語になり分かりにくいため、マウスだけ日本語に置き換える。
        /// </summary>
        private static readonly Dictionary<string, string> MouseLabels = new Dictionary<string, string>

        {
            ["<Mouse>/leftButton"] = "左クリック",
            ["<Mouse>/rightButton"] = "右クリック",
            ["<Mouse>/middleButton"] = "ホイールクリック",
        };

        /// <param name="controlScheme">今使っている操作方法（KeyboardMouse / Gamepad）。空なら最初の割り当てを使う</param>
        public static string Of(InputAction action, string controlScheme)
        {
            if (action == null) return string.Empty;

            var mask = string.IsNullOrEmpty(controlScheme) ? default(InputBinding?) : InputBinding.MaskByGroup(controlScheme);
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (binding.isComposite || binding.isPartOfComposite) continue;
                if (mask.HasValue && !mask.Value.Matches(binding)) continue;
                // キー設定で外された（副の割り当てが空など）物は案内に使わない
                if (string.IsNullOrEmpty(binding.effectivePath)) continue;

                return MouseLabels.TryGetValue(binding.effectivePath, out string label)
                    ? label
                    : action.GetBindingDisplayString(i);
            }
            return action.GetBindingDisplayString();
        }

        /// <summary>
        /// 移動のように、前後左右の部品を組み合わせた割り当て（Composite）を「W/A/S/D」の形で返す。
        /// 部品ごとに最初の割り当てだけを使う（副の割り当てまで並べると長くなる）。
        /// 組み合わせの割り当てが無い操作方法（ゲームパッドのスティック等）は Of と同じ。
        /// </summary>
        public static string OfComposite(InputAction action, string controlScheme)
        {
            if (action == null) return string.Empty;

            var mask = string.IsNullOrEmpty(controlScheme) ? default(InputBinding?) : InputBinding.MaskByGroup(controlScheme);
            var labelsByPart = new Dictionary<string, string>();
            var partOrder = new List<string>();
            for (int i = 0; i < action.bindings.Count; i++)
            {
                var binding = action.bindings[i];
                if (!binding.isPartOfComposite || string.IsNullOrEmpty(binding.effectivePath)) continue;
                if (mask.HasValue && !mask.Value.Matches(binding)) continue;
                if (labelsByPart.ContainsKey(binding.name)) continue;
                labelsByPart[binding.name] = OfPath(binding.effectivePath);
                partOrder.Add(binding.name);
            }
            if (partOrder.Count == 0) return Of(action, controlScheme);

            // .inputactions は上・下・左・右の順に並んでいるが、見慣れた「W/A/S/D」の順（上・左・下・右）で出す
            partOrder.Sort((a, b) => DirectionOrder(a).CompareTo(DirectionOrder(b)));
            return string.Join("/", partOrder.ConvertAll(part => labelsByPart[part]));
        }

        private static readonly string[] DirectionParts = { "up", "left", "down", "right" };

        /// <summary>方向の部品の並び順。方向以外の部品は後ろへ回す。</summary>
        private static int DirectionOrder(string partName)
        {
            int index = Array.IndexOf(DirectionParts, partName);
            return index >= 0 ? index : DirectionParts.Length;
        }

        /// <summary>割り当ての書き方（例 "&lt;Keyboard&gt;/w"）から、画面に出す名前を作る。空なら空文字。</summary>
        public static string OfPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return string.Empty;
            return MouseLabels.TryGetValue(path, out string label)
                ? label
                : InputControlPath.ToHumanReadableString(path, InputControlPath.HumanReadableStringOptions.OmitDevice);
        }
    }
}
