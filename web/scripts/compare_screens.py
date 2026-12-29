#!/usr/bin/env python3
"""Compare two PNG screenshots and write an amplified diff image plus JSON metrics.

Local verification helper only. Requires Pillow. It does not modify application code and is not
installed by npm; the exact interpreter/Pillow version used is recorded in docs/UI_VERIFICATION.md.
"""

from __future__ import annotations

import argparse
import json
import math
from pathlib import Path

from PIL import Image, ImageChops, ImageEnhance


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("reference", type=Path, help="Design/reference PNG")
    parser.add_argument("actual", type=Path, help="Captured implementation PNG")
    parser.add_argument("diff", type=Path, help="Output amplified diff PNG")
    parser.add_argument("metrics", type=Path, help="Output JSON metrics file")
    parser.add_argument("--pair", type=Path, help="Optional side-by-side reference/actual PNG")
    parser.add_argument("--threshold", type=int, default=12, help="Per-channel change threshold")
    return parser.parse_args()


def main() -> None:
    args = parse_args()

    with Image.open(args.reference) as reference_image, Image.open(args.actual) as actual_image:
        reference = reference_image.convert("RGB")
        actual = actual_image.convert("RGB")
        reference_size = reference.size
        actual_size = actual.size
        resized = reference_size != actual_size
        if resized:
            reference = reference.resize(actual_size, Image.Resampling.LANCZOS)

        if args.pair:
            pair = Image.new("RGB", (reference.width * 2, reference.height))
            pair.paste(reference, (0, 0))
            pair.paste(actual, (reference.width, 0))
            args.pair.parent.mkdir(parents=True, exist_ok=True)
            pair.save(args.pair)

        difference = ImageChops.difference(reference, actual)
        pixels = list(difference.getdata())
        channels = len(pixels) * 3
        total = sum(sum(pixel) for pixel in pixels)
        mean_absolute_error = total / channels
        root_mean_square = math.sqrt(sum(sum(value * value for value in pixel) for pixel in pixels) / channels)
        changed = sum(
            1 for pixel in pixels if any(value > args.threshold for value in pixel)
        )
        changed_ratio = changed / len(pixels)

        amplified = ImageEnhance.Brightness(difference).enhance(4.0)
        args.diff.parent.mkdir(parents=True, exist_ok=True)
        amplified.save(args.diff)

    metrics = {
        "reference": str(args.reference).replace("\\", "/"),
        "actual": str(args.actual).replace("\\", "/"),
        "pair": str(args.pair).replace("\\", "/") if args.pair else None,
        "referenceSize": list(reference_size),
        "actualSize": list(actual_size),
        "referenceResized": resized,
        "threshold": args.threshold,
        "changedPixels": changed,
        "totalPixels": len(pixels),
        "changedRatio": round(changed_ratio, 6),
        "meanAbsoluteError": round(mean_absolute_error, 4),
        "rootMeanSquareError": round(root_mean_square, 4),
    }
    args.metrics.parent.mkdir(parents=True, exist_ok=True)
    args.metrics.write_text(json.dumps(metrics, indent=2) + "\n", encoding="utf-8")
    print(json.dumps(metrics))


if __name__ == "__main__":
    main()
