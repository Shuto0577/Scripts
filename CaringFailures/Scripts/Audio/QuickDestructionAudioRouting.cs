using RipVertices.QuickDestruction;
using UnityEngine;

namespace CaringFailures
{
    /// <summary>
    /// QuickDestruction の音の扱いを決める。QuickDestruction は別アセンブリでこのプロジェクトの型を参照できないため、こちらから渡す。
    ///
    /// QuickDestruction 自身の破壊音・打撃音は鳴らさない。壊れる音は耐久値0になったときにゲーム側
    /// （BreakableObject・PartitionWall）が SoundCue で鳴らすので、両方鳴ると二重になるため。
    /// 鳴らす設定に戻した場合でも音量設定が効くよう、流し先は効果音のグループにしておく。
    /// </summary>
    public static class QuickDestructionAudioRouting
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Configure()
        {
            DestructionBreakEffects.SoundsEnabled = false;
            DestructionBreakEffects.OutputMixerGroup = AudioMixerRouting.GetGroup(SoundCategory.Effect);
        }
    }
}
