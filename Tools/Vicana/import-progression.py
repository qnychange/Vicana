"""Read the design workbooks without modifying them; regenerate Unity's runtime config."""
import argparse
import json
from pathlib import Path
from openpyxl import load_workbook


def convert(design: Path, project: Path):
    stats = []
    for rarity, sheet in enumerate(load_workbook(design / "角色数值配置表.xlsx", data_only=True)):
        levels = [{"hp": int(row[1]), "power": int(row[2]), "cost": int(row[3] or 0)}
                  for row in list(sheet.values)[1:] if isinstance(row[0], (int, float))]
        levels[-1]["cost"] = 0
        stats.append({"rarity": rarity, "levels": levels})
    cards = []
    for rarity, sheet in enumerate(load_workbook(design / "角色技能配置表.xlsx", data_only=True)):
        grouped = {}
        for row in list(sheet.values)[1:]:
            if not isinstance(row[0], str) or not row[0].startswith("C"):
                continue
            grouped.setdefault(row[0], []).append(row)
        for card_id, rows in grouped.items():
            rows.sort(key=lambda row: row[1])
            skills = [{"cost": int(row[2] or 0) if row[1] < 10 else 0,
                       "interval": int(row[3] or 0), "comboInterval": int(row[4] or 0),
                       "chance": float(row[5] or 0), "heal": int(row[6] or 0),
                       "scoreBonus": float(row[7] or 0), "protectSeconds": float(row[8] or 0)} for row in rows]
            if len(skills) != 10:
                raise ValueError(f"{card_id}: expected 10 skill levels")
            kind = 0 if skills[0]["heal"] else 1 if skills[0]["scoreBonus"] else 2
            cards.append({"id": card_id, "rarity": rarity, "kind": kind, "skills": skills})
    target = project / "Assets/Vicana/Resources/Vicana/MetaConfig.json"
    # Preserve deliberate tuning of values which do not exist in the workbooks.
    previous = json.loads(target.read_text(encoding="utf-8")) if target.exists() else {}
    artists = {card["id"]: card.get("artist", "") for card in previous.get("cards", [])}
    for card in cards:
        card["artist"] = artists.get(card["id"], "")
    result = {"stats": stats, "cards": cards,
              "hardScorePerPointForS": previous.get("hardScorePerPointForS", 350),
              "scoreSkillSeconds": previous.get("scoreSkillSeconds", 5),
              "belowCBaseMultiplier": previous.get("belowCBaseMultiplier", .5),
              "devilDamage": previous.get("devilDamage", 2), "ticketTokens": 50}
    target.write_text(json.dumps(result, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
    print(f"Imported {len(stats)} rarity tables and {len(cards)} card definitions: {target}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--design", type=Path, default=Path(r"C:\Users\Administrator\Desktop\游戏策划\音游设计-Vicana"))
    parser.add_argument("--project", type=Path, default=Path(__file__).resolve().parents[2])
    args = parser.parse_args()
    convert(args.design, args.project)
