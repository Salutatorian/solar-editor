"""Validate the source join and export a row for every bundled catalog entry."""
import csv
import gzip
import sys
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CAT = ROOT / "Catalog"

def read(file):
    with file.open(encoding="utf-8-sig") as stream:
        return list(csv.reader(stream, delimiter="\t", quoting=csv.QUOTE_NONE))[1:]

def key(name, url):
    return name, url.partition("#")[0]

def checked(v, low, high):
    if v != "?" and not low <= float(v) <= high:
        raise ValueError(f"Out of range {v}")

def inventory():
    index = {}
    for row in read(CAT / "Rear.tsv"):
        name, boxes, top, inset, polarity, plus, minus, url, note = row
        k = key(name, url)
        if k in index or boxes not in ("1","2","3","4","?") or polarity not in ("L","R","B","?"):
            raise ValueError(f"Invalid attachment to a source sheet for {name}")
        if (boxes == "4") != (polarity == "B"):
            raise ValueError(f"Unexpected vertical arrangement for {name}")
        checked(top, 0, 1)
        checked(inset, 0, 1 if boxes == "1" else .5)
        checked(plus, 0, 1000)
        checked(minus, 0, 1000)
        index[k] = row

    for table in ("China", "US", "SunWatts"):
        for name, brand, watts, vmp, width, length, tech, url in read(CAT / (table+".tsv")):
            _, boxes, top, inset, polarity, plus, minus, source, note = index.pop(key(name,url))
            layout = boxes == "4" or (boxes != "?" and top != "?" and (boxes=="1" or inset!="?"))
            fields = (boxes, top, inset, polarity, plus, minus)
            full = layout and "?" not in (polarity, plus, minus)
            status = "Sheet + drawing" if full else "Partial" if any(v != "?" for v in fields) else "Estimated"
            yield [table, name, brand, watts, vmp, width, length, "Listed", tech, status, *fields, source, note]
    if index:
        raise ValueError(f"Orphaned drawings {list(index)}")
    with gzip.open(ROOT / "Modules.tsv.gz","rt",encoding="utf-8") as stream:
        for line in stream:
            name, tech, watts, vmp, w, h, gamma, noct, estimated, brand = line.rstrip("\r\n").split("\t")
            yield ["SAM / CEC",name,brand,watts,vmp,round(float(w)*1000,4),round(float(h)*1000,4),
                   "Estimated" if estimated=="1" else "Listed",tech,"Estimated",*(["?"]*6),"",
                   "No rear data in the imported table. No model-specific drawing verified. Generic simulation only."]

def safe(value):
    return "'"+value if isinstance(value,str) and value.lstrip().startswith(("=","+","-","@")) else value

def export(out):
    totals = Counter()
    rows = list(inventory())
    with Path(out).open("w",newline="",encoding="utf-8-sig") as f:
        csvout = csv.writer(f)
        csvout.writerow(["Catalog","Model","Brand","Watts","Vmp","Width_mm","Length_mm","Dimensions","Technology",
                         "Rear evidence","Boxes","Row from top (fraction)","Outer inset or single x (fraction)",
                         "Positive from rear (L/R/B bottom)","Positive_m","Negative_m","Sheet","Notes"])
        for row in rows:
            totals[row[9]] += 1
            totals["Lead pairs"] += "?" not in row[14:16]
            totals["Polarity"] += row[13] != "?"
            totals["Box count"] += row[10] != "?"
            totals["Layout"] += row[10]=="4" or (row[10]!="?" and row[11]!="?" and (row[10]=="1" or row[12]!="?"))
            csvout.writerow([safe(v) for v in row])
    print(len(rows), "catalog records", dict(totals))

if __name__ == "__main__":
    export(sys.argv[1] if len(sys.argv)>1 else "SolarEditor-Panel-Audit.csv")
