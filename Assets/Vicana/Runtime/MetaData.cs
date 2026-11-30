using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

namespace Vicana
{
    [Serializable] public class LevelData { public int hp, power, cost; }
    [Serializable] public class RarityData { public int rarity; public LevelData[] levels; }
    [Serializable] public class SkillData
    {
        public int cost, interval, comboInterval, heal;
        public float chance, scoreBonus, protectSeconds;
    }
    [Serializable] public class CardDefinition
    {
        public string id, artist;
        public int rarity, kind;
        public SkillData[] skills;
        public string RarityName => new[] { "R", "SR", "SSR" }[rarity];
    }
    [Serializable] public class MetaConfig
    {
        public RarityData[] stats;
        public CardDefinition[] cards;
        public float scoreSkillSeconds = 5, belowCBaseMultiplier = .5f;
        public int devilDamage = 2, ticketTokens = 50;
        public int hardScorePerPointForS = 350;
        public static MetaConfig Load() => JsonUtility.FromJson<MetaConfig>(Resources.Load<TextAsset>("Vicana/MetaConfig").text);
        public CardDefinition Card(string id) => cards.First(c => c.id == id);
        public LevelData Level(CardInstance c, bool maximum = false)
        {
            var rows = stats[Card(c.template).rarity].levels;
            return rows[maximum ? rows.Length - 1 : Math.Max(0, Math.Min(c.level - 1, rows.Length - 1))];
        }
        public SkillData Skill(CardInstance c, bool maximum = false) => Card(c.template).skills[maximum ? 9 : Math.Max(0, Math.Min(c.skill - 1, 9))];
        public int Cap(CardInstance c) => stats[Card(c.template).rarity].levels.Length;
    }
    [Serializable] public class Wallet
    {
        public int gold, experience, skill, tokens, tickets;
        public void Add(Reward r) { gold += r.gold; experience += r.experience; skill += r.skill; tokens += r.tokens; tickets += r.tickets; }
    }
    [Serializable] public class Reward
    {
        public int gold, experience, skill, tokens, tickets;
        public void Add(Reward r) { gold += r.gold; experience += r.experience; skill += r.skill; tokens += r.tokens; tickets += r.tickets; }
        public override string ToString() => $"GOLD +{gold}   XP +{experience}   SKILL +{skill}\nTOKENS +{tokens}   TICKETS +{tickets}";
    }
    [Serializable] public class CardInstance
    {
        public string uid, template;
        public int level = 1, experience, skill = 1;
    }
    [Serializable] public class ArcanaState { public int id, remaining, charges; }
    [Serializable] public class ClearRecord { public string key; public int scoreTier = -1, comboTier = -1; }
    [Serializable] public class PlayerData
    {
        public int version = 1;
        public Wallet wallet = new Wallet();
        public List<CardInstance> cards = new List<CardInstance>();
        public string[] team = new string[5];
        public int srPity, ssrPity, targetPity;
        public string target = "";
        public uint randomState = 1;
        public int slots = 1;
        public int[] purchases = new int[12];
        public int discountIndex = -1;
        public bool discountActive;
        public List<ArcanaState> arcana = new List<ArcanaState>();
        public List<ClearRecord> clears = new List<ClearRecord>();
        public List<int> pendingArcana = new List<int>(), pendingJustice = new List<int>();
        public int rerolls;
        public int pendingReplacementId; // Zero means no pending replacement. The Fool never uses a slot.
        public bool arcanaClaimStarted, pendingExtraMajor;
        public string lastSettledRun = "";
        public string activeRun = "";
    }

    public sealed class ProfileStore
    {
        public readonly string Path;
        public string RecoveryMessage { get; private set; }
        private readonly MetaConfig config;
        public ProfileStore(MetaConfig config, string path = null)
        { this.config = config; Path = path ?? System.IO.Path.Combine(Application.persistentDataPath, "vicana-profile-v1.json"); }
        public PlayerData Load()
        {
            foreach (string path in new[] { Path, Path + ".bak" })
            {
                if (!File.Exists(path)) continue;
                try
                {
                    var data = JsonUtility.FromJson<PlayerData>(File.ReadAllText(path));
                    if (!Valid(data)) continue;
                    if (path.EndsWith(".bak")) RecoveryMessage = "主存档不可用，已从上一次备份恢复。";
                    return data;
                }
                catch (Exception e) when (e is IOException || e is ArgumentException) { }
            }
            if (File.Exists(Path) || File.Exists(Path + ".bak"))
                throw new InvalidDataException("存档和备份均不可读；已保留原文件，未重置玩家数据。");
            var fresh = new PlayerData { randomState = unchecked((uint)Guid.NewGuid().GetHashCode()) | 1u };
            for (int i = 0; i < 5; i++)
            {
                var card = new CardInstance { uid = Guid.NewGuid().ToString("N"), template = "C1001" };
                fresh.cards.Add(card); fresh.team[i] = card.uid;
            }
            Save(fresh);
            return fresh;
        }
        private bool Valid(PlayerData d) => d != null && d.version == 1 && d.wallet != null &&
            d.cards != null && d.cards.Count >= 5 && d.cards.All(c => c != null && !string.IsNullOrEmpty(c.uid) && config.cards.Any(t => t.id == c.template) && c.level >= 1 && c.level <= config.Cap(c) && c.skill >= 1 && c.skill <= 10 && c.experience >= 0) &&
            d.cards.Select(c => c.uid).Distinct().Count() == d.cards.Count && d.team != null && d.team.Length == 5 && d.team.Distinct().Count() == 5 && d.team.All(id => d.cards.Any(c => c.uid == id)) &&
            d.wallet.gold >= 0 && d.wallet.tokens >= 0 && d.wallet.experience >= 0 && d.wallet.skill >= 0 && d.wallet.tickets >= 0 && d.purchases != null && d.purchases.Length == 12 &&
            d.purchases.All(n => n >= 0) && d.discountIndex >= -1 && d.discountIndex < 12 &&
            d.srPity >= 0 && d.ssrPity >= 0 && d.targetPity >= 0 &&
            (string.IsNullOrEmpty(d.target) || config.cards.Any(c => c.id == d.target && c.rarity == 2)) &&
            d.arcana != null && d.arcana.All(a => a != null && ValidArcana(a.id) && a.remaining > 0 && a.charges >= 0) &&
            d.arcana.Select(a => a.id).Distinct().Count() == d.arcana.Count && d.arcana.Count(a => a.id < 22) <= d.slots &&
            d.clears != null && d.pendingArcana != null && d.pendingArcana.All(ValidArcana) &&
            d.pendingReplacementId >= 0 && d.pendingReplacementId < 22 && d.pendingReplacementId != 8 &&
            d.pendingJustice != null && d.pendingJustice.All(id => id >= 0 && id < 22 && id != 8) && d.slots >= 1 && d.slots <= 3;
        private static bool ValidArcana(int id) => id >= 0 && id < 22 || id >= 100 && id < 140;
        public void Save(PlayerData data)
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            File.WriteAllText(Path + ".tmp", JsonUtility.ToJson(data, true));
            if (!File.Exists(Path)) File.Move(Path + ".tmp", Path);
            else
            {
                try { File.Replace(Path + ".tmp", Path, Path + ".bak"); }
                catch (PlatformNotSupportedException)
                { File.Copy(Path, Path + ".bak", true); File.Copy(Path + ".tmp", Path, true); File.Delete(Path + ".tmp"); }
            }
        }
    }
}
