using System;
using System.Collections.Generic;
using System.Linq;

namespace Vicana
{
    public sealed partial class ProgressionService
    {
        public const int CardCapacity = 500;
        public readonly MetaConfig Config;
        public readonly PlayerData Data;
        private readonly Action<PlayerData> save;
        public ProgressionService(MetaConfig config, PlayerData data, Action<PlayerData> save = null)
        { Config = config; Data = data; this.save = save; }
        public void Save() => save?.Invoke(Data);
        public double RandomValue()
        {
            uint s = Data.randomState == 0 ? 1 : Data.randomState;
            s ^= s << 13; s ^= s >> 17; s ^= s << 5; Data.randomState = s;
            return s / 4294967296.0;
        }
        public CardInstance Owned(string uid) => Data.cards.First(c => c.uid == uid);
        public CardInstance[] Team => Data.team.Select(Owned).ToArray();
        public bool Equip(string uid, int position)
        {
            if (position < 0 || position >= 5 || !Data.cards.Any(c => c.uid == uid)) return false;
            int previous = Array.IndexOf(Data.team, uid);
            if (previous >= 0) Data.team[previous] = Data.team[position];
            Data.team[position] = uid; Save(); return true;
        }
        public int FreeCardSlots => Math.Max(0, CardCapacity - Data.cards.Count);
        public bool CanDeleteCard(string uid) => Data.cards.Count > Data.team.Length &&
            Array.IndexOf(Data.team, uid) < 0 && Data.cards.Any(card => card.uid == uid);

        public bool DeleteCard(string uid)
        {
            if (!CanDeleteCard(uid)) return false;
            Data.cards.RemoveAll(card => card.uid == uid);
            Save();
            return true;
        }

        public int Train(string uid, int amount)
        {
            var c = Owned(uid);
            if (amount <= 0 || c.level == Config.Cap(c)) return 0;
            int spent = Math.Min(amount, Data.wallet.experience);
            // A contribution may cross levels; anything beyond the cap is discarded.
            Data.wallet.experience -= spent; c.experience += spent;
            while (c.level < Config.Cap(c) && c.experience >= Config.Level(c).cost)
            { c.experience -= Config.Level(c).cost; c.level++; }
            if (c.level == Config.Cap(c)) c.experience = 0;
            Save(); return spent;
        }
        public bool UpgradeSkill(string uid)
        {
            var c = Owned(uid); int cost = Config.Skill(c).cost;
            if (c.skill >= 10 || Data.wallet.skill < cost) return false;
            Data.wallet.skill -= cost; c.skill++; Save(); return true;
        }
        public bool ChooseTarget(string id)
        {
            if (!string.IsNullOrEmpty(Data.target) || !Config.cards.Any(c => c.id == id && c.rarity == 2)) return false;
            Data.target = id; Data.targetPity = 0; Save(); return true;
        }
        public List<CardInstance> Draw(int count, Func<double> random = null)
        {
            if ((count != 1 && count != 10) || count > FreeCardSlots || Data.wallet.tickets + Data.wallet.tokens / Config.ticketTokens < count) return null;
            random = random ?? RandomValue;
            var result = new List<CardInstance>();
            for (int i = 0; i < count; i++)
            {
                if (Data.wallet.tickets > 0) Data.wallet.tickets--; else Data.wallet.tokens -= Config.ticketTokens;
                double roll = random(); int rarity = roll < .01 ? 2 : roll < .05 ? 1 : 0;
                bool wished = !string.IsNullOrEmpty(Data.target);
                bool targetDue = wished && Data.targetPity + 1 >= 100;
                if (targetDue || Data.ssrPity + 1 >= 50) rarity = 2;
                else if (Data.srPity + 1 >= 10) rarity = Math.Max(1, rarity);
                var pool = Config.cards.Where(c => c.rarity == rarity).ToArray();
                string id = targetDue ? Data.target : pool[Math.Min(pool.Length - 1, (int)(random() * pool.Length))].id;
                var card = new CardInstance { uid = Guid.NewGuid().ToString("N"), template = id };
                Data.cards.Add(card); result.Add(card);
                Data.srPity = rarity >= 1 ? 0 : Data.srPity + 1;
                Data.ssrPity = rarity == 2 ? 0 : Data.ssrPity + 1;
                if (wished && id == Data.target) { Data.target = ""; Data.targetPity = 0; }
                else if (wished) Data.targetPity++;
            }
            Save(); return result;
        }

        public static readonly string[] ShopNames = { "阿尔卡纳槽 +1", "阿尔卡纳槽 +1", "抽卡道具 ×10", "抽卡道具 ×15", "抽卡道具 ×20", "抽卡道具 ×5", "经验材料 ×100", "经验材料 ×150", "经验材料 ×100", "技能材料 ×10", "技能材料 ×15" , "技能材料 ×10" };
        // Purchase counters are distinct per SKU and permanent for the account.
        private static readonly int[] Prices = { 2000, 3000, 1000, 1600, 2500, 1000, 100, 150, 200, 100, 160, 200 };
        private static readonly int[] Limits = { 1, 1, 5, 5, 5, -1, 50, 50, -1, 50, 50, -1 };
        public int Price(int index) => Prices[index] / (Data.discountActive && Data.discountIndex == index ? 2 : 1);
        public int Stock(int index) => Limits[index] < 0 ? -1 : Math.Max(0, Limits[index] - Data.purchases[index]);
        public bool Buy(int index)
        {
            if (index < 0 || index >= Prices.Length || Stock(index) == 0 || Data.wallet.gold < Price(index) || index < 2 && Data.slots >= 3) return false;
            Data.wallet.gold -= Price(index); Data.purchases[index]++;
            if (index < 2) Data.slots++;
            else if (index < 6) Data.wallet.tokens += new[] { 10, 15, 20, 5 }[index - 2];
            else if (index < 9) Data.wallet.experience += new[] { 100, 150, 100 }[index - 6];
            else Data.wallet.skill += new[] { 10, 15, 10 }[index - 9];
            Save(); return true;
        }
    }
}
