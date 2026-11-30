# Vicana five lane prototype

Open `Assets/Scenes/vicana_5k.unity` and enter Unity Play mode. The main menu has
PLAY and SETTINGS buttons; PLAY enters gameplay and starts the countdown. No song or
judgement runs while waiting on the menu. The scene uses `VicanaGameplay`
with the RGS `SongItem` chart format. The previous physics-based RhythmCore prefab
is retained inactive. Other RGS demo scenes retain their original behavior.

## Controls and rules

- Keyboard: A / S / D / F / G. For Flick, hold the lane and press any arrow key.
- Mouse / touchscreen: press a lane; drag in any direction for Flick. A held
  contact can move between lanes. Hold requires continuous contact in its lane.
- Tap and Hold are sky blue, Flick red, Catch pale yellow. Each note occupies one lane.
- The playfield is 840 design pixels wide (five 168-pixel lanes); side HUD text is compact.
  Note visuals and mouse/touch hit areas use the same lane width.
- Perfect <= 50 ms; Great <= 100 ms; Good <= 150 ms; Bad <= 200 ms; later is Miss.
  Boundary values belong to the better judgement. Early and late are symmetric
  except Catch: contact can start 50 ms early. Catch is Perfect within ±50 ms,
  with Great/Good/Bad available for later contacts through +200 ms.
- Hold grades its initial press, shows feedback immediately, and scores/counts once
  at completion. Releasing more than 50 ms before its end causes one Miss. No tail Flick.
- Life starts at 1000. Bad loses 20; Miss loses 50; zero ends the run. Good/Bad/Miss
  break combo. Fixed base scores are 100/80/60/20/0, with the design's combo bonus.
- Success and failure screens have BACK TO THE MAIN MENU alongside Restart. Returning
  stops all audio, clears the run and notes, and leaves only the PLAY menu active.
- Esc pauses/resumes; R retries from the pause/result screen. Losing application focus
  pauses play. Restart resets notes, stats, audio, gestures and scheduled start time.
- The component exposes approach time, input offset in milliseconds, and audio levels.
  Scroll speed never changes the judgement windows. This prototype plays at 1x speed.

## Settings and Android builds

SETTINGS offers independent music/effects volume levels from 0 to 10, and note speed
from 0.0 to 10.0 in 0.1 steps. Defaults are 10 / 10 / 6.0. Volume 10 preserves the
existing Inspector audio mix, rather than raising both AudioSources to full scale.
The approach-time multiplier is now `2^((6 - speed * 10/7.5)/3)`: new 7.5
is exactly the old 10.0, 0 retains the slow endpoint, and 10 is the faster maximum.
The 0.1 steps and default dial value 6.0 remain. At the usual base approachSeconds=2,
new 7.5 takes about 0.794s from entry to line; new 10 takes about 0.367s. Judgement windows and song
playback speed remain unchanged. Settings are saved with PlayerPrefs when leaving
Settings or suspending/quitting the application.

Flick notes have a light upward triangle above the middle of the note. The symbol
indicates a swipe; any swipe direction still works.

Tools > Vicana > Configure Android and Icons applies IL2CPP, ARMv7 + ARM64, explicit
Target SDK 35, version code >= 2, and the moon icons for default/PC/Android (legacy,
round and adaptive). The existing application ID is retained. Minimum SDK stays 22.
Tools > Vicana > Build Android APK writes `Builds/Android/Vicana-arm64.apk`.
Tools > Vicana > Build Windows x64 writes `Builds/Windows/Vicana.exe`. Keep the
entire Windows output folder together when moving the game. To build manually in
File > Build Settings, select Windows x86_64 and clear Create Visual Studio Solution.
The previously supplied APK was already target SDK 35, but contained only ARMv7
native libraries. Its 64-bit compatibility problem comes from the architecture and
Mono build, not an old target SDK. Updating Player settings does not alter that old
APK; testers must install the newly rebuilt package.

## Chart editing

Song 6 uses a 292 BPM editor grid with a 0.167 second grid offset. A 0.25 beat
step places an original 146 BPM thirty-second note. The sequencer expands to
cover the full clip. Regenerate only the Song 6 draft with
`Tools/Vicana/generate-charts.py --song 6` if needed.


