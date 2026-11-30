using System;
using System.Linq;

namespace Vicana
{
    public sealed class RunRewards
    {
        public readonly Reward regular = new Reward(), first = new Reward(), extra = new Reward();
        public int scoreTier, comboTier, healthTier;
        public Reward Total { get { var r = new Reward(); r.Add(regular); r.Add(first); r.Add(extra); return r; } }
        public static string Tier(int tier) => tier < 0 ? "D" : new[] { "C", "B", "A", "S" }[tier];
        public override string ToString() => $"RANK  {Tier(scoreTier)}    MAX COMBO  {Tier(comboTier)}    LIFE  {Tier(healthTier)}\n" + Total;
    }
    public sealed partial class ProgressionService
    {
        public static int Grade(double value, params double[] thresholds)
        { for (int i = thresholds.Length - 1; i >= 0; i--) if (value + .0000001 >= thresholds[i]) return i; return -1; }
        public int ScoreTargetForS(int difficulty, int pointCount) =>
            (difficulty == 2 ? Math.Max(250, Config.hardScorePerPointForS) : 250) * Math.Max(1, pointCount);

        private static Reward TierReward(int difficulty, bool combo, int tier)
        {
            int[][] xp = { new[] { 100, 200 }, new[] { 200, 500 }, new[] { 500, 1000 } };
            int[][] skill = { new[] { 10, 20 }, new[] { 20, 50 }, new[] { 50, 100 } };
            int[][] tokens = { new[] { 20, 50 }, new[] { 50, 100 }, new[] { 100, 200 } };
            return tier < 2 ? combo ? new Reward { skill = skill[difficulty][tier] } : new Reward { experience = xp[difficulty][tier] } : new Reward { tokens = tokens[difficulty][tier - 2] };
        }
        public RunRewards Settle(BattleContext battle, RhythmSession session, string songKey, int difficulty, bool cleared)
        {
            if (battle == null || Data.activeRun != battle.RunId || Data.lastSettledRun == battle.RunId) return null;
            Data.lastSettledRun = battle.RunId;
            Data.activeRun = "";
            if (!cleared || session.Failed || !session.Finished) { Save(); return null; }
            difficulty = Math.Max(0, Math.Min(2, difficulty));
            var result = new RunRewards {
                scoreTier = Grade(session.Score / (double)ScoreTargetForS(difficulty, session.TotalJudgements), .25, .5, .8, 1),
                comboTier = Grade(session.MaxCombo / (double)Math.Max(1, session.TotalJudgements), .3, .5, .8, 1),
                healthTier = Grade(session.Health / (double)session.MaxHealth, .25, .5, .75, .9)
            };
            double[] bonuses = { .1, .15, .18, .2 };
            double multiplier = (result.scoreTier < 0 ? Config.belowCBaseMultiplier : 1) + .1 * (difficulty + 1);
            foreach (int tier in new[] { result.scoreTier, result.comboTier, result.healthTier }) if (tier >= 0) multiplier += bonuses[tier];
            double lover = battle.Has(6) ? .1 * session.Health / session.MaxHealth : 0;
            double[] gains = Enumerable.Repeat(1 + lover, 4).ToArray();
            if (battle.Has(1)) gains[0] += .2; if (battle.Has(3)) gains[1] += .2; if (battle.Has(4)) gains[2] += .2;
            foreach (var minor in battle.Effects.Where(a => a.id >= 100)) gains[(minor.id - 100) / 10] += ((minor.id - 100) % 10 + 1) / 100.0;
            result.regular.gold = (int)Math.Round(200 * multiplier * gains[0]);
            result.regular.experience = (int)Math.Round(200 * multiplier * gains[1]);
            result.regular.skill = (int)Math.Round(20 * multiplier * gains[2]);
            result.regular.tokens = (int)Math.Round(20 * multiplier * gains[3]);
            string key = songKey + ":" + difficulty;
            var record = Data.clears.FirstOrDefault(r => r.key == key);
            if (record == null) { record = new ClearRecord { key = key }; Data.clears.Add(record); }
            for (int i = 0; i <= result.scoreTier; i++)
            { if (i > record.scoreTier) result.first.Add(TierReward(difficulty, false, i)); if (battle.Has(18)) result.extra.Add(TierReward(difficulty, false, i)); }
            for (int i = 0; i <= result.comboTier; i++)
            { if (i > record.comboTier) result.first.Add(TierReward(difficulty, true, i)); if (battle.Has(18)) result.extra.Add(TierReward(difficulty, true, i)); }
            record.scoreTier = Math.Max(record.scoreTier, result.scoreTier); record.comboTier = Math.Max(record.comboTier, result.comboTier);
            if (battle.Has(12)) result.extra.Add(new Reward { gold = 200, experience = 200, skill = 20, tokens = 20 });
            if (battle.Has(15)) result.extra.tickets += 3;
            if (battle.Has(16) && session.Health > session.MaxHealth * .5) result.extra.tickets += 3;
            if (battle.Has(13))
            { var c = Owned(battle.CenterCard); c.level = Math.Min(Config.Cap(c), c.level + 5); c.experience = 0; }
            Data.wallet.Add(result.Total);
            if (battle.Has(9)) Data.discountActive = true;
            Data.pendingExtraMajor = battle.Has(14) && Data.slots - MajorSlotsUsed >= 2;
            GenerateDrop(battle.Has(10) ? 4 : 3, Data.pendingExtraMajor);
            Data.arcanaClaimStarted = false; Data.rerolls = battle.Has(20) ? 1 : 0;
            Save(); return result;
        }
    }
}
