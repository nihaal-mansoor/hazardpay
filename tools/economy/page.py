"""Builds docs/ECONOMY-PLAN.html from results.json and page.html (run report.py first)."""
import json, os
here = os.path.dirname(os.path.abspath(__file__))
data = json.load(open(os.path.join(here, "results.json")))
page = open(os.path.join(here, "page.html"), encoding="utf-8").read()
out = os.path.join(here, "..", "..", "docs", "ECONOMY-PLAN.html")
open(out, "w", encoding="utf-8", newline="\n").write(page.replace("/*DATA*/null", json.dumps(data, separators=(",", ":"))))
print("wrote", os.path.normpath(out))
