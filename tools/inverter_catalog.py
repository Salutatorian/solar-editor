"""Rebuild the offline inverter ratings from SAM using Python 3 and the standard library."""

import csv
import gzip
import hashlib
import io
import math
from pathlib import Path
import sys
from urllib.request import urlopen

REVISION = "cba319ded1c32a7f5b3ac76545a29e1f7181d238"
URL = f"https://raw.githubusercontent.com/NatLabRockies/SAM/{REVISION}/deploy/libraries/CEC%20Inverters.csv"
SHA256 = "0c1b2188415dad6928f91f1a4c9a820dadc80962549f903d57d9282ba3753760"
OUTPUT = Path(__file__).resolve().parents[1] / "Catalog" / "Inverters.tsv.gz"


def extract(raw):
    if hashlib.sha256(raw).hexdigest() != SHA256:
        raise ValueError("Inverter source differs from the pinned SAM file.")
    rows = csv.DictReader(io.StringIO(raw.decode("utf-8-sig")))
    next(rows)  # units
    next(rows)  # SAM variable names
    ids = set()
    for row in rows:
        name = row["Name"]
        brand, model = name.split(": ", 1)
        # Include the source voltage suffix so a project always refers to the same variant.
        key = "inv-cec-" + hashlib.sha256(name.encode()).hexdigest()[:16]
        if key in ids or not brand or not model or any(c in name for c in "\r\n\t"):
            raise ValueError(name)
        ids.add(key)
        fields = [float(row[k]) for k in ("Paco", "Vac", "Vdco", "Mppt_low", "Mppt_high")]
        hybrid = row["CEC_hybrid"].strip()
        if (not all(math.isfinite(v) and v > 0 for v in fields)
                or fields[3] > fields[4] or hybrid not in ("Y", "N")):
            raise ValueError(name)
        yield "\t".join([key, brand, model, *(f"{v:.12g}" for v in fields), hybrid, str(rows.line_num)])


def main():
    raw = Path(sys.argv[1]).read_bytes() if len(sys.argv) > 1 else urlopen(URL, timeout=45).read()
    records = list(extract(raw))
    if len(records) != 2343:
        raise ValueError("Unexpected CEC row count.")
    with OUTPUT.open("wb") as dest, gzip.GzipFile(filename="", mode="wb", fileobj=dest, mtime=0) as archive:
        archive.write(("\n".join(records) + "\n").encode("utf-8"))
    print(f"{len(records)} SAM inverter ratings")


if __name__ == "__main__":
    main()
