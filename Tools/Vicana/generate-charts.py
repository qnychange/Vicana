"""Generate reviewed-by-constraints drafts; apply explicitly through Unity's menu."""
import argparse
import json
import shutil
from datetime import datetime
from pathlib import Path

from chart_design import MODES, analyse_audio, arrange, audit, make_events, simplify

ROOT = Path(__file__).resolve().parents[2]
MANIFEST = ROOT / 'Assets/Vicana/Editor/Data/ChartDrafts.json'


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--song", type=int, choices=range(1, 7), help="Regenerate only this song.")
    args = parser.parse_args()
    old = json.loads(MANIFEST.read_text(encoding='utf-8'))
    backup = ROOT / 'Backups/Vicana' / ('before-no-crossing-' + datetime.now().strftime('%Y%m%d-%H%M%S'))
    backup.mkdir(parents=True, exist_ok=False)
    paths = [MANIFEST, ROOT/'Assets/Songs/TsukiPrototype.asset',
             ROOT/'Assets/Vicana/Resources/Vicana/SongLibrary.asset']
    paths += list((ROOT/'Assets/Vicana/Library/Charts').glob('*.asset'))
    if args.song:
        paths = [MANIFEST] + list((ROOT/'Assets/Vicana/Library/Charts').glob(f'Song{args.song}_*.asset'))
        if args.song == 1:
            paths.append(ROOT/'Assets/Songs/TsukiPrototype.asset')
    for path in paths:
        relative = path.relative_to(ROOT)
        target = backup/relative
        target.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(path, target)
        if Path(str(path)+'.meta').exists():
            shutil.copy2(str(path)+'.meta', str(target)+'.meta')
    (ROOT/'Logs/Vicana/redesign-backup-path.txt').write_text(str(backup), encoding='utf-8')
    songs, report = [], []
    for i, original in enumerate(old['songs'], 1):
        if args.song and args.song != i:
            songs.append(original)
            continue
        music_bpm = 146 if i == 6 else original['bpm']
        subdivisions = 8 if i == 6 else 4
        audio = analyse_audio(ROOT/f'Assets/Vicana/Library/Audio/Song{i}.wav', music_bpm)
        events = make_events(audio, original['levels'][2], subdivisions)
        song = {k: original[k] for k in ('title', 'author', 'singer', 'bpm', 'levels')}
        song.update(phase=audio['phase'], duration=audio['duration'])
        if i == 6:
            song.update(bpm=music_bpm * 2, musicBpm=music_bpm, gridOffset=audio['phase'])
        for mode in MODES:
            level = original['levels'][MODES.index(mode)]
            reduced = simplify(events, mode, level, audio['beat'], subdivisions)
            notes = arrange(reduced, mode, level, audio['beat'])
            if i == 6:
                editor_beat = 60 / song['bpm']
                for note in notes:
                    note['beatIndex'] = round((note['time'] - song['gridOffset']) / editor_beat * 4) / 4
                    note['beatLengthIndex'] = round(note['noteLength'] / editor_beat * 4) / 4
                times = sorted({note['time'] for note in notes})
                fast_pairs = sum(abs((b - a) - editor_beat / 4) < 2e-6 for a, b in zip(times, times[1:]))
                print(f'Song 6 {mode}: {len(notes)} notes / {fast_pairs} original 32nd intervals', flush=True)
                if mode == 'hard':
                    assert fast_pairs >= 20, 'Missing the requested HARD 32nd-note patterns'
            stats = audit(notes, mode, audio['duration'])
            song[mode] = notes
            report.append(dict(song=i, title=song['title'], difficulty=mode,
                               level=level, phase=song['phase'], **stats))
        assert len(song['easy']) < len(song['normal']) < len(song['hard'])
        songs.append(song)
        print(f'Song {i}: ' + '/'.join(str(len(song[m])) for m in MODES), flush=True)
    result = dict(designVersion=2, handModel='left:0..2;right:2..4;exclusive-center;two-contacts', songs=songs)
    MANIFEST.write_text(json.dumps(result, ensure_ascii=False, indent=2), encoding='utf-8')
    audit_path = ROOT/'Logs/Vicana/NoCrossing-audit.json'
    if args.song and audit_path.exists():
        existing = json.loads(audit_path.read_text(encoding='utf-8'))
        report = [item for item in existing if item['song'] != args.song] + report
        report.sort(key=lambda item: (item['song'], MODES.index(item['difficulty'])))
    audit_path.write_text(json.dumps(report, ensure_ascii=False, indent=2), encoding='utf-8')
    if args.song:
        return
    lines = ['# 5K 双手不交叉谱面重设计', '', '已重做 6 首歌曲 × 3 难度。原谱备份：`'+str(backup)+'`。', '',
             '## 设计依据', '',
             '- 按音乐声音取音，密度随段落强弱变化；减少快速同轨连打，长按释放后预留抬手时间。',
             '- EASY 以慢速主拍和单键为主；NORMAL 保留主拍、部分半拍与少量双押；HARD 才使用音频支持的短十六分段落与重音双押。',
             '- 不强制旧版删键比例：以节奏骨架、入门手序和可操作性优先。',
             '- 参考：[osu!mania 制谱准则](https://osu.ppy.sh/wiki/en/Ranking_criteria/osu!mania)、[制谱指南](https://osu.ppy.sh/wiki/en/Guides/osu!mania_mapping_guide)。',
             '键盘制谱规则仅用作取音/难度展开参考，以下双手约束是为 Vicana 触屏自定的更严格限制。', '',
             '## 不交叉的可验证手序', '',
             '- 左手只去第 1–3 轨，右手只去第 3–5 轨。第 3 轨独占并有 180ms 交接间隔。',
             '- 同时最多两触点；双押必由两只手完成。Hold 占用整只手，尾部另预留 140–240ms；Flick 预留滑动恢复时间；Catch 预留提前接触时间。',
             '- 每次移动按距离留出换轨时间；两手的运动范围不会互相越过。手序写在 manifest 的 hand 字段（0=左，1=右）。',
             '- 独立审核扫描每个接触区间，而不仅比较同一时刻的 note 数量。18 份谱面均通过交叉/中心抢占/手占用/重复键/时间范围检查。', '',
             '| 歌曲 | 难度 | 定级 | 音符 | 左/右 | 双押 | 平均NPS |', '|---|---|---:|---:|---|---:|---:|']
    for r in report:
        lines.append(f"|{r['title']}|{r['difficulty'].upper()}|{r['level']}|{r['notes']}|{r['left']}/{r['right']}|{r['chords']}|{r['average_nps']}|")
    lines += ['', '## 验证边界', '', '这是结合音频分析、段落密度和明确手序生成的可编辑谱面。算法通过不交叉与可操作性检查，并不等于真人已经全曲试听校对；实际定级与主旋律取音仍需触屏试玩反馈。现有评级保持工作簿数值。']
    (ROOT/'Logs/Vicana/NoCrossing-Report.md').write_text('\n'.join(lines), encoding='utf-8')


if __name__ == '__main__':
    main()
