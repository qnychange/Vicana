"""Read-only checks of the rebuilt APK; writes a compact local verification report."""
from pathlib import Path
from zipfile import ZipFile
import re
import struct
import subprocess

apk = Path('Builds/Android/Vicana-arm64.apk').resolve()
out = Path('Logs/Vicana')
aapt = Path(r'D:\UnityFolder\2022.3.62f3c1\Editor\Data\PlaybackEngines\AndroidPlayer\SDK\build-tools\34.0.0\aapt.exe')
badging = subprocess.run([str(aapt), 'dump', 'badging', str(apk)], capture_output=True, check=True).stdout.decode('utf-8', errors='replace')
resources = subprocess.run([str(aapt), 'dump', '--values', 'resources', str(apk)], capture_output=True, check=True).stdout.decode('utf-8', errors='replace')
lines = [line for line in badging.splitlines() if line.startswith(('package:', 'sdkVersion:', 'targetSdkVersion:', 'native-code:', 'application-label:', 'application-icon-'))]
assert "targetSdkVersion:'35'" in badging, 'Unexpected target SDK'
assert int(re.search(r"versionCode='(\d+)'", badging).group(1)) >= 2
with ZipFile(apk) as package:
    libraries = [name for name in package.namelist() if name.startswith('lib/') and name.endswith('.so')]
    abis = sorted({name.split('/')[1] for name in libraries})
    assert 'arm64-v8a' in abis and 'armeabi-v7a' in abis, abis
    lines.append('PASS APK contains ARM64 and ARMv7 libraries')
    for name in [n for n in libraries if '/arm64-v8a/' in n]:
        data = package.read(name)
        assert data[:4] == b'\x7fELF' and data[4] == 2 and struct.unpack_from('<H', data, 18)[0] == 183, name
        offset = struct.unpack_from('<Q', data, 32)[0]
        entry_size, count = struct.unpack_from('<HH', data, 54)
        alignments = [struct.unpack_from('<Q', data, offset + i * entry_size + 48)[0]
                      for i in range(count) if struct.unpack_from('<I', data, offset + i * entry_size)[0] == 1]
        lines.append(f'PASS ELF64 AArch64 {name}; LOAD alignment: {", ".join(hex(a) for a in alignments)}')
        assert alignments and min(alignments) >= 16384, f'16 KB ELF alignment missing: {name}'
    # Unity's Android resource optimizer may rename files; resolve through the resource table.
    icons = re.findall(r'mipmap/app_icon:[^\n]*\n\s+\(string8\) "([^"]+)"', resources)
    foregrounds = re.findall(r'mipmap/ic_launcher_foreground:[^\n]*\n\s+\(string8\) "([^"]+)"', resources)
    assert icons and foregrounds, 'Launcher icon resources are missing'
    lines.append('APK icons: ' + ', '.join(icons))
    png = [n for n in icons if n.endswith('.png')][-1]
    (out / 'apk-icon.png').write_bytes(package.read(png))
    (out / 'apk-adaptive-foreground.png').write_bytes(package.read(foregrounds[-1]))
    adaptive = next(n for n in icons if n.endswith('.xml'))
    xml = subprocess.run([str(aapt), 'dump', 'xmltree', str(apk), adaptive], capture_output=True, check=True).stdout.decode('utf-8', errors='replace')
    assert 'E: adaptive-icon' in xml and 'E: foreground' in xml and 'E: background' in xml
    lines.append('PASS Legacy and adaptive launcher icons are packaged')
    lines.append('Native library ZIP compression: ' + ', '.join(str(package.getinfo(n).compress_type) for n in libraries))
lines.append(f'APK size: {apk.stat().st_size} bytes')
report = '\n'.join(lines) + '\n'
(out / 'APK-verification.txt').write_text(report, encoding='utf-8')
print(report)
