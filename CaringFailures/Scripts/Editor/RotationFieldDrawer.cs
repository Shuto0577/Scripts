using UnityEditor;
using UnityEngine;

namespace CaringFailures.EditorTools
{
    /// <summary>
    /// [RotationField] を付けた Quaternion の Inspector 表示。
    ///
    /// ・1行目：今の角度をオイラー角で表示する（Transform と同じ見え方。数値を打ち込んで直接変えることもできる）。
    /// ・2〜4行目：アイテム自身の X / Y / Z 軸まわりに -90° / -15° / +15° / +90° 回すボタン。
    /// 　今の向きに回転を掛け合わせるので、ジンバルロックで回らなくなったり、別の軸まで動いたりしない。
    /// ・5行目：回転なし（0, 0, 0）に戻すボタン。
    /// 保存しているのはクォータニオンなので、表示のオイラー角を読むだけでは値は変わらない
    /// （数値を打ち込んだ時とボタンを押した時だけ書き換える）。
    /// </summary>
    [CustomPropertyDrawer(typeof(RotationFieldAttribute))]
    public class RotationFieldDrawer : PropertyDrawer
    {
        private const int LineCount = 5;
        private static readonly float[] Steps = { -90f, -15f, 15f, 90f };
        private static readonly string[] AxisNames = { "X 軸まわり", "Y 軸まわり", "Z 軸まわり" };
        private static readonly Vector3[] Axes = { Vector3.right, Vector3.up, Vector3.forward };

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.Quaternion) return EditorGUIUtility.singleLineHeight;
            return LineCount * EditorGUIUtility.singleLineHeight + (LineCount - 1) * EditorGUIUtility.standardVerticalSpacing;
        }

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            if (property.propertyType != SerializedPropertyType.Quaternion)
            {
                EditorGUI.LabelField(position, label.text, "[RotationField] は Quaternion にだけ付けられる");
                return;
            }

            EditorGUI.BeginProperty(position, label, property);

            Rect line = new Rect(position.x, position.y, position.width, EditorGUIUtility.singleLineHeight);
            Quaternion rotation = property.quaternionValue;

            // 角度の表示と、数値の直接入力
            EditorGUI.showMixedValue = property.hasMultipleDifferentValues;
            EditorGUI.BeginChangeCheck();
            Vector3 euler = EditorGUI.Vector3Field(line, label, IsValid(rotation) ? rotation.eulerAngles : Vector3.zero);
            if (EditorGUI.EndChangeCheck()) property.quaternionValue = Quaternion.Euler(euler);
            EditorGUI.showMixedValue = false;

            // 複数のアセットを同時に選んでいて角度が違う場合、回す基準が決まらないのでボタンは使わせない
            using (new EditorGUI.DisabledScope(property.hasMultipleDifferentValues))
            {
                Rect content = EditorGUI.PrefixLabel(NextLine(ref line), new GUIContent(" "));
                content.y = line.y;

                for (int axis = 0; axis < Axes.Length; axis++)
                {
                    if (axis > 0) NextLine(ref line);
                    Rect row = new Rect(content.x, line.y, content.width, line.height);
                    DrawRotateButtons(row, property, axis);
                }

                Rect resetRow = new Rect(content.x, NextLine(ref line).y, content.width, line.height);
                if (GUI.Button(resetRow, "回転なしに戻す（0, 0, 0）")) property.quaternionValue = Quaternion.identity;
            }

            EditorGUI.EndProperty();
        }

        private static void DrawRotateButtons(Rect row, SerializedProperty property, int axis)
        {
            const float labelWidth = 70f;
            EditorGUI.LabelField(new Rect(row.x, row.y, labelWidth, row.height), AxisNames[axis]);

            float buttonWidth = (row.width - labelWidth) / Steps.Length;
            for (int i = 0; i < Steps.Length; i++)
            {
                var button = new Rect(row.x + labelWidth + buttonWidth * i, row.y, buttonWidth - 2f, row.height);
                string text = Steps[i] > 0f ? $"+{Steps[i]:0}°" : $"{Steps[i]:0}°";
                if (!GUI.Button(button, text)) continue;

                Quaternion current = property.quaternionValue;
                if (!IsValid(current)) current = Quaternion.identity;

                // アイテム自身の軸まわりに回す（今の向きの後ろから掛ける）
                Quaternion rotated = current * Quaternion.AngleAxis(Steps[i], Axes[axis]);
                property.quaternionValue = Normalize(rotated);
            }
        }

        private static Rect NextLine(ref Rect line)
        {
            line.y += EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
            return line;
        }

        /// <summary>成分がすべて0（移し替え前の印）などの、回転として成り立たない値でないか</summary>
        private static bool IsValid(Quaternion rotation)
            => rotation.x * rotation.x + rotation.y * rotation.y + rotation.z * rotation.z + rotation.w * rotation.w > 0.0001f;

        /// <summary>何度も掛け合わせても誤差で長さが1からずれていかないよう、正規化しておく</summary>
        private static Quaternion Normalize(Quaternion rotation)
        {
            rotation.Normalize();
            return rotation;
        }
    }
}
