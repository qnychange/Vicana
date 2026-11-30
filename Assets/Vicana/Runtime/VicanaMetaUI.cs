using System;
using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Vicana
{
    public sealed partial class VicanaGameplay
    {
        public static string ProfilePathOverride;
        public ProgressionService Profile { get; private set; }
        private BattleContext battle;
        private ProfileStore profileStore;
        private RectTransform metaPage, metaBody;
        private TMP_Text walletLabel, metaWallet, noticeLabel, rewardLabel;
        private Button arcanaRewardButton;
        private string metaTab = "TEAM", selectedCard, metaNotice = "";
        private int teamSlot, inventoryPage;
        private string cardToDelete;
        private List<CardInstance> drawResults = new List<CardInstance>();
        private readonly Color ink = new Color(.055f, .08f, .14f, .98f);
        private readonly Color pale = new Color(.65f, .77f, .87f);
        public bool IsMetaOpen => metaPage && metaPage.gameObject.activeSelf;
        private void LoadProfile()
        {
            var config = MetaConfig.Load(); profileStore = new ProfileStore(config, ProfilePathOverride);
            Profile = new ProgressionService(config, profileStore.Load(), profileStore.Save);
            selectedCard = Profile.Data.team[0];
            metaNotice = profileStore.RecoveryMessage ?? "";
        }
        private string WalletText() => $"GOLD  {Profile.Data.wallet.gold:N0}     XP  {Profile.Data.wallet.experience:N0}     SKILL  {Profile.Data.wallet.skill:N0}     TOKENS  {Profile.Data.wallet.tokens:N0}     TICKETS  {Profile.Data.wallet.tickets}";
        private void RefreshWallet()
        {
            if (walletLabel) walletLabel.text = WalletText();
            if (metaWallet) metaWallet.text = WalletText();
        }
        private void BuildMetaUI()
        {
            walletLabel = Text((RectTransform)mainMenu.transform, WalletText(), new Vector2(0, 350), new Vector2(1450, 40), 20, pale);
            metaPage = Panel(root, "Progression page", Vector2.zero, Vector2.zero, new Color(.018f, .027f, .055f, .985f)).rectTransform;
            Stretch(metaPage); metaPage.GetComponent<Image>().raycastTarget = true;
            Button(metaPage, "MAIN MENU", new Vector2(-635, 402), new Vector2(250, 48), CloseMeta);
            Text(metaPage, "C A R D S   /   A R C A N A", new Vector2(50, 402), new Vector2(900, 45), 32, Color.white);
            metaWallet = Text(metaPage, "", new Vector2(0, 351), new Vector2(1480, 35), 19, pale);
            noticeLabel = Text(metaPage, "", new Vector2(0, -414), new Vector2(1500, 45), 18, new Color(1, .83f, .46f));
            metaPage.gameObject.SetActive(false);
            rewardLabel = Text((RectTransform)overlay.transform, "", new Vector2(0, -60), new Vector2(1150, 80), 18, pale);
            arcanaRewardButton = Button((RectTransform)overlay.transform, "RECEIVE ARCANA", new Vector2(0, -208), new Vector2(360, 50), () => OpenMeta("ARCANA"));
            arcanaRewardButton.gameObject.SetActive(false);
        }
        public void OpenMeta(string tab)
        {
            if (started) BackToMainMenu();
            settingsPage.SetActive(false); songSelection.SetActive(false); mainMenu.SetActive(false);
            if (metaTab != tab) metaNotice = "";
            cardToDelete = null;
            metaTab = tab; metaPage.gameObject.SetActive(true); RefreshMeta();
        }
        public void CloseMeta()
        {
            cardToDelete = null;
            metaPage.gameObject.SetActive(false); mainMenu.SetActive(true); RefreshWallet();
        }
        private void RefreshMeta()
        {
            if (metaBody) { metaBody.gameObject.SetActive(false); Destroy(metaBody.gameObject); }
            metaBody = Panel(metaPage, "Meta content", Vector2.zero, Vector2.zero, Color.clear).rectTransform; Stretch(metaBody);
            noticeLabel.transform.SetAsLastSibling();
            RefreshWallet(); noticeLabel.text = metaNotice;
            switch (metaTab) { case "TEAM": DrawTeam(); break; case "GACHA": DrawGacha(); break; case "SHOP": DrawShop(); break; default: DrawArcana(); break; }
        }
        private void Act(Func<bool> action, string success)
        {
            metaNotice = action() ? success : "Not enough materials, already at the limit, or action unavailable.";
            RefreshMeta();
        }
        private Color RarityColor(CardInstance card) => new[] { new Color(.40f, .75f, .93f), new Color(.73f, .56f, .96f), new Color(1, .80f, .38f) }[Profile.Config.Card(card.template).rarity];
        private void Portrait(RectTransform parent, string id, Vector2 at, Vector2 size)
        {
            var image = new GameObject("Portrait " + id, typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            image.transform.SetParent(parent, false); image.rectTransform.anchoredPosition = at; image.rectTransform.sizeDelta = size;
            image.texture = Resources.Load<Texture2D>("Vicana/Cards/" + id); image.raycastTarget = false;
            if (image.texture)
            {
                float ratio = (float)image.texture.width / image.texture.height;
                image.rectTransform.sizeDelta = ratio > size.x / size.y ? new Vector2(size.x, size.x / ratio) : new Vector2(size.y * ratio, size.y);
            }
        }
        private Button CardTile(CardInstance card, Vector2 at, Vector2 size, Action click, bool highlighted = false)
        {
            var b = Button(metaBody, card.template + " " + card.uid.Substring(0, 4), at, size, () => click());
            foreach (var t in b.GetComponentsInChildren<TMP_Text>()) Destroy(t.gameObject);
            b.GetComponent<Image>().color = highlighted ? new Color(.15f, .26f, .35f) : ink;
            var p = (RectTransform)b.transform;
            Panel(p, "Rarity accent", new Vector2(0, size.y / 2 - 2), new Vector2(size.x, 4), RarityColor(card));
            Portrait(p, card.template, new Vector2(-size.x * .24f, 12), new Vector2(size.x * .46f, size.y - 40));
            var def = Profile.Config.Card(card.template);
            Text(p, def.RarityName + "  " + card.template + "\nLv " + card.level + " / " + Profile.Config.Cap(card) + "\nSkill " + card.skill + " / 10\n#" + card.uid.Substring(0, 4), new Vector2(size.x * .24f, 11), new Vector2(size.x * .48f, size.y - 34), 17, Color.white);
            if (!string.IsNullOrEmpty(def.artist))
            {
                var credit = Text(p, def.artist, new Vector2(0, -size.y / 2 + 14),
                    new Vector2(size.x - 10, 24), 14, pale);
                credit.enableAutoSizing = true;
                credit.fontSizeMin = 11;
                credit.fontSizeMax = 14;
            }
            return b;
        }
        private void DrawTeam()
        {
            if (cardToDelete != null)
            {
                DrawDeleteConfirmation();
                return;
            }

            var team = Profile.Team;
            for (int i = 0; i < 5; i++)
            {
                int slot = i;
                var tile = CardTile(team[i], new Vector2(-600 + i * 300, 235), new Vector2(276, 145), () => { teamSlot = slot; selectedCard = Profile.Data.team[slot]; RefreshMeta(); }, i == teamSlot);
                Text((RectTransform)tile.transform, i == 2 ? "3  /  CENTER" : (i + 1).ToString(), new Vector2(0, -88), new Vector2(260, 24), 16, i == teamSlot ? new Color(1, .83f, .46f) : pale);
            }
            Panel(metaBody, "Card detail", new Vector2(-540, -105), new Vector2(440, 480), ink);
            var c = Profile.Owned(selectedCard); var d = Profile.Config.Card(c.template); var level = Profile.Config.Level(c); var skill = Profile.Config.Skill(c);
            Portrait(metaBody, c.template, new Vector2(-650, -15), new Vector2(180, 240));
            Text(metaBody, d.RarityName + "  " + c.template + "\n\nLEVEL  " + c.level + " / " + Profile.Config.Cap(c) + "\nLIFE  " + level.hp + "\nPOWER  " + level.power + "\nXP  " + c.experience + " / " + level.cost + "\nSKILL  " + c.skill + " / 10", new Vector2(-435, 0), new Vector2(205, 230), 20, Color.white, TextAlignmentOptions.Left);
            var credit = Text(metaBody, "Illustration: " + d.artist + " / piapro",
                new Vector2(-540, -137), new Vector2(420, 28), 16, pale);
            credit.enableAutoSizing = true;
            credit.fontSizeMin = 12;
            credit.fontSizeMax = 16;
            string skillText = new[] { "Heal " + skill.heal + " life", "+" + (skill.scoreBonus * 100).ToString("0") + "% score for " + Profile.Config.scoreSkillSeconds + "s", "Protect Good combos for " + skill.protectSeconds.ToString("0.0") + "s" }[d.kind];
            Text(metaBody, "Every " + skill.interval + " scoring points / " + (skill.chance * 100).ToString("0") + "% chance\n" + skillText + "\nTeam life " + team.Sum(x => Profile.Config.Level(x).hp) + "  /  power " + team.Sum(x => Profile.Config.Level(x).power), new Vector2(-540, -183), new Vector2(420, 86), 18, pale);
            Button(metaBody, "XP +50", new Vector2(-680, -265), new Vector2(125, 46), () => Act(() => Profile.Train(c.uid, 50) > 0, "XP contributed. Overflow at the level cap is discarded."));
            Button(metaBody, "XP +200", new Vector2(-540, -265), new Vector2(125, 46), () => Act(() => Profile.Train(c.uid, 200) > 0, "XP contributed. Overflow at the level cap is discarded."));
            Button(metaBody, "SKILL +1", new Vector2(-400, -265), new Vector2(125, 46), () => Act(() => Profile.UpgradeSkill(c.uid), "Skill upgraded."));
            Button(metaBody, "EQUIP IN SLOT " + (teamSlot + 1), new Vector2(-608, -325), new Vector2(285, 42), () => Act(() => Profile.Equip(c.uid, teamSlot), "Team updated. An equipped instance swaps slots."));
            var delete = Button(metaBody, "DELETE", new Vector2(-388, -325), new Vector2(130, 42),
                () => { cardToDelete = c.uid; RefreshMeta(); });
            delete.interactable = Profile.CanDeleteCard(c.uid);
            Text(metaBody, "SKILL COST " + (c.skill == 10 ? "MAX" : skill.cost.ToString()) + "   /   EACH COPY IS INDEPENDENT", new Vector2(-540, -369), new Vector2(440, 28), 14, pale);
            int pages = Math.Max(1, (Profile.Data.cards.Count + 7) / 8); inventoryPage = Mathf.Clamp(inventoryPage, 0, pages - 1);
            var owned = Profile.Data.cards.Skip(inventoryPage * 8).Take(8).ToArray();
            for (int i = 0; i < owned.Length; i++)
            {
                var card = owned[i]; CardTile(card, new Vector2(-180 + i % 4 * 265, 30 - i / 4 * 223), new Vector2(245, 200), () => { selectedCard = card.uid; RefreshMeta(); }, card.uid == selectedCard);
            }
            Button(metaBody, "PREV", new Vector2(80, -345), new Vector2(150, 42), () => { inventoryPage--; RefreshMeta(); }).interactable = inventoryPage > 0;
            Text(metaBody, "CARDS  " + Profile.Data.cards.Count + "/" + ProgressionService.CardCapacity + "   •   " + (inventoryPage + 1) + "/" + pages, new Vector2(335, -345), new Vector2(320, 40), 19, pale);
            Button(metaBody, "NEXT", new Vector2(615, -345), new Vector2(150, 42), () => { inventoryPage++; RefreshMeta(); }).interactable = inventoryPage < pages - 1;
        }
        private void DrawDeleteConfirmation()
        {
            var card = Profile.Owned(cardToDelete);
            var def = Profile.Config.Card(card.template);
            Text(metaBody, $"DELETE {def.RarityName} {card.template}  #{card.uid.Substring(0, 4)}?",
                new Vector2(0, 253), new Vector2(1100, 55), 32, Color.white);
            Portrait(metaBody, card.template, new Vector2(0, 29), new Vector2(340, 340));
            Text(metaBody, $"Illustration: {def.artist} / piapro", new Vector2(0, -158), new Vector2(900, 35), 18, pale);
            Text(metaBody, $"Lv {card.level} / Skill {card.skill}     No materials will be returned.",
                new Vector2(0, -216), new Vector2(1100, 42), 24, Color.white);
            Button(metaBody, "CANCEL", new Vector2(-170, -302), new Vector2(280, 54),
                () => { cardToDelete = null; RefreshMeta(); });
            var delete = Button(metaBody, "DELETE CARD", new Vector2(170, -302), new Vector2(280, 54), ConfirmDeleteCard);
            delete.image.color = new Color(.52f, .16f, .25f);
        }

        private void ConfirmDeleteCard()
        {
            string uid = cardToDelete;
            cardToDelete = null;
            if (Profile.DeleteCard(uid))
            {
                drawResults.RemoveAll(card => card.uid == uid);
                selectedCard = Profile.Data.team[teamSlot];
                metaNotice = "Card deleted.";
            }
            RefreshMeta();
        }

        private void DrawGacha()
        {
            var data = Profile.Data;
            Text(metaBody, $"CARDS  {data.cards.Count}/{ProgressionService.CardCapacity}",
                new Vector2(596, 294), new Vector2(300, 32), 18, pale);
            Text(metaBody, "R 95%   /   SR 4%   /   SSR 1%", new Vector2(0, 294), new Vector2(1200, 42), 32, Color.white);
            Text(metaBody, "SR OR BETTER  " + data.srPity + "/10     SSR  " + data.ssrPity + "/50     WISH  " + data.targetPity + "/100", new Vector2(0, 246), new Vector2(1300, 35), 22, pale);
            Text(metaBody, string.IsNullOrEmpty(data.target) ? "OPTIONAL WISH: SELECT AN SSR BEFORE DRAWING" : "LOCKED WISH: " + data.target + "   /   Unlocks when obtained", new Vector2(0, 195), new Vector2(1400, 32), 20, new Color(1, .83f, .46f));
            var targets = Profile.Config.cards.Where(c => c.rarity == 2).ToArray();
            for (int i = 0; i < targets.Length; i++)
            {
                string id = targets[i].id;
                var b = Button(metaBody, id, new Vector2(-350 + 350 * i, 123), new Vector2(320, 84), () => Act(() => Profile.ChooseTarget(id), "Wish selected: " + id));
                Text((RectTransform)b.transform, targets[i].artist, new Vector2(0, -24), new Vector2(304, 24), 15, pale);
                b.interactable = string.IsNullOrEmpty(data.target);
                if (data.target == id) b.GetComponent<Image>().color = new Color(.45f, .33f, .12f);
            }
            for (int i = 0; i < drawResults.Count; i++)
            {
                var c = drawResults[i]; CardTile(c, new Vector2(-600 + i % 5 * 300, -25 - i / 5 * 155), new Vector2(276, 138), () => { selectedCard = c.uid; inventoryPage = Profile.Data.cards.IndexOf(c) / 8; OpenMeta("TEAM"); });
            }
            Button(metaBody, "DRAW 1  /  50", new Vector2(-220, -315), new Vector2(350, 58), () => DrawCards(1));
            Button(metaBody, "DRAW 10  /  500", new Vector2(220, -315), new Vector2(350, 58), () => DrawCards(10));
            Text(metaBody, "Illustrations from piapro. Tickets are used first. Pity carries over.", new Vector2(0, -367), new Vector2(1450, 30), 18, pale);
        }
        private void DrawCards(int count)
        {
            if (Profile.FreeCardSlots < count)
            {
                metaNotice = $"This draw needs {count} free card slots. Free up space in TEAM.";
                RefreshMeta();
                return;
            }
            var cards = Profile.Draw(count);
            if (cards == null) metaNotice = "Not enough tickets or draw tokens.";
            else { drawResults = cards; metaNotice = "Received " + cards.Count + " independent card instances."; }
            RefreshMeta();
        }
        private void DrawShop()
        {
            Text(metaBody, "PERMANENT SHOP    /    MAJOR SLOTS " + Profile.Data.slots + "/3", new Vector2(0, 297), new Vector2(1400, 40), 28, Color.white);
            for (int i = 0; i < ProgressionService.ShopNames.Length; i++)
            {
                int sku = i; var at = new Vector2(-500 + i % 3 * 500, 177 - i / 3 * 143);
                var p = Panel(metaBody, "Shop item " + i, at, new Vector2(470, 128), ink).rectTransform;
                Text(p, ProgressionService.ShopNames[i].Replace("阿尔卡纳槽", "Major slot").Replace("抽卡道具", "Draw tokens").Replace("经验材料", "XP").Replace("技能材料", "Skill materials"), new Vector2(-45, 33), new Vector2(350, 30), 22, Color.white);
                int stock = Profile.Stock(i);
                Text(p, "GOLD " + Profile.Price(i) + "   /   STOCK " + (stock < 0 ? "Unlimited" : stock.ToString()), new Vector2(-65, -14), new Vector2(320, 32), 18, pale);
                var b = Button(p, stock == 0 ? "SOLD" : "BUY", new Vector2(160, -20), new Vector2(115, 42), () => Act(() => Profile.Buy(sku), "Purchase saved permanently."));
                b.interactable = stock != 0 && Profile.Data.wallet.gold >= Profile.Price(i) && (i >= 2 || Profile.Data.slots < 3);
                if (Profile.Data.discountActive && Profile.Data.discountIndex == i) Text(p, "-50%", new Vector2(164, 34), new Vector2(120, 28), 22, new Color(1, .83f, .46f));
            }
            Text(metaBody, "Purchase limits belong to each item and never reset. Slot items can receive the Hermit's discount.", new Vector2(0, -365), new Vector2(1450, 32), 18, pale);
        }
        private void DrawArcana()
        {
            var data = Profile.Data;
            if (data.pendingReplacementId != 0)
            {
                DrawArcanaReplacement();
                return;
            }
            if (data.pendingJustice.Count > 0)
            {
                Text(metaBody, "JUSTICE   /   CHOOSE ONE MAJOR", new Vector2(0, 280), new Vector2(1400, 45), 32, Color.white);
                for (int i = 0; i < data.pendingJustice.Count; i++)
                {
                    int index = i, id = data.pendingJustice[i]; var at = new Vector2(-500 + i * 500, 30);
                    ArcanaTile(id, at, new Vector2(460, 350));
                    Button(metaBody, "CHOOSE", at + new Vector2(0, -220), new Vector2(260, 55), () => { Profile.ChooseJustice(index); metaNotice = Profile.LastArcanaMessage; RefreshMeta(); });
                }
                return;
            }
            if (data.pendingArcana.Count > 0)
            {
                Text(metaBody, "CLEAR REWARD  /  ALL CARDS ARE YOURS", new Vector2(0, 280), new Vector2(1450, 45), 32, Color.white);
                int count = data.pendingArcana.Count; float width = Math.Min(450, 1450f / count);
                for (int i = 0; i < count; i++) ArcanaTile(data.pendingArcana[i], new Vector2((i - (count - 1) / 2f) * width, 25), new Vector2(width - 20, 355));
                Button(metaBody, "RECEIVE ALL", new Vector2(0, -230), new Vector2(330, 58), () => { Profile.ClaimAllArcana(); metaNotice = Profile.LastArcanaMessage; RefreshMeta(); });
                Button(metaBody, "REROLL  /  " + data.rerolls, new Vector2(0, -310), new Vector2(300, 48), () => Act(Profile.RerollArcana, "Unclaimed Arcana rerolled.")).interactable = data.rerolls > 0 && !data.arcanaClaimStarted;
                Text(metaBody, "Matching cards extend duration. When slots are full, choose which Major to keep.", new Vector2(0, -365), new Vector2(1450, 32), 18, pale);
                return;
            }
            Text(metaBody, "ACTIVE ARCANA   /   MAJOR SLOTS " + Profile.MajorSlotsUsed + "/" + data.slots, new Vector2(0, 297), new Vector2(1450, 40), 28, Color.white);
            if (data.arcana.Count == 0) Text(metaBody, "Clear a song to receive 3 Arcana, including at least one Major.\nUses are deducted once when an attempt begins.", new Vector2(0, 50), new Vector2(1400, 150), 28, pale);
            // At most 3 Majors + 40 distinct Minors; use a masked scroll area on touch screens.
            var viewport = Panel(metaBody, "Arcana scroll", new Vector2(0, -20), new Vector2(1480, 560), Color.clear).rectTransform;
            viewport.gameObject.AddComponent<RectMask2D>();
            var content = Panel(viewport, "Arcana list", Vector2.zero, new Vector2(1480, Math.Max(560, (data.arcana.Count + 2) / 3 * 180)), Color.clear).rectTransform;
            content.anchorMin = content.anchorMax = new Vector2(.5f, 1); content.pivot = new Vector2(.5f, 1); content.anchoredPosition = Vector2.zero;
            var scroll = viewport.gameObject.AddComponent<ScrollRect>(); scroll.viewport = viewport; scroll.content = content; scroll.horizontal = false; scroll.movementType = ScrollRect.MovementType.Clamped;
            viewport.GetComponent<Image>().raycastTarget = true;
            for (int i = 0; i < data.arcana.Count; i++)
            {
                var a = data.arcana[i]; var p = Panel(content, ArcanaCatalog.Name(a.id), new Vector2(-490 + i % 3 * 490, -90 - i / 3 * 180), new Vector2(470, 164), ink).rectTransform;
                p.anchorMin = p.anchorMax = new Vector2(.5f, 1);
                Text(p, ArcanaCatalog.Name(a.id), new Vector2(0, 54), new Vector2(445, 35), 24, a.id < 22 ? new Color(1, .83f, .46f) : pale);
                var desc = Text(p, ArcanaCatalog.Description(a.id), new Vector2(0, 5), new Vector2(430, 65), 17, pale); desc.enableWordWrapping = true;
                Text(p, a.remaining + " SONGS" + (a.id == 5 || a.id == 7 ? "   /   " + a.charges + " CHARGES" : ""), new Vector2(-50, -54), new Vector2(330, 30), 17, Color.white);
                int id = a.id; Button(p, "DROP", new Vector2(175, -53), new Vector2(90, 32), () => Act(() => Profile.DiscardArcana(id), "Arcana discarded."));
            }
            Text(metaBody, "Minor Arcana take no slots. Drag to scroll. Duplicate cards extend uses; their strength does not stack.", new Vector2(0, -365), new Vector2(1480, 32), 18, pale);
        }
        private void DrawArcanaReplacement()
        {
            int incoming = Profile.Data.pendingReplacementId;
            Text(metaBody, "MAJOR SLOTS FULL", new Vector2(0, 280), new Vector2(1300, 48), 36, Color.white);
            ArcanaTile(incoming, new Vector2(-505, 25), new Vector2(385, 355));
            Text(metaBody, "NEW ARCANA", new Vector2(-505, 225), new Vector2(385, 32), 20, pale);
            var current = Profile.Data.arcana.Where(a => a.id < 22).ToArray();
            for (int i = 0; i < current.Length; i++)
            {
                int oldId = current[i].id;
                float y = 158 - i * 140;
                var tile = Panel(metaBody, "Replace " + ArcanaCatalog.Name(oldId),
                    new Vector2(195, y), new Vector2(870, 122), ink).rectTransform;
                Text(tile, $"{ArcanaCatalog.Name(oldId)}  ·  {current[i].remaining} left",
                    new Vector2(-158, 27), new Vector2(500, 35), 23, Color.white, TextAlignmentOptions.Left);
                var desc = Text(tile, ArcanaCatalog.Description(oldId), new Vector2(-158, -22),
                    new Vector2(500, 60), 17, pale, TextAlignmentOptions.Left);
                desc.enableWordWrapping = true;
                Button(tile, "REPLACE", new Vector2(274, 0), new Vector2(220, 54), () => FinishArcanaReplacement(oldId));
            }
            Button(metaBody, "KEEP CURRENT ARCANA", new Vector2(0, -295), new Vector2(410, 58),
                () => FinishArcanaReplacement(null));
        }

        private void FinishArcanaReplacement(int? oldId)
        {
            if (Profile.ResolveArcanaReplacement(oldId))
            {
                string outcome = Profile.LastArcanaMessage;
                Profile.ClaimAllArcana();
                metaNotice = outcome;
            }
            RefreshMeta();
        }

        private void ArcanaTile(int id, Vector2 at, Vector2 size)
        {
            var p = Panel(metaBody, "Reward " + ArcanaCatalog.Name(id), at, size, ink).rectTransform;
            Panel(p, "Card accent", new Vector2(0, size.y / 2 - 2), new Vector2(size.x, 4), id < 22 ? new Color(1, .83f, .46f) : KindColor(NoteKind.Tap));
            Text(p, id < 22 ? "MAJOR" : "MINOR", new Vector2(0, 115), new Vector2(size.x - 20, 35), 18, pale);
            Text(p, ArcanaCatalog.Name(id), new Vector2(0, 48), new Vector2(size.x - 25, 85), 30, Color.white).enableWordWrapping = true;
            Text(p, ArcanaCatalog.Description(id), new Vector2(0, -65), new Vector2(size.x - 32, 125), 19, pale).enableWordWrapping = true;
        }
    }
}
