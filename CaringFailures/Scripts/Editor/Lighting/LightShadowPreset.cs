using System;
using System.Collections.Generic;
using UnityEngine;

namespace CaringFailures.EditorTools
{
    /// <summary>
    /// シーン中のライトの影設定を、ライト1灯ごとに丸ごと保存したもの。
    /// 影設定ツール（LightShadowEditorWindow）で作り、ボタン1つで切り替えて見比べるために使う。
    ///
    /// ライトは階層パスで覚える。GlobalObjectId はプレイ中のシーンで解決できないため、
    /// プレイ中に切り替えて見比べる用途に使えない。
    /// </summary>
    public class LightShadowPreset : ScriptableObject
    {
        [Serializable]
        public class Entry
        {
            [Tooltip("ライトの階層パス（LightHierarchyPath 形式）")]
            public string LightPath;

            public LightShadowState State;
        }

        [Tooltip("保存したときのシーン名。別のシーンへ適用しようとしたときの警告に使う")]
        public string SceneName;

        [Tooltip("保存したときの追加ライト用シャドウアトラスの解像度")]
        public int AtlasResolution;

        public List<Entry> Entries = new List<Entry>();
    }
}
