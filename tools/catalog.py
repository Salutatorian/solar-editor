"""Build the embedded module table from the pinned SAM library. Python 3, standard library."""
import csv
import gzip
import io
import math
from pathlib import Path
import sys
import urllib.request

revision = 'cba319ded1c32a7f5b3ac76545a29e1f7181d238'
url = f'https://raw.githubusercontent.com/NatLabRockies/SAM/{revision}/deploy/libraries/CEC%20Modules.csv'
raw = Path(sys.argv[1]).read_bytes() if len(sys.argv) > 1 else urllib.request.urlopen(url).read()
rows = csv.DictReader(io.StringIO(raw.decode('utf-8-sig')))
next(rows)
next(rows)
output = []
for row in rows:
    approx = not (float(row['Width'] or 0) and float(row['Length'] or 0))
    if approx:
        width = math.sqrt(float(row['A_c']) / 1.7)
        length = 1.7 * width
    else:
        width, length = float(row['Width']), float(row['Length'])
    tech = row['Technology'] + (' • Bifacial' if row['Bifacial'] == '1' else '')
    values = [row['Name'], tech, row['STC'], row['V_mp_ref'], round(width, 4), round(length, 4),
              row['gamma_pmp'], row['T_NOCT'], int(approx), row['Manufacturer']]
    output.append('\t'.join(map(str, values)))
data = '\n'.join(output).encode()
Path(__file__).resolve().parents[1].joinpath('Modules.tsv.gz').write_bytes(gzip.compress(data, mtime=0))
print(len(output), 'modules')

