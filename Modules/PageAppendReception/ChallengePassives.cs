using System;
using System.Collections.Generic;

namespace InscribedReceptions
{
    internal static class ChallengePassives
    {
        internal const int Ranged = 10003;
        internal const int SpeedIII = 10008;

        // These native abilities trigger on a roll, a clash, a hit or a kill. None
        // require a particular guest, stage, opening stat adjustment or scripted deck.
        private static readonly int[] General =
        {
            200005, // 防御術
            200006, // ユンの勘
            200007, // 電気ショック
            201001, // 9級フィクサーの斬撃
            201002, // 9級フィクサーの打撃
            201003, // 9級フィクサーの貫通
            210002, // 即席料理
            210006, // ファイヤーバット
            220001, // 冷静
            220002, // ツヴァイの剣術1
            220003, // 最低限の攻撃
            220004, // あなたの盾
            220009, // 2段蹴り
            221001, // 呼吸
            221005, // 鳩尾殴り
            240015, // 精神回収
            240016, // 体力回収
            240127, // 羽の盾
            240408, // 獅子の拳
            250008  // 初弾強化
        };

        internal static List<LorId> Roll(Random random, bool speedIII)
        {
            var result = new List<LorId>(6) { new LorId(Ranged) };
            if (speedIII) result.Add(new LorId(SpeedIII));
            var remaining = new List<int>(General);
            int count = random.Next(2, 5);
            for (int i = 0; i < count; i++)
            {
                int index = random.Next(remaining.Count);
                result.Add(new LorId(remaining[index]));
                remaining.RemoveAt(index);
            }
            return result;
        }
    }
}