Double-click an RGS SongItem, or use Tools > Rhythm Game > Sequence Editor.
Select five tracks (C/D/E/F/G) and one of Tap / Hold / Flick / Catch. The four types
are stored in MIDI octaves 4/5/6/7 respectively, preserving the RGS import/export
format. To create a Hold, select Hold, click a START cell, then click a later END
cell in the same lane. The editor automatically fills the HOLD body and calculates
its duration. Beat Length selection has been removed. Esc cancels a pending START
without changing the chart. Click START at an existing Hold's start and choose a new
END to resize it. Right-click any part of a Hold to remove the whole span. Placement
that overlaps another note in the same lane is rejected. Other note types retain
click-to-place/change/remove behavior. Completed edits support Undo/Redo.
Falling notes use colored rectangles without type text.
The original `TsukiEASY` is preserved; `TsukiPrototype` demonstrates all four types.

## Validation

Tools > Vicana > Run Rhythm Tests runs the EditMode test assembly. Tests cover time
window boundaries, combo/score/life, Catch pre-hold and late contact, Flick separation,
Hold completion/release, failure, fresh-session state and chart copying.

Run-time UI is assembled under `Vicana Interface` in Play mode. The failure/result
screen currently uses English UI labels with the downloaded Rajdhani font.
No card, growth, gacha, Arcana or persistence systems are connected.

## Downloaded asset sources

- Application icon: **Moon** by **Lorc**, Game-icons.net, **CC BY 3.0**.
  https://game-icons.net/1x1/lorc/moon.html
  The original black/white PNG is used unchanged for PC and legacy Android icons.
  Adaptive layers are rendered from the downloaded SVG, with the foreground scaled
  into the adaptive safe area. See `ThirdParty/Moon-Credits.txt` and the license.
  An attribution is also shown in Settings.

- Background: **A sky full of stars**, NGC 4833, credit **ESA/Hubble and NASA**.
  https://esahubble.org/images/potw1631a/
  Original download: https://cdn.esahubble.org/archives/images/screen/potw1631a.jpg
  Usage: https://esahubble.org/copyright/ (CC BY 4.0 unless otherwise indicated).
  The original JPEG is unmodified; the UI tints/darkens it and scales it to the screen.
  Background credit is also visible in the game.
- Font: **Rajdhani SemiBold**, Google Fonts, SIL Open Font License 1.1.
  https://github.com/google/fonts/tree/main/ofl/rajdhani
  License: `ThirdParty/Rajdhani-OFL.txt`.
- Drums: **Roland TR-808 Sound Sample Set**, Michael Fischer / Technopolis,
  tidalcycles/sounds-tr808-fischer, **CC0 1.0**.
  https://github.com/tidalcycles/sounds-tr808-fischer
  Tap: mt8/MT50.WAV; Hold: lt8/LT50.WAV; Flick: ht8/HT50.WAV; Catch: rs8/RS.WAV.
  Playback pitch varies by judgement (better results sound brighter) and slightly
  by lane; Miss is silent. License: `ThirdParty/TR808-CC0.txt`.

The existing Guiano song is the user's original project material; it is not part
of the newly downloaded asset licenses above.

## Perspective UI (2026-11-28)

The five lanes converge toward the top. The judgement line is 1240 reference
pixels wide (248 per lane). Touches use a broad lower band, including the area
below the line. Timing windows remain unchanged. Hold ribbons use the same
projection as their heads. Live HUD shows score/combo/life/song/progress only;
grade totals appear in TRACK FAILED / TRACK COMPLETE. Pause offers a main-menu
return. Finishing freezes the song timeline and stops music and effect voices.

### Export Android manually

1. Exit Play mode and save the project.
2. Select Tools > Vicana > Configure Android and Icons.
3. Select Tools > Vicana > Build Android APK.
4. Wait for Unity to complete. Output: Builds/Android/Vicana-arm64.apk.
   This command builds the vicana_5k scene with IL2CPP, ARM64 + ARMv7 and API 35.
   The output replaces the prior APK at that path; copy it elsewhere first if needed.

