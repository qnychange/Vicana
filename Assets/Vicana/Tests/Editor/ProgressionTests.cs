using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using RhythmGameStarter;
using UnityEngine;

namespace Vicana.Tests
{
    public class ProgressionTests
    {
        private MetaConfig config;
        private ProgressionService p;
        [SetUp] public void Setup()
        {
            config = MetaConfig.Load(); var data = new PlayerData { randomState = 1234567 };
            for (int i = 0; i < 5; i++) { var c = new CardInstance { uid = "test" + i, template = "C1001" }; data.cards.Add(c); data.team[i] = c.uid; }
            p = new ProgressionService(config, data);
        }
        private static SongItem.MidiNote Note(float time, int kind = 0) => new SongItem.MidiNote { noteName = SongItem.NoteName.C, noteOctave = 4 + kind, time = time, noteLength = kind == 1 ? 1 : 0 };
        private static bool[] Held(bool value = false) => new[] { value, false, false, false, false };
        private void Give(int id) { p.Data.pendingArcana.Add(id); p.ClaimAllArcana(); }
        private RhythmSession Perfect(BattleContext battle, int count = 4)
        {
            var s = new RhythmSession(Enumerable.Range(1, count).Select(i => Note(i)), battle);
            for (int i = 1; i <= count; i++) s.Press(0, i);
            return s;
        }
        [Test] public void SpreadsheetStatsAndStarterTeamAreUsed()
        {
            Assert.AreEqual(9, config.cards.Length);
            CollectionAssert.AreEqual(new[] { 40, 60, 80 }, config.stats.Select(s => s.levels.Length).ToArray());
            CollectionAssert.AreEqual(new[] { 200, 302, 424 }, config.stats.Select(s => s.levels.Last().hp).ToArray());
            Assert.That(config.stats.All(s => s.levels.Last().cost == 0));
            var b = p.BeginAttempt(); Assert.AreEqual(500, b.MaxHealth); Assert.AreEqual(500, b.Power);
            Assert.AreEqual(5, p.Team.Select(c => c.uid).Distinct().Count());
        }
        [Test] public void TrainingAllowsPartialXpAndDiscardsCapOverflowWithoutGold()
        {
            var c = p.Team[0]; p.Data.wallet.experience = 2000;
            Assert.AreEqual(20, p.Train(c.uid, 20)); Assert.AreEqual(1, c.level); Assert.AreEqual(20, c.experience);
            p.Train(c.uid, 40); Assert.AreEqual(2, c.level); Assert.AreEqual(10, c.experience);
            c.level = 39; c.experience = 0; int before = p.Data.wallet.experience;
            Assert.AreEqual(1000, p.Train(c.uid, 1000)); Assert.AreEqual(40, c.level); Assert.AreEqual(0, c.experience);
            Assert.AreEqual(before - 1000, p.Data.wallet.experience); Assert.AreEqual(0, p.Train(c.uid, 50)); Assert.AreEqual(0, p.Data.wallet.gold);
        }
        [Test] public void EveryCopyLevelsIndependentlyAndEquippedCopiesSwap()
        {
            p.Data.wallet.experience = 100; p.Train("test0", 50);
            Assert.AreEqual(2, p.Team[0].level); Assert.AreEqual(1, p.Team[1].level);
            p.Equip("test0", 4); Assert.AreEqual("test0", p.Data.team[4]); Assert.AreEqual("test4", p.Data.team[0]);
            Assert.AreEqual(5, p.Data.team.Distinct().Count());
        }
        [Test] public void SkillsStopAtTenAndIgnoreLastCost()
        {
            var c = p.Team[0]; p.Data.wallet.skill = 1000;
            for (int i = 0; i < 9; i++) Assert.True(p.UpgradeSkill(c.uid));
            int left = p.Data.wallet.skill; Assert.False(p.UpgradeSkill(c.uid)); Assert.AreEqual(left, p.Data.wallet.skill);
        }
        [Test] public void PityPriorityAndWishArePersistentAcrossSingleDraws()
        {
            p.Data.wallet.tokens = 5000; Assert.True(p.ChooseTarget("C3001")); Assert.False(p.ChooseTarget("C3002"));
            for (int i = 1; i <= 100; i++)
            {
                var c = p.Draw(1, () => .9).Single(); int rarity = config.Card(c.template).rarity;
                if (i == 100) Assert.AreEqual("C3001", c.template);
                else if (i % 50 == 0) Assert.AreEqual(2, rarity);
                else if (i % 10 == 0) Assert.GreaterOrEqual(rarity, 1);
            }
            Assert.AreEqual("", p.Data.target); Assert.AreEqual(0, p.Data.targetPity); Assert.AreEqual(0, p.Data.ssrPity);
            Assert.AreEqual(105, p.Data.cards.Select(c => c.uid).Distinct().Count()); Assert.AreEqual(0, p.Data.wallet.tokens);
        }
        [Test] public void SsrSatisfiesSrPityAndTicketsAreUsedFirst()
        {
            p.Data.srPity = 9; p.Data.wallet.tickets = 1; p.Data.wallet.tokens = 50;
            Assert.AreEqual(2, config.Card(p.Draw(1, () => .001).Single().template).rarity);
            Assert.AreEqual(0, p.Data.srPity); Assert.AreEqual(50, p.Data.wallet.tokens);
            p.Draw(1, () => .9); Assert.AreEqual(0, p.Data.wallet.tokens);
            Assert.IsNull(p.Draw(10)); Assert.AreEqual(7, p.Data.cards.Count);
        }
        [Test] public void EveryShopSkuHasItsOwnLifetimeCounterIncludingLastSku()
        {
            p.Data.wallet.gold = 100000; Assert.True(p.Buy(11)); Assert.True(p.Buy(11)); Assert.AreEqual(20, p.Data.wallet.skill);
            Assert.True(p.Buy(0)); Assert.False(p.Buy(0)); Assert.True(p.Buy(1)); Assert.AreEqual(3, p.Data.slots);
            for (int i = 0; i < 5; i++) Assert.True(p.Buy(2)); Assert.False(p.Buy(2)); Assert.AreEqual(5, p.Stock(3));
            p.Data.discountIndex = 0; p.Data.discountActive = true; Assert.AreEqual(1000, p.Price(0));
        }
        [Test] public void FinalArcanaUseAppliesAndRestartConsumesAnotherUse()
        {
            Give(2); var a = p.Data.arcana.Single(); Assert.AreEqual(3, a.remaining);
            Assert.AreEqual(650, p.BeginAttempt().MaxHealth); Assert.AreEqual(2, a.remaining);
            Assert.AreEqual(650, p.BeginAttempt().MaxHealth); Assert.AreEqual(1, a.remaining);
            Assert.AreEqual(650, p.BeginAttempt().MaxHealth); Assert.AreEqual(0, p.Data.arcana.Count);
            Assert.AreEqual(500, p.BeginAttempt().MaxHealth);
        }
        [Test] public void DuplicateArcanaExtendDurationAndFoolExtendsAllWithoutSlot()
        {
            Give(1); Give(1); Give(100); Give(100); Give(0);
            Assert.AreEqual(1, p.MajorSlotsUsed); Assert.AreEqual(8, p.Data.arcana.First(a => a.id == 1).remaining);
            Assert.AreEqual(4, p.Data.arcana.First(a => a.id == 100).remaining); Assert.AreEqual(2000, p.Data.wallet.gold);
            Give(2);
            Assert.AreEqual(2, p.Data.pendingReplacementId);
            Assert.IsTrue(p.ResolveArcanaReplacement(null));
            Assert.False(p.Data.arcana.Any(a => a.id == 2));
            Assert.IsFalse(p.HasPending);
        }

