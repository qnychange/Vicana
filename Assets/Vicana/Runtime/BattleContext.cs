using System;
using System.Linq;

namespace Vicana
{
    /// <summary>One attempt's immutable team and effect snapshot, plus skill timers.</summary>
    public sealed class BattleContext
    {
        public readonly string RunId = Guid.NewGuid().ToString("N");
        public readonly int MaxHealth, InitialHealth, Power;
        public readonly ArcanaState[] Effects;
        public readonly string CenterCard;
        private readonly ProgressionService profile;
        private readonly SkillData[] skills;
        private readonly int[] kinds;
        private readonly double[] scoreUntil = new double[5], protectUntil = new double[5];
        private double immuneUntil = double.NegativeInfinity;
        public int Points { get; private set; }
        public bool Has(int id) => Effects.Any(a => a.id == id);
        public bool CannotFail => Has(19);
        public bool HideFeedback => Has(18) && !Has(19);
        public BattleContext(ProgressionService profile, CardInstance[] team, ArcanaState[] effects)
        {
            this.profile = profile; Effects = effects; bool world = Has(21);
            CenterCard = team[2].uid;
            MaxHealth = (int)Math.Round(team.Sum(c => profile.Config.Level(c, world).hp) * (Has(2) ? 1.3 : 1));
            Power = team.Sum(c => profile.Config.Level(c, world).power);
            InitialHealth = Math.Max(0, MaxHealth - (Has(13) ? (int)(MaxHealth * .5) : 0) - (Has(16) ? (int)(MaxHealth * .75) : 0));
            skills = team.Select(c => profile.Config.Skill(c, world)).ToArray();
            kinds = team.Select(c => profile.Config.Card(c.template).kind).ToArray();
            for (int i = 0; i < 5; i++) scoreUntil[i] = protectUntil[i] = double.NegativeInfinity;
        }
        private ArcanaState Effect(int id) => Effects.FirstOrDefault(a => a.id == id);
        public bool ProtectCombo(Judgement grade, double time)
        {
            if (grade < Judgement.Good) return false;
            if (grade == Judgement.Good && protectUntil.Any(t => time < t)) return true;
            var chariot = Effect(7);
            if (chariot == null || chariot.charges <= 0) return false;
            chariot.charges--; profile.Save(); return true;
        }
        public int Damage(Judgement grade, double time)
        {
            int damage = grade == Judgement.Miss ? 50 : grade == Judgement.Bad ? 20 : Has(15) && (grade == Judgement.Great || grade == Judgement.Good) ? profile.Config.devilDamage : 0;
            if (damage == 0 || time < immuneUntil) return 0;
            var shield = Effect(5);
            if (grade >= Judgement.Bad && shield != null && shield.charges > 0)
            { shield.charges--; immuneUntil = time + 3; profile.Save(); return 0; }
            return damage;
        }
        public double ScoreMultiplier(Judgement grade, double time)
        {
            double bonus = 0;
            for (int i = 0; i < 5; i++) if (time < scoreUntil[i]) bonus += skills[i].scoreBonus;
            return Power / 500.0 * (1 + bonus) * (grade == Judgement.Perfect && Has(11) ? 1.2 : 1);
        }
        // Called after damage/scoring, and never after a fatal judgement.
        public int AfterPoint(double time, int combo, bool fatal = false)
        {
            Points++; int heal = 0;
            if (fatal) return 0;
            for (int i = 0; i < 5; i++)
            {
                var s = skills[i];
                bool due = s.interval > 0 && Points % s.interval == 0 || s.comboInterval > 0 && combo > 0 && combo % s.comboInterval == 0;
                if (!due || profile.RandomValue() >= Math.Min(1, s.chance * (Has(17) ? 1.2 : 1))) continue;
                if (kinds[i] == 0) heal += s.heal;
                if (kinds[i] == 1) scoreUntil[i] = time + profile.Config.scoreSkillSeconds;
                if (kinds[i] == 2) protectUntil[i] = time + s.protectSeconds;
            }
            return heal;
        }
    }
}
