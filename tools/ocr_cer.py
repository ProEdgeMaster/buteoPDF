#!/usr/bin/env python3
"""Character and word error rate (CER and WER) of OCR text against reference transcriptions.

Development tool, not shipped with ButeoPDF. Use it to compare OCR settings (resolution, language, profile) on a
small set of real pages before changing a default.

    python tools/ocr_cer.py REFERENCE_DIR OCR_DIR [--csv resultado.csv]

Both folders hold UTF-8 .txt files with the same names (page001.txt in each). The text is normalised before the
comparison (Unicode NFC, runs of white space reduced to one space), so line breaks and spacing do not count.
CER = character edits / reference characters; WER = word edits / reference words (edits = Levenshtein distance).
"""
import argparse
import csv
import sys
import unicodedata
from pathlib import Path


def normalise(text):
    text = unicodedata.normalize("NFC", text)
    return " ".join(text.split())


def edit_distance(a, b):
    """Levenshtein distance between two sequences, with two rows of memory."""
    if len(a) < len(b):
        a, b = b, a
    previous = list(range(len(b) + 1))
    for i, item_a in enumerate(a, 1):
        current = [i]
        for j, item_b in enumerate(b, 1):
            current.append(min(previous[j] + 1, current[j - 1] + 1, previous[j - 1] + (item_a != item_b)))
        previous = current
    return previous[-1]


def error_rates(reference, hypothesis):
    """Return (character edits, reference characters, word edits, reference words)."""
    reference, hypothesis = normalise(reference), normalise(hypothesis)
    return (edit_distance(reference, hypothesis), len(reference),
            edit_distance(reference.split(), hypothesis.split()), len(reference.split()))


def rate(edits, size):
    return edits / size if size else 0.0


def main(argv=None):
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("reference_dir", type=Path)
    parser.add_argument("ocr_dir", type=Path)
    parser.add_argument("--csv", type=Path, help="write the per-page results to this CSV file")
    args = parser.parse_args(argv)

    rows, totals = [], [0, 0, 0, 0]
    for reference_file in sorted(args.reference_dir.glob("*.txt")):
        ocr_file = args.ocr_dir / reference_file.name
        if not ocr_file.exists():
            print(f"missing OCR text: {ocr_file.name}", file=sys.stderr)
            continue
        values = error_rates(reference_file.read_text(encoding="utf-8-sig"),
                             ocr_file.read_text(encoding="utf-8-sig"))
        totals = [t + v for t, v in zip(totals, values)]
        rows.append((reference_file.name, rate(values[0], values[1]), rate(values[2], values[3]), values[1], values[3]))

    if not rows:
        print("no page compared", file=sys.stderr)
        return 1

    print(f"{'page':<30} {'CER %':>8} {'WER %':>8} {'chars':>8} {'words':>8}")
    for name, cer, wer, chars, words in rows:
        print(f"{name:<30} {cer * 100:8.2f} {wer * 100:8.2f} {chars:8d} {words:8d}")
    print(f"{'TOTAL (' + str(len(rows)) + ' pages)':<30} {rate(totals[0], totals[1]) * 100:8.2f} "
          f"{rate(totals[2], totals[3]) * 100:8.2f} {totals[1]:8d} {totals[3]:8d}")

    if args.csv:
        with args.csv.open("w", newline="", encoding="utf-8") as handle:
            writer = csv.writer(handle)
            writer.writerow(["page", "cer", "wer", "reference_chars", "reference_words"])
            writer.writerows(rows)
    return 0


if __name__ == "__main__":
    sys.exit(main())