For a custom output location, use File > Build Settings > Android, include only
Assets/Scenes/vicana_5k.unity in Scenes In Build, disable Build App Bundle for APK,
then click Build and select a filename. Keep IL2CPP and ARM64 enabled in Player
Settings > Other Settings. No APK was generated for this UI update.

### Perspective-style note motion

All note kinds and Hold endpoints share a normalized perspective-style curve:
p(u) = 0.65u / (1 - 0.35u), where u runs from 0 at entry to 1 at judgement.
At a two-second effective approach (before changing the speed dial), entry speed is 178.75 and arrival speed about
423.08 design pixels/second. Acceleration increases toward the line. Notes and
Flick arrows scale uniformly in width and thickness using the lane depth scale.
Chart timing, travel duration, speed settings and judgement windows are unchanged.
A quadratic continuation below the line matches position, speed and acceleration,
avoiding a stop or slowdown and avoiding a denominator singularity. Before entry,
a tangent extension keeps distant future notes outside the visible track.
Stronger perspective necessarily expands gaps; this replaces the earlier 8.34%
spacing bound. Visible pairs remain ordered, with a theoretical gap-growth bound
of 1 / 0.65^2 (about 2.367) over their shared visible travel.

Research reference (concept only, no source code copied):
https://github.com/Next-SEKAI/sonolus-next-sekai-engine/blob/master/sekai/lib/layout.py
Unity perspective background:
https://learn.unity.com/tutorial/working-with-unity-cameras-questions?version=2019.4
The curve strength is tuned for Vicana, not a claim about the original commercial
games' private implementation. No APK was generated for this change.

## Song library and generated difficulty drafts

Metadata source: the design folder's 乐曲.xlsx (Sheet1, rows 2–7).
PLAY opens a six-cover selection page. Choose a song, choose EASY/NORMAL/HARD
(highlighted), then START. Name/author/vocalist update in the lower detail area.
The difficulty ratings are the spreadsheet's values; automated generation does
not certify that the playable difficulty matches those ratings.

Charts: Assets/Vicana/Library/Charts/Song{1..6}_{EASY,NORMAL,HARD}.asset.
Exception: Moon HARD 10 is still referenced at Assets/Songs/TsukiPrototype.asset.
All 18 current charts were redesigned for two-thumb, no-crossing play. The original
Moon HARD and all other prior assets are backed up outside Assets in Backups/Vicana.
Song2–Song6.asset remain untouched legacy/manual files outside the active catalog.

The new audio-aware authoring tool is Tools/Vicana/generate-charts.py, with the
hand-routing/phrase design in chart_design.py. It uses the prior metadata (BPM and
ratings are unchanged), PCM audio onset/RMS/bass/treble cues, phrase intensity,
and hand availability. EASY/NORMAL preserve the rhythmic backbone; beginner
simplicity takes priority over the old fixed 50%/25% deletion ratios.

No-crossing model: left hand lanes 1–3; right hand lanes 3–5. Center lane is
exclusive, with a 180ms handoff margin. Each hand can own only one contact at a
time, including an entire Hold plus release recovery, Flick recovery and Catch
pre-contact. Minimum travel time scales with lane distance and difficulty.
Doubles require one note per hand; no forced third touch, hold-hand jack, or
cross-center reach is allowed. The authoring manifest stores hand=0/1 per note.
A route is a suggested non-crossing solution; the game does not police hands.

Normal Import Six Song Library only updates catalog/metadata and preserves notes.
Apply Redesigned No Crossing Charts explicitly backs up the current saved assets
(including pending sequencer edits) and replaces the 18 active charts. Do not run
Apply again after hand-editing unless deliberately restoring the generated draft.
File names/GUIDs and song-selection references are preserved. No APK generated.

Validation: Tools/Vicana/test_chart_design.py tests the hand audit with invalid
fixtures (crossing, third contact, center collision, occupied hold/flick, and
insufficient post-Hold travel). Unity ChartHandRouteTests checks all 18 real saved
assets against the hand plan, verifies hand routes, and perfect-autoplays every
chart through RhythmSession. Report: Logs/Vicana/NoCrossing-Report.md.

