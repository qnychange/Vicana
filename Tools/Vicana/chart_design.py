"""Audio-aware 5-lane/two-thumb authoring, with independently auditable hand routes.

This is an authoring tool, not a runtime generator. All times are song seconds.
"""
import itertools
import math
import wave
from collections import Counter

import numpy as np

LANES = [0, 2, 4, 5, 7]
MODES = ("easy", "normal", "hard")


def movement_gap(mode, distance):
    # Per-hand recovery time, not the interval between alternating hands.
    base, step = {"easy": (.28, .065), "normal": (.17, .045), "hard": (.105, .035)}[mode]
    return base + step * distance


def contact_window(note, mode):
    kind = note["noteOctave"]
    prep = .070 if kind == 7 else .025 if kind == 6 else 0
    recovery = ({"easy": .24, "normal": .18, "hard": .14}[mode] if kind == 5
                else .14 if kind == 6 else .05 if kind == 7 else 0)
    return note["time"] - prep, note["time"] + note["noteLength"] + recovery


def analyse_audio(path, bpm):
    with wave.open(str(path)) as audio:
        assert audio.getsampwidth() == 2 and audio.getcomptype() == "NONE"
        rate = audio.getframerate()
        duration = audio.getnframes() / rate
        samples = np.frombuffer(audio.readframes(audio.getnframes()), dtype="<i2")
        mono = samples.reshape(-1, audio.getnchannels()).astype(np.float32).mean(axis=1)[::4] / 32768
    rate /= 4
    hop, window = 128, 1024
    frames = np.lib.stride_tricks.sliding_window_view(mono, window)[::hop]
    rms = np.sqrt(np.mean(frames ** 2, axis=1))
    flux, bass, treble, pitch = [], [], [], []
    freq = np.fft.rfftfreq(window, 1 / rate)
    prev = np.zeros(window // 2 + 1)
    for start in range(0, len(frames), 1024):
        spec = np.abs(np.fft.rfft(frames[start:start+1024] * np.hanning(window), axis=1))
        diff = np.maximum(np.diff(np.vstack([prev, spec]), axis=0), 0)
        flux.extend(diff.mean(axis=1))
        bass.extend(diff[:, freq < 240].mean(axis=1))
        treble.extend(diff[:, freq > 1800].mean(axis=1))
        melodic = spec[:, (freq > 240) & (freq < 1800)]
        pitch.extend(np.argmax(melodic, axis=1))
        prev = spec[-1]
    flux, bass, treble, pitch = map(np.asarray, (flux, bass, treble, pitch))
    times = (np.arange(len(frames)) * hop + window / 2) / rate
    strength = flux / (np.convolve(flux, np.ones(87)/87, "same") + 1e-6)
    peaks = np.where((strength[1:-1] > strength[:-2]) &
                     (strength[1:-1] >= strength[2:]) & (strength[1:-1] > 1.08))[0]+1
    audible = max(.006, float(np.quantile(rms, .8)) * .09)
    peaks = peaks[rms[peaks] > audible]
    beat = 60 / bpm
    # Retain beat/half-beat ambiguity rather than pretending to infer bar-one.
    phases = np.arange(0, beat/2, .001)
    weights = np.sqrt(flux[peaks])
    scores = []
    for phase in phases:
        rem = np.mod(times[peaks] - phase, beat/2)
        error = np.minimum(rem, beat/2-rem)
        scores.append(np.sum(weights * np.exp(-(error/.025)**2)))
    phase = float(phases[int(np.argmax(scores))])
    return dict(duration=duration, beat=beat, phase=phase, times=times, rms=rms,
                strength=strength, bass=bass, treble=treble, pitch=pitch,
                peaks=peaks, audible=audible)


def make_events(audio, hard_level, subdivisions=4):
    beat, phase = audio["beat"], audio["phase"]
    times, rms = audio["times"], audio["rms"]
    peaks = audio["peaks"]
    peak_times = times[peaks]
    energy_ref = max(.001, float(np.quantile(rms, .85)))
    bass_ref = max(.001, float(np.quantile(audio["bass"][peaks], .65)))
    treble_ref = max(.001, float(np.quantile(audio["treble"][peaks], .65)))
    scale = subdivisions // 4
    phrase_ticks = 8 * subdivisions
    candidates = []
    for tick in range(math.ceil((.7-phase)/beat*subdivisions), math.floor((audio["duration"]-.6-phase)/beat*subdivisions)):
        t = phase + tick*beat/subdivisions
        j = int(np.clip(np.searchsorted(times, t), 0, len(times)-1))
        if rms[j] < audio["audible"]:
            continue
        k = int(np.searchsorted(peak_times, t))
        nearby = peaks[max(0, k-1):k+2]
        nearest = min(nearby, key=lambda p: abs(times[p]-t)) if len(nearby) else j
        aligned = abs(times[nearest]-t) <= min(.055, beat*.17, beat/subdivisions * (.47 if scale == 2 else 1))
        onset = float(audio["strength"][nearest]) if aligned else 0
        sub = (tick // scale) % 4
        fast = tick % scale != 0
        energy = min(1.4, float(rms[j])/energy_ref)
        if fast and (not aligned or onset < 1.25 or energy < .6):
            continue
        if not fast and sub == 2 and (not aligned or onset < 1.12):
            continue
        if not fast and sub in (1, 3) and (hard_level < 12 or not aligned or onset < (1.4 if scale == 2 else 1.7) or energy < .7):
            continue
        # Even backbone notes need an audible sound, or a clearly sustained texture.
        if not fast and sub == 0 and not aligned and energy < .45:
            continue
        strong = 0 if fast else (1.0 if sub == 0 else .40 if sub == 2 else 0)
        score = strong + min(onset, 4)*.45 + energy*.35
        candidates.append(dict(time=round(t, 6), tick=tick, score=score, onset=onset, fast=fast,
                               energy=energy, bass=float(audio["bass"][nearest])/bass_ref,
                               treble=float(audio["treble"][nearest])/treble_ref,
                               pitch=int(audio["pitch"][j]), aligned=aligned))
    # Select per eight-beat phrase, so quieter passages breathe rather than being
    # filled to the density of a chorus. Ratings change density and pattern detail.
    target_rate = (2.45 + (hard_level-10)*.46) * (1.5 if scale == 2 else 1)
    events = []
    for phrase in sorted(set(c["tick"]//phrase_ticks for c in candidates)):
        pool = [c for c in candidates if c["tick"]//phrase_ticks == phrase]
        intensity = float(np.mean([c["energy"] for c in pool]))
        quota = max(2, round(target_rate*8*beat*(.55+.50*intensity)))
        selected = {}
        if scale == 2 and intensity > .58:
            by_tick = {c["tick"]: c for c in pool}
            pairs = [(anchor, by_tick[anchor["tick"] + 1]) for anchor in pool
                     if not anchor["fast"] and anchor["energy"] > .68
                     and (anchor["aligned"] or anchor["tick"] % 4 == 0)
                     and anchor["tick"] + 1 in by_tick]
            pair_starts = []
            for anchor, accent in sorted(pairs, key=lambda p: -p[0]["onset"] - p[1]["onset"]):
                if any(abs(anchor["tick"] - tick) < 6 for tick in pair_starts):
                    continue
                pair_starts.append(anchor["tick"])
                for item in (anchor, accent):
                    selected[item["tick"]] = dict(item, rapid=True)
                if len(pair_starts) >= min(4, quota // 3):
                    break
        for event in sorted(pool, key=lambda c: c["score"], reverse=True):
            if len(selected) >= quota:
                break
            if not event["fast"]:
                selected.setdefault(event["tick"], event)
        events.extend(sorted(selected.values(), key=lambda c: c["time"]))
    # Strong percussive accents get a few spaced doubles, not arbitrary periodic
    # chords or doubles embedded in every rapid stream.
    chord_ticks = set()
    for phrase in sorted(set(e["tick"]//phrase_ticks for e in events)):
        accents = [e for e in events if e["tick"]//phrase_ticks == phrase and e["tick"] % subdivisions == 0
                   and not e.get("rapid")
                   and e["aligned"] and e["bass"] > .9 and e["energy"] > .65]
        selected_accents = []
        for e in sorted(accents, key=lambda e: e["bass"] + e["score"], reverse=True):
            if all(abs(e["tick"]-other) >= 2 * subdivisions for other in selected_accents):
                selected_accents.append(e["tick"])
            if len(selected_accents) >= (2 if hard_level >= 13 else 1):
                break
        chord_ticks.update(selected_accents)
    for n, event in enumerate(events):
        tick, t = event["tick"] // scale, event["time"]
        event["chord"] = tick in chord_ticks
        event["kind"], event["duration"] = 4, 0
        if event.get("rapid"):
            continue
        # Long notes represent sustained energy, not just every Nth object.
        end = t + beat*(2 if event["energy"] < .9 else 1)
        segment = audio["rms"][(times >= t+.08) & (times <= end)]
        j = int(np.clip(np.searchsorted(times, t), 0, len(times)-1))
        sustained = len(segment) and float(np.quantile(segment, .2)) > max(audio["audible"], float(rms[j])*.52)
        if (not event["chord"] and tick % 16 == 0 and sustained and
                event["energy"] < 1.05 and event["onset"] < 2 and end < audio["duration"]-.5):
            event["kind"], event["duration"] = 5, round(end-t, 6)
            event["chord"] = False
        elif not event["chord"] and tick % 32 in (28, 30) and event["treble"] > 1.05 and event["aligned"]:
            event["kind"] = 6
            event["chord"] = False
        elif not event["chord"] and tick % 32 == 8 and event["energy"] > .55:
            event["kind"] = 7
            event["chord"] = False
    return events


def simplify(events, mode, level, beat, subdivisions=4):
    if mode == "hard":
        return [dict(e) for e in events]
    if subdivisions > 4:
        # Easy/Normal use the original musical beats as their rhythmic backbone.
        events = [dict(e, tick=e["tick"] // 2) for e in events if not e["fast"]]
    selected = []
    # Keep rhythmic anchors per phrase. Ratios guide the spread, but beginner
    # readability wins over mechanically enforcing a fixed number of deletions.
    fraction = .50 if mode == "normal" else .375
    for phrase in sorted(set(e["tick"]//32 for e in events)):
        pool = [e for e in events if e["tick"]//32 == phrase]
        if mode == "easy":
            pool = [e for e in pool if e["tick"] % (8 if level <= 2 else 4) == 0]
        else:
            pool = [e for e in pool if e["tick"] % 2 == 0 or (level >= 8 and e["onset"] > 2.1)]
        quota = max(1, round(sum(e["tick"]//32 == phrase for e in events)*fraction))
        chosen = sorted(pool, key=lambda e: (e["tick"] % 4 == 0, e["score"]), reverse=True)[:quota]
        selected.extend(chosen)
    selected.sort(key=lambda e: e["time"])
    result, blocked = [], -1
    global_gap = max(.30, beat*(1 if level <= 2 else .75)) if mode == "easy" else max(.12, beat/4)
    for original in selected:
        e = dict(original)
        if e["time"] < blocked:
            continue
        e["chord"] = bool(e["chord"] and mode == "normal" and level >= 7 and e["tick"] % 16 == 0)
        if mode == "easy":
            e["chord"] = False
            if e["kind"] != 5 or e["duration"] < beat or level < 3 or e["tick"] % 32 != 0:
                e["kind"], e["duration"] = 4, 0
            if e["kind"] == 5:
                blocked = e["time"]+e["duration"]+.26
        elif level <= 6 and e["kind"] in (6, 7):
            e["kind"], e["duration"] = 4, 0
        blocked = max(blocked, e["time"]+global_gap)
        result.append(e)
    return result


def arrange(events, mode, level, beat):
    """Allocate one continuous contact at most per hand; hands never pass center."""
    notes = []
    state = [dict(end=-10., depart=-10., lane=1, count=0), dict(end=-10., depart=-10., lane=3, count=0)]
    last_hand, center_until = 1, -10.
    for index, e in enumerate(events):
        t = e["time"]
        if index+1 < len(events) and events[index+1]["chord"] and events[index+1]["time"]-t < .18:
            continue  # Leave room to prepare a two-handed accent.
        count = 2 if e["chord"] else 1
        note = dict(noteOctave=e["kind"], time=t, noteLength=e["duration"])
        begin, end = contact_window(note, mode)
        options = []
        for hand in (0, 1):
            prev = state[hand]
            for lane in ((0, 1, 2) if hand == 0 else (2, 3, 4)):
                travel = abs(lane-prev["lane"])
                if begin < prev["end"]-1e-6 or begin-prev["depart"] < movement_gap(mode, travel)-1e-6:
                    continue
                if lane == 2 and begin < center_until-1e-6:
                    continue
                motif = (e["tick"]//4 + e["tick"]//32 + e["pitch"]//12) % 4
                desired = ([0, 1, 2, 1] if hand == 0 else [4, 3, 2, 3])[motif]
                score = .40*abs(lane-desired)+.18*travel+.6*(lane==prev["lane"])
                score += .8*(hand==last_hand)+.035*(prev["count"]-state[1-hand]["count"])
                score += .12*(lane==2)
                options.append((score, hand, lane))
        pairs = [(a, b) for a, b in itertools.combinations(options, 2)
                 if a[1] != b[1] and a[2] != b[2]]
        if count == 2 and pairs:
            chosen = min(pairs, key=lambda pair: pair[0][0]+pair[1][0])
        elif options:
            chosen = (min(options),)
        else:
            continue
        for _, hand, lane in sorted(chosen, key=lambda o: o[2]):
            length = e["duration"] if e["kind"] == 5 else 0
            item = dict(noteName=LANES[lane], noteOctave=e["kind"], time=t,
                        noteLength=length, beatIndex=round(t/beat, 6),
                        beatLengthIndex=round(length/beat, 6), hand=hand)
            notes.append(item)
            state[hand] = dict(end=end, depart=t+length, lane=lane, count=state[hand]["count"]+1)
            if lane == 2:
                center_until = end+.18
            last_hand = hand
    return sorted(notes, key=lambda n: (n["time"], n["noteName"]))


def audit(notes, mode, duration):
    """Independent sweep over the declared route; raises on an invalid chart."""
    assert notes, "empty chart"
    state = [None, None]
    center_until = -1.
    moments = Counter()
    for n in sorted(notes, key=lambda n: (n["time"], n["noteName"])):
        assert n["noteName"] in LANES and n["noteOctave"] in (4, 5, 6, 7)
        lane, hand, t = LANES.index(n["noteName"]), n["hand"], n["time"]
        assert hand in (0, 1), "invalid hand"
        assert (hand == 0 and lane <= 2) or (hand == 1 and lane >= 2), "cross-hand reach"
        assert 0 <= t < duration and n["noteLength"] >= 0 and t+n["noteLength"] < duration
        assert n["noteOctave"] == 5 or n["noteLength"] == 0, "non-Hold tail"
        begin, end = contact_window(n, mode)
        assert n["noteOctave"] != 5 or n["noteLength"] >= .12, "micro Hold"
        previous = state[hand]
        if previous:
            pbegin, pend = contact_window(previous, mode)
            assert begin >= pend-1e-6, "hand still occupied (including recovery)"
            travel = abs(lane-LANES.index(previous["noteName"]))
            assert begin-previous["time"]-previous["noteLength"] >= movement_gap(mode, travel)-1e-6, "insufficient hand travel time"
        if lane == 2:
            assert begin >= center_until-1e-6, "center handoff too close"
            center_until = end+.18
        other = state[1-hand]
        if other and contact_window(other, mode)[1] > begin:
            olane = LANES.index(other["noteName"])
            assert lane < olane if hand == 0 else lane > olane, "overlapping/crossing hands"
        moments[t] += 1
        assert moments[t] <= 2, "three-touch chord"
        state[hand] = n
    assert len(set((n["time"], n["noteName"]) for n in notes)) == len(notes), "duplicate lane/time"
    assert set(n["noteName"] for n in notes) == set(LANES), "unused lane"
    return dict(notes=len(notes), left=sum(n["hand"] == 0 for n in notes),
                right=sum(n["hand"] == 1 for n in notes),
                kinds=dict(Counter(n["noteOctave"] for n in notes)),
                chords=sum(count == 2 for count in moments.values()),
                average_nps=round(len(notes)/duration, 2))
