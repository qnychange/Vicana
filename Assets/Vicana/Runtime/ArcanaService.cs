using System;
using System.Collections.Generic;
using System.Linq;

namespace Vicana
{
    public static class ArcanaCatalog
    {
        public static readonly string[] Names = { "The Fool", "The Magician", "The High Priestess", "The Empress", "The Emperor", "The Hierophant", "The Lovers", "The Chariot", "Justice", "The Hermit", "Wheel of Fortune", "Strength", "The Hanged Man", "Death", "Temperance", "The Devil", "The Tower", "The Star", "The Moon", "The Sun", "Judgement", "The World" };
        public static readonly int[] Durations = { 0, 3, 3, 3, 3, 3, 3, 3, 0, 3, 2, 3, 1, 3, 1, 1, 1, 3, 3, 3, 2, 1 };
        public static readonly string[] Descriptions = {
            "Immediately extend every active card by 2 songs. No slot needed.",
            "Gain 1,000 gold now. Gold rewards +20% for 3 songs.",
            "Maximum life +30% for 3 songs.", "Gain 1,000 XP now. XP rewards +20% for 3 songs.",
            "Gain 100 skill materials now. Skill rewards +20% for 3 songs.",
            "10 shields: Bad / Miss starts 3 seconds of damage immunity. 3 songs.",
            "Material rewards +0 to 10%, based on remaining life. 3 songs.",
            "10 barriers prevent a Good / Bad / Miss combo break. 3 songs.",
            "Immediately choose one of 3 distinct Major Arcana. No slot needed.",
            "One permanent shop item costs 50% less while active. 3 songs.",
            "Receive one additional Arcana after each clear. 2 songs.",
            "Perfect scores x1.2 for 3 songs.", "Gain an additional base reward after the next clear.",
            "Start at -50% maximum life. Each clear gives the center card 5 levels. 3 songs.",
            "Next clear gives one extra Major if at least 2 Major slots are free.",
            "Great / Good also lose 2 life. Next clear awards 3 draw tickets.",
            "Start at -75% maximum life. Clear above 50% life for 3 draw tickets.",
            "Skill activation chance x1.2 for 3 songs.",
            "Hide life and judgement feedback; mute hits. Clears repeat reached first rewards. 3 songs.",
            "Life reaching zero does not fail. Cancels Moon's hidden feedback. 3 songs.",
            "Reroll the entire unclaimed Arcana reward once. 2 songs.",
            "Team levels and skills temporarily reach their rarity caps. Next song only."
        };
        public static bool IsRisky(int id) => id == 13 || id == 15 || id == 16 || id == 18;
        public static string Name(int id) => id < 22 ? Names[id] : new[] { "Coins", "Wands", "Swords", "Cups" }[(id - 100) / 10] + " " + ((id - 100) % 10 + 1);
        public static string Description(int id) => id < 22 ? Descriptions[id] : new[] { "Gold", "XP", "Skill material", "Draw token" }[(id - 100) / 10] + " rewards +" + ((id - 100) % 10 + 1) + "% for the next song.";
    }