        [Test] public void NewMajorCanReplaceHermitWithoutLosingRemainingRewards()
        {
            Give(9);
            Assert.IsTrue(p.Data.discountActive);
            p.Data.pendingArcana.AddRange(new[] { 16, 100 });
            p.ClaimAllArcana();
            Assert.AreEqual(16, p.Data.pendingReplacementId);
            Assert.That(p.Data.pendingArcana, Is.EqualTo(new[] { 100 }));
            Assert.IsFalse(p.ResolveArcanaReplacement(100));
            Assert.IsTrue(p.ResolveArcanaReplacement(9));
            Assert.IsFalse(p.Data.discountActive);
            p.ClaimAllArcana();
            Assert.IsFalse(p.HasPending);
            Assert.That(p.Data.arcana.Select(a => a.id), Is.EqualTo(new[] { 16, 100 }));
        }

        [Test] public void FullCollectionRejectsTenPullBeforeSpendingAndEquippedCardsCannotBeDeleted()
        {
            p.Data.wallet.tokens = 500;
            for (int i = p.Data.cards.Count; i < 499; i++)
                p.Data.cards.Add(new CardInstance { uid = "collection" + i, template = "C1001" });
            Assert.IsNull(p.Draw(10, () => .9));
            Assert.AreEqual(500, p.Data.wallet.tokens);
            Assert.AreEqual(0, p.Data.srPity);
            Assert.IsFalse(p.DeleteCard(p.Data.team[0]));
            var newCard = p.Draw(1, () => .9).Single();
            Assert.AreEqual(500, p.Data.cards.Count);
            Assert.IsNull(p.Draw(1, () => .9));
            Assert.IsTrue(p.DeleteCard(newCard.uid));
            Assert.AreEqual(450, p.Data.wallet.tokens);
            Assert.AreEqual(1, p.FreeCardSlots);
        }
        [Test] public void JusticeUsesThreeDistinctMajorsAndDoesNotOccupySlot()
        {
            Give(8); Assert.AreEqual(3, p.Data.pendingJustice.Distinct().Count()); Assert.That(p.Data.pendingJustice.All(id => id < 22 && id != 8));
            Assert.AreEqual(0, p.MajorSlotsUsed); Assert.Throws<InvalidOperationException>(() => p.BeginAttempt());
            Assert.True(p.ChooseJustice(0)); Assert.AreEqual(0, p.Data.pendingJustice.Count);
        }
        [Test] public void WorldTemporarilyMaxesStatsAndSunCancelsMoonFeedback()
        {
            p.Data.slots = 3; Give(21); Give(18); Give(19); var b = p.BeginAttempt();
            Assert.AreEqual(1000, b.MaxHealth); Assert.AreEqual(1475, b.Power); Assert.True(b.CannotFail); Assert.False(b.HideFeedback);
            Assert.That(p.Team.All(c => c.level == 1 && c.skill == 1));
        }
        [Test] public void NthPointBuffAffectsNextPointAndExpiresInSongSeconds()
        {
            foreach (var def in config.cards) foreach (var skill in def.skills) skill.chance = 0;
            p.Team[0].template = "C1002"; var skillData = config.Skill(p.Team[0]); skillData.interval = 1; skillData.chance = 1;
            var b = p.BeginAttempt(); var s = new RhythmSession(new[] { Note(1), Note(2), Note(8) }, b);
            s.Press(0, 1); Assert.AreEqual(100, s.Score);
            s.Press(0, 2); Assert.AreEqual(225, s.Score);
            s.Press(0, 8); Assert.AreEqual(325, s.Score); Assert.AreEqual(3, b.Points);
        }
        [Test] public void MissTriggersSkillsButFatalDamageCannotBeHealed()
        {
            foreach (var def in config.cards) foreach (var skill in def.skills) { skill.interval = 1; skill.chance = 1; }
            foreach (var row in config.stats[0].levels) row.hp = 10;
            var b = p.BeginAttempt(); var s = new RhythmSession(new[] { Note(1) }, b);
            s.Tick(1.21, Held()); Assert.True(s.Failed); Assert.AreEqual(0, s.Health); Assert.AreEqual(1, b.Points);
        }
        [Test] public void MissedHoldHasTwoJudgementsAndTwoSkillPoints()
        {
            var b = p.BeginAttempt(); var s = new RhythmSession(new[] { Note(1, 1) }, b);
            s.Tick(1.21, Held()); Assert.False(s.Finished); Assert.AreEqual(1, s.Counts[4]);
            s.Tick(2.21, Held()); Assert.True(s.Finished); Assert.AreEqual(2, s.Counts[4]); Assert.AreEqual(2, b.Points);
        }
        [Test] public void FirstSClaimsAllUnclaimedTiersOnlyOnceAndHasNoDifficultyMultiplier()
        {
            foreach (var c in p.Team) { c.template = "C3001"; c.level = 80; }
            var b = p.BeginAttempt(); var s = Perfect(b); var r = p.Settle(b, s, "song", 2, true);
            Assert.AreEqual(3, r.scoreTier); Assert.AreEqual(3, r.comboTier);
            Assert.AreEqual(1500, r.first.experience); Assert.AreEqual(150, r.first.skill); Assert.AreEqual(600, r.first.tokens);
            int gold = p.Data.wallet.gold; Assert.IsNull(p.Settle(b, s, "song", 2, true)); Assert.AreEqual(gold, p.Data.wallet.gold);
            while (p.HasPending)
            {
                if (p.Data.pendingReplacementId != 0) p.ResolveArcanaReplacement(null);
                else if (p.Data.pendingJustice.Count > 0) p.ChooseJustice(0);
                else p.ClaimAllArcana();
            }
            p.Data.arcana.Clear(); var b2 = p.BeginAttempt(); var r2 = p.Settle(b2, Perfect(b2), "song", 2, true);
            Assert.AreEqual(0, r2.first.tokens); Assert.AreEqual(0, r2.first.experience); Assert.AreEqual(0, r2.first.skill);
        }
        [Test] public void FailedRunGivesNoRewardAndEveryClearGuaranteesAMajor()
        {
            var b = p.BeginAttempt(); var s = new RhythmSession(new[] { Note(1) }, b); s.Tick(1.21, Held());
            Assert.IsNull(p.Settle(b, s, "song", 0, false)); Assert.AreEqual(0, p.Data.wallet.gold); Assert.False(p.HasPending);
            b = p.BeginAttempt(); var r = p.Settle(b, Perfect(b), "song", 0, true);
            Assert.NotNull(r); Assert.AreEqual(3, p.Data.pendingArcana.Count); Assert.True(p.Data.pendingArcana.Any(id => id < 22));
            Assert.Throws<InvalidOperationException>(() => p.BeginAttempt());
        }
        [Test] public void JudgementCanRerollOnlyBeforeClaimingAndKeepsGuarantee()
        {
            Give(20); var b = p.BeginAttempt(); p.Settle(b, Perfect(b), "song", 0, true);
            Assert.True(p.RerollArcana()); Assert.False(p.RerollArcana()); Assert.True(p.Data.pendingArcana.Any(id => id < 22));
            p.Data.rerolls = 1; p.ClaimNextArcana(); Assert.False(p.RerollArcana());
        }
        [Test] public void TemperanceExtraMajorNeedsPurchasedSlot()
        {
            Give(14); var b = p.BeginAttempt(); p.Settle(b, Perfect(b), "one", 0, true); Assert.AreEqual(3, p.Data.pendingArcana.Count);
            Setup(); p.Data.slots = 2; Give(14); b = p.BeginAttempt(); p.Settle(b, Perfect(b), "two", 0, true);
            Assert.AreEqual(4, p.Data.pendingArcana.Count); Assert.That(p.Data.pendingArcana.Count(id => id < 22), Is.GreaterThanOrEqualTo(2));
        }
        [Test] public void ProfileSurvivesReloadAndRecoversBackupWithoutResetting()
        {
            string dir = Path.GetFullPath("Temp/VicanaProfileTest-" + Guid.NewGuid().ToString("N")); string file = Path.Combine(dir, "profile.json");
            try
            {
                var store = new ProfileStore(config, file); var data = store.Load();
                Assert.AreEqual(5, data.cards.Count); Assert.That(data.cards.All(c => c.template == "C1001"));
                data.wallet.tokens = 123; store.Save(data);
                data.wallet.tokens = 456; store.Save(data);
                Assert.AreEqual(456, store.Load().wallet.tokens);
                File.WriteAllText(file, "broken"); Assert.AreEqual(123, store.Load().wallet.tokens); Assert.NotNull(store.RecoveryMessage);
                File.WriteAllText(file + ".bak", "also broken"); Assert.Throws<InvalidDataException>(() => store.Load());
            }
            finally { foreach (string suffix in new[] { "", ".bak", ".tmp" }) if (File.Exists(file + suffix)) File.Delete(file + suffix); if (Directory.Exists(dir)) Directory.Delete(dir); }
        }
        [Test] public void HierophantAndChariotProtectDifferentConsequences()
        {
            p.Data.slots = 2; Give(5); Give(7); var b = p.BeginAttempt();
            var s = new RhythmSession(new[] { Note(1), Note(2), Note(3) }, b);
            s.Press(0, 1); s.Press(0, 2.18); s.Tick(3.21, Held());
            Assert.AreEqual(500, s.Health); Assert.AreEqual(3, s.Combo);
            Assert.AreEqual(9, b.Effects.First(a => a.id == 5).charges); Assert.AreEqual(8, b.Effects.First(a => a.id == 7).charges);
        }
        [Test] public void SunAllowsZeroLifeWithoutFailingAndCountsAllMisses()
        {
            Give(19); var b = p.BeginAttempt(); var s = new RhythmSession(Enumerable.Range(1, 15).Select(i => Note(i)), b);
            s.Tick(20, Held()); Assert.False(s.Failed); Assert.True(s.Finished); Assert.AreEqual(0, s.Health); Assert.AreEqual(15, b.Points);
            Assert.NotNull(p.Settle(b, s, "sun", 0, true));
        }
        [Test] public void DevilAndTowerRewardsRequireTheirOwnClearConditions()
        {
            Give(15); var b = p.BeginAttempt(); var s = new RhythmSession(new[] { Note(1) }, b); s.Press(0, 1.08);
            Assert.AreEqual(498, s.Health); Assert.AreEqual(3, p.Settle(b, s, "devil", 0, true).extra.tickets);
            Setup(); Give(16); b = p.BeginAttempt(); Assert.AreEqual(125, b.InitialHealth);
            Assert.AreEqual(0, p.Settle(b, Perfect(b), "tower", 0, true).extra.tickets);
        }
        [Test] public void DeathRaisesOnlyCenterCardAfterClearAndHangedManAddsFlatBase()
        {
            p.Data.slots = 2; Give(13); Give(12); var b = p.BeginAttempt(); Assert.AreEqual(250, b.InitialHealth);
            var r = p.Settle(b, Perfect(b), "death", 2, true);
            Assert.AreEqual(6, p.Team[2].level); Assert.AreEqual(1, p.Team[1].level);
            Assert.AreEqual(200, r.extra.gold); Assert.AreEqual(200, r.extra.experience); Assert.AreEqual(20, r.extra.tokens);
        }
        [Test] public void MoonRepeatsReachedFirstRewardsAndWheelAddsADrop()
        {
            p.Data.slots = 2; Give(18); Give(10); var b = p.BeginAttempt(); Assert.True(b.HideFeedback);
            var r = p.Settle(b, Perfect(b), "moon", 0, true);
            Assert.AreEqual(r.first.tokens, r.extra.tokens); Assert.AreEqual(r.first.experience, r.extra.experience);
            Assert.AreEqual(4, p.Data.pendingArcana.Count);
        }
        [Test] public void BelowCStillGetsReducedRewardsAndDifficultyAddition()
        {
            var b = p.BeginAttempt(); var s = new RhythmSession(new[] { Note(1) }, b); s.Press(0, 1.18);
            var r = p.Settle(b, s, "low", 2, true); Assert.AreEqual(-1, r.scoreTier); Assert.AreEqual(-1, r.comboTier);
            Assert.AreEqual(200, r.regular.gold); // .5 base + .3 HARD + .2 life S
        }
        [Test] public void AnAbandonedAttemptCannotSettleAfterRestart()
        {
            var old = p.BeginAttempt(); var oldSession = Perfect(old); var current = p.BeginAttempt();
            Assert.IsNull(p.Settle(old, oldSession, "old", 0, true)); Assert.AreEqual(0, p.Data.wallet.gold);
            Assert.NotNull(p.Settle(current, Perfect(current), "current", 0, true));
        }
        [Test] public void TemperanceCountsFreeSlotsAndHermitExcludesSoldOutItems()
        {
            p.Data.slots = 2; Give(14); Give(1); var b = p.BeginAttempt();
            p.Settle(b, Perfect(b), "slots", 0, true); Assert.AreEqual(3, p.Data.pendingArcana.Count);
            Setup(); p.Data.slots = 3;
            p.Data.purchases[0] = p.Data.purchases[1] = 1;
            for (int i = 2; i <= 4; i++) p.Data.purchases[i] = 5;
            foreach (int i in new[] { 6, 7, 9, 10 }) p.Data.purchases[i] = 50;
            Give(9); Assert.That(p.Data.discountIndex, Is.EqualTo(5).Or.EqualTo(8).Or.EqualTo(11));
        }
    }
}