Sources for musical selection, difficulty progression and avoiding excessive
jack/hold shielding (keyboard rules are adapted, not copied as mobile rules):
https://osu.ppy.sh/wiki/en/Ranking_criteria/osu!mania
https://osu.ppy.sh/wiki/en/Guides/osu!mania_mapping_guide
These are still audio-assisted editable drafts: actual music transcription and
difficulty calibration need human touch playtesting, beyond structural validation.

Input hit areas follow the same projected lane edges as the track. X coordinates
are divided by depth scale before lane selection. The touch band extends both
above and below the judgement line (field y -420 through -25, line at -275).
Timing windows and actual input timestamps are unchanged.

Backgrounds remain 1600x900 crops, 480x270 thumbnails; gameplay brightness -60%.
Japanese display uses Noto Sans JP (SIL OFL, ThirdParty/NotoSansJP-OFL.txt).

## 养成与抽卡系统（2026-11-29）

打开 `Assets/Scenes/vicana_5k.unity` 后进入 Play 模式。主菜单新增 TEAM、GACHA、SHOP、ARCANA，沿用现有的英文 UI。

- TEAM：五人编队、独立副本收藏、分次投入 50/200 经验、技能升级。收藏上限 500 张，未上阵的卡可确认后删除，删除不返还材料。单抽和十连分别需要 1 和 10 个空位。卡牌详情与抽卡结果显示 piapro 画师署名。先选上方槽位，再选收藏卡并点击 EQUIP；交换已上阵的同一实例会交换位置。同名不同副本和不同稀有度可以同时上阵。C 位目前无额外加成。
- 初始赠送五张独立的 C1001，生命与综合力按表相加，初始生命为 500。等级上限 R40 / SR60 / SSR80，技能上限 10。经验材料不消耗金币；到达满级后，当前投入的溢出经验直接丢弃，不返还。
- GACHA：单抽/十连、抽卡券优先、R95% / SR4% / SSR1%。保底按未出货次数累计，10 抽 SR 及以上、50 抽 SSR、指定 SSR 100 抽。冲突时优先指定 SSR，其次 SSR，再次 SR 及以上；获得 SSR 会满足 SR 保底。已指定目标在获得前锁定，获得后可以重新指定。
- SHOP：设计文档中的 12 个商品，每个商品独立记录账号永久限购次数，商店不刷新。初始 1 个大阿尔卡纳槽，最多 3 个；小阿尔卡纳不占槽。
- ARCANA：通关后领取全部 3 张卡，并保证至少 1 张大牌；同名效果强度不叠加，剩余歌曲数相加。槽位满时可用新牌替换任意一张已生效大牌，或保留现有牌。选歌页可查看下一局生效的牌和剩余次数。愚者、正义立即执行且不占槽。正义提供 3 张不同的大牌选择。有效卡可在开局前主动 DROP。
- 所有 22 张大牌和 40 张小牌已接入。每次开局将有效牌使用次数扣 1，快照仍作用于最后一次歌曲；失败、重开、暂停退出不返还，原局暂停后继续不重复扣。恢复正常后剩余护盾/屏障次数会保存。
- 结算显示分数、最高 Combo、剩余生命评级和奖励。Hold 首尾各算一次，双压按两个判定点计算，Miss 也计入技能触发计数。S 分数目标按难度为 EASY/NORMAL 的 250 × 总判定点数及 HARD 的 350 × 总判定点数，HARD 可用 hardScorePerPointForS 调整。初始卡队需通过养成提升综合力。首次达到某档位时补发该档及以下尚未领取的奖励，并按歌曲与难度永久记录，首通奖励不套难度加成。
- 技能在当前判定计分/扣血后触发，第 N 个判定触发的技能影响后续判定。致命扣血立即结束，不能被同点回血救回。加分技能持续时间配置为用户确认的 5 秒，同一卡再次触发刷新时间，不同上阵实例的加分比例相加。