    public sealed partial class ProgressionService
    {
        public bool HasPending => Data.pendingArcana.Count > 0 || Data.pendingJustice.Count > 0 || Data.pendingReplacementId != 0;
        public int MajorSlotsUsed => Data.arcana.Count(a => a.id < 22);
        public string LastArcanaMessage { get; private set; }
        private int PickMajor(bool excludeJustice = false)
        {
            int id;
            do { id = Math.Min(21, (int)(RandomValue() * 22)); } while (excludeJustice && id == 8);
            return id;
        }
        private void GenerateDrop(int count, bool extraMajor)
        {
            Data.pendingArcana.Clear();
            for (int i = 0; i < count; i++) Data.pendingArcana.Add(RandomValue() < .01 ? PickMajor() : 100 + Math.Min(39, (int)(RandomValue() * 40)));
            if (!Data.pendingArcana.Any(id => id < 22)) Data.pendingArcana[Math.Min(count - 1, (int)(RandomValue() * count))] = PickMajor();
            if (extraMajor)
            {
                int extra;
                do { extra = PickMajor(); } while (Data.pendingArcana.Contains(extra));
                Data.pendingArcana.Add(extra);
            }
        }
        public bool ClaimNextArcana()
        {
            if (Data.pendingReplacementId != 0 || Data.pendingJustice.Count > 0 || Data.pendingArcana.Count == 0) return false;
            int id = Data.pendingArcana[0]; Data.pendingArcana.RemoveAt(0);
            AcquireArcana(id); Save(); return true;
        }
        public bool ChooseJustice(int index)
        {
            if (Data.pendingReplacementId != 0 || index < 0 || index >= Data.pendingJustice.Count) return false;
            int id = Data.pendingJustice[index]; Data.pendingJustice.Clear(); AcquireArcana(id); Save(); return true;
        }
        public void ClaimAllArcana()
        {
            while (ClaimNextArcana()) { }
        }
        public bool ResolveArcanaReplacement(int? oldId)
        {
            int incoming = Data.pendingReplacementId;
            if (incoming == 0) return false;
            if (oldId.HasValue)
            {
                var old = Data.arcana.FirstOrDefault(a => a.id == oldId.Value && a.id < 22);
                if (old == null) return false;
                RemoveArcana(old.id);
                AcquireArcana(incoming);
                LastArcanaMessage = $"Replaced {ArcanaCatalog.Name(old.id)} with {ArcanaCatalog.Name(incoming)}.";
            }
            else
            {
                LastArcanaMessage = $"Kept current Arcana. Passed on {ArcanaCatalog.Name(incoming)}.";
            }

            Data.pendingReplacementId = 0;
            Save();
            return true;
        }
        public bool RerollArcana()
        {
            if (Data.rerolls <= 0 || Data.pendingArcana.Count == 0 || Data.pendingJustice.Count > 0 || Data.pendingReplacementId != 0 || Data.arcanaClaimStarted) return false;
            int count = Data.pendingArcana.Count;
            bool extra = Data.pendingExtraMajor;
            GenerateDrop(count - (extra ? 1 : 0), extra); Data.rerolls--; Save(); return true;
        }
        private void AcquireArcana(int id)
        {
            Data.arcanaClaimStarted = true;
            LastArcanaMessage = "Received " + ArcanaCatalog.Name(id);
            if (id == 0)
            { foreach (var a in Data.arcana) a.remaining += 2; return; }
            if (id == 8)
            {
                while (Data.pendingJustice.Count < 3)
                { int pick = PickMajor(true); if (!Data.pendingJustice.Contains(pick)) Data.pendingJustice.Add(pick); }
                return;
            }
            var existing = Data.arcana.FirstOrDefault(a => a.id == id);
            if (existing != null)
            { existing.remaining += id < 22 ? ArcanaCatalog.Durations[id] : 1; if (id == 5 || id == 7) existing.charges += 10; }
            else
            {
                if (id < 22 && MajorSlotsUsed >= Data.slots)
                {
                    Data.pendingReplacementId = id;
                    LastArcanaMessage = "Choose an active Major to replace or keep your current cards.";
                    return;
                }
                Data.arcana.Add(new ArcanaState { id = id, remaining = id < 22 ? ArcanaCatalog.Durations[id] : 1, charges = id == 5 || id == 7 ? 10 : 0 });
            }
            if (id == 1) Data.wallet.gold += 1000;
            if (id == 3) Data.wallet.experience += 1000;
            if (id == 4) Data.wallet.skill += 100;
            if (id == 9)
            {
                var available = Enumerable.Range(0, 12).Where(i => Stock(i) != 0 && (i >= 2 || Data.slots < 3)).ToArray();
                Data.discountIndex = available[Math.Min(available.Length - 1, (int)(RandomValue() * available.Length))]; Data.discountActive = true;
            }
        }
        public bool DiscardArcana(int id)
        {
            if (HasPending) return false;
            if (!RemoveArcana(id)) return false;
            Save();
            return true;
        }
        private bool RemoveArcana(int id)
        {
            if (Data.arcana.RemoveAll(a => a.id == id) == 0) return false;
            if (id == 9) Data.discountActive = false;
            return true;
        }
        public BattleContext BeginAttempt()
        {
            if (HasPending) throw new InvalidOperationException("Claim the previous Arcana reward before starting another song.");
            var effects = Data.arcana.Where(a => a.remaining > 0).ToArray();
            // Snapshot first: the final remaining use still affects this attempt.
            foreach (var a in effects) a.remaining--;
            Data.arcana.RemoveAll(a => a.remaining <= 0);
            Data.discountActive = Data.arcana.Any(a => a.id == 9);
            var battle = new BattleContext(this, Team, effects);
            Data.activeRun = battle.RunId;
            Save(); return battle;
        }
    }
}