运行时数据位于 `Assets/Vicana/Resources/Vicana/MetaConfig.json`，由两份 XLSX 精确导入（不修改源文件）。后续修改表格后，可以运行 `Tools/Vicana/import-progression.py`（依赖 openpyxl）重新导入。满等级行与技能 10 级行的升级消耗强制为 0。`scoreSkillSeconds`、`belowCBaseMultiplier`、`devilDamage` 可直接调节；重新导入时保留前两项及恶魔扣血配置。卡牌插图已复制至 Resources/Vicana/Cards，保留原图比例，导入上限 1024。

本版暂定口径（后续可调整）：

- 低于 C 的基础奖励系数为 0.5，仍叠加难度与其他已达标评级加成。
- 失败/中途退出不发通关奖励或阿尔卡纳；已经在开局扣除的次数不退还。
- 恶魔对 Great/Good 每次扣 2 生命；一张抽卡券抵一次单抽（50 抽卡道具）；同稀有度角色等概率。
- 隐者在永久商店中随机选定一个仍可购买的商品打五折，包含槽位商品，不刷新库存；最后一首成功结算后仍可使用该折扣，直到下一次开局。
- 节制在基础 3 张奖励之外额外提供 1 张与奖励中其他大牌不同的大牌；结算时空余槽位不足 2 个时只给基础奖励。命运之轮额外加 1 张普通随机奖励，两者可共存。
- 审判在领取开始前允许把本次整组阿尔卡纳重抽一次，重抽后仍保证至少一张大牌；开始领取后不能重抽。
- 太阳解除月亮的隐藏判定/生命与静音负面效果，月亮的重复首通奖励保留；重复首通奖励按本次实际达到的分数和最高 Combo 档位计算。首通与额外固定奖励均不受常规材料加成影响。

本地存档使用 `Application.persistentDataPath/vicana-profile-v1.json`，写入临时文件后替换并保留 `.bak`。保存卡牌实例/经验、编队、钱包、保底、商店限购、活跃阿尔卡纳、待领取卡牌及首次评级记录。损坏时尝试备份，主/备份均不可读时保留文件并报错，避免悄悄重置。开局和结算保存，并在应用暂停/退出时保存。重复结算与已重开旧局的结算会被拒绝。

验证：`Tools/Vicana/Run Rhythm Tests` 运行规则、存档、手部路线等测试；`Tools/Vicana/Run Gameplay Smoke Check` 用独立临时存档检查实际按钮流程并输出界面截图至 Logs/Vicana，不修改玩家养成存档。测试中的资源注入只发生于隔离的测试存档，正常游戏不包含资源赠送调试按钮。没有生成新的 APK；原 Android 导出配置继续使用 IL2CPP / ARM64。


## 项目改名后的 Android 构建修复（2026-11-29）

项目目录目前为 `D:/UnityFolder/vicana`。此前 Android 构建在 Compile scripts 阶段失败，具体原因是 Bee 缓存仍引用旧目录 `D:/UnityFolder/vicanaprototype/Library/Bee/artifacts/1300b0aP.dag/Vicana.Runtime.dll.mvfrm`。该错误是缓存中的绝对路径失效，不是卡牌系统的 C# 语法错误。

本次在关闭 Unity 后，将 Library 下的 Bee、BuildPlayerData、PlayerDataCache 移入 Backups/BuildRepair-*，让 Unity 按新路径重建；没有删除源资源或修改应用 ID、玩家存档路径。

- `Tools > Vicana > Build Android APK`：首次构建或检测到项目路径变化时自动使用 CleanBuildCache；成功后在 Library 中记录路径，后续恢复增量构建。
- `Tools > Vicana > Build Android APK (Clean Cache)`：手动执行一次干净构建，输出仍为 Builds/Android/Vicana-arm64.apk。
- `Tools > Vicana > Validate Android Scripts (No APK)`：只编译 Android 玩家脚本，不生成安装包，结果写入 Logs/Vicana/Android-script-validation.txt；不等于完整 APK 打包或真机测试。
- Android-build.txt 现在包括实际项目路径、构建选项和构建步骤的详细错误，避免只报告错误数量。

以后移动/改名项目时先保存并关闭 Unity，再从 Unity Hub 打开新位置；不需要把文件夹改回旧名字。应用显示名称与 Android application ID 不等于文件夹名，本次保留原值以免把已有安装或本地进度当成另一个应用。
